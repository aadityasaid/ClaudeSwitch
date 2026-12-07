// Claude Switch — menu bar switch that routes Claude Code through the kirocc proxy.
//
// ON : starts kirocc with the Kiro API key (from Keychain) and adds
//      ANTHROPIC_BASE_URL / ANTHROPIC_AUTH_TOKEN to ~/.claude/settings.json "env",
//      so every new `claude` session (any terminal, any repo, IDE) uses Kiro.
// OFF: removes those two entries and stops kirocc — Claude Code is back to normal.
// Accounts: switch Claude Code between several claude.ai logins (one config folder each).

import SwiftUI
import AppKit
import ServiceManagement

// MARK: - Constants

let kPort = 3456
let kBaseURL = "http://127.0.0.1:\(kPort)"
let kDummyToken = "dummy"
let kHome = FileManager.default.homeDirectoryForCurrentUser.path
let kSupportDir = kHome + "/Library/Application Support/ClaudeSwitch"
let kLogDir = kHome + "/Library/Logs/ClaudeSwitch"
let kServerLog = kLogDir + "/kirocc.log"
let kClaudeDir = kHome + "/.claude"
let kSettingsPath = kClaudeDir + "/settings.json"
let kSettingsBackup = kClaudeDir + "/settings.json.before-claudeswitch"
let kOldSettingsBackup = kClaudeDir + "/settings.json.before-claudekiro"
let kPathEnv = "/opt/homebrew/bin:/usr/local/bin:\(kHome)/.local/bin:\(kHome)/.claude/local:/usr/bin:/bin:/usr/sbin:/sbin"
let kKeychainService = "ClaudeSwitch"
let kOldKeychainService = "ClaudeKiro"  // migrated from v2.0
let kKeychainAccount = "kiro-api-key"

// MARK: - Shell helpers

@discardableResult
func sh(_ command: String, env extra: [String: String] = [:]) -> (code: Int32, out: String) {
    let p = Process()
    p.executableURL = URL(fileURLWithPath: "/bin/bash")
    p.arguments = ["-c", command]
    var env = ProcessInfo.processInfo.environment
    env["PATH"] = kPathEnv
    for (k, v) in extra { env[k] = v }
    p.environment = env
    let pipe = Pipe()
    p.standardOutput = pipe
    p.standardError = pipe
    p.standardInput = FileHandle.nullDevice
    do { try p.run() } catch { return (-1, "\(error)") }
    let data = pipe.fileHandleForReading.readDataToEndOfFile()
    p.waitUntilExit()
    return (p.terminationStatus, String(decoding: data, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines))
}

func which(_ tool: String) -> Bool { sh("command -v \(tool)").code == 0 }

func shellQuote(_ s: String) -> String { "'" + s.replacingOccurrences(of: "'", with: "'\\''") + "'" }

/// True if something accepts TCP connections on 127.0.0.1:port.
func portOpen(_ port: Int = kPort) -> Bool {
    let fd = socket(AF_INET, SOCK_STREAM, 0)
    guard fd >= 0 else { return false }
    defer { close(fd) }
    var addr = sockaddr_in()
    addr.sin_family = sa_family_t(AF_INET)
    addr.sin_port = in_port_t(UInt16(port).bigEndian)
    addr.sin_addr.s_addr = inet_addr("127.0.0.1")
    let r = withUnsafePointer(to: &addr) {
        $0.withMemoryRebound(to: sockaddr.self, capacity: 1) {
            connect(fd, $0, socklen_t(MemoryLayout<sockaddr_in>.size))
        }
    }
    return r == 0
}

/// PID and command name of whatever is listening on the port.
func portOwner() -> (pid: String, name: String)? {
    let pid = sh("lsof -nP -iTCP:\(kPort) -sTCP:LISTEN -t | head -1").out
    guard !pid.isEmpty else { return nil }
    return (pid, sh("ps -o comm= -p \(pid)").out)
}

// MARK: - Keychain (via the security CLI so items stay readable across rebuilds)

enum Keychain {
    static func get() -> String? {
        let r = sh("security find-generic-password -s \(kKeychainService) -a \(kKeychainAccount) -w")
        if r.code == 0 && !r.out.isEmpty { return r.out }
        // One-time migration from the old "Claude Kiro" name
        let old = sh("security find-generic-password -s \(kOldKeychainService) -a \(kKeychainAccount) -w")
        guard old.code == 0, !old.out.isEmpty else { return nil }
        if set(old.out) { sh("security delete-generic-password -s \(kOldKeychainService) -a \(kKeychainAccount)") }
        return old.out
    }
    static func set(_ key: String) -> Bool {
        sh("security add-generic-password -U -s \(kKeychainService) -a \(kKeychainAccount) -w \(shellQuote(key))").code == 0
    }
}

// MARK: - ~/.claude/settings.json

enum ClaudeSettings {
    struct Failure: LocalizedError { let errorDescription: String? }

    /// Reads ~/.claude/settings.json, lets `mutate` change its "env" block, writes it back.
    /// Everything outside "env" is left intact. One-time backup before the first change.
    static func updateEnv(_ mutate: (inout [String: Any]) -> Void) throws {
        let fm = FileManager.default
        try? fm.createDirectory(atPath: kClaudeDir, withIntermediateDirectories: true)
        var root: [String: Any] = [:]
        if let data = fm.contents(atPath: kSettingsPath),
           !data.isEmpty {
            guard let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
                throw Failure(errorDescription: "~/.claude/settings.json is not valid JSON — fix it and try again.")
            }
            root = obj
            if !fm.fileExists(atPath: kSettingsBackup) && !fm.fileExists(atPath: kOldSettingsBackup) {
                try? fm.copyItem(atPath: kSettingsPath, toPath: kSettingsBackup)
            }
        }
        var env = root["env"] as? [String: Any] ?? [:]
        mutate(&env)
        if env.isEmpty { root.removeValue(forKey: "env") } else { root["env"] = env }
        let out = try JSONSerialization.data(withJSONObject: root, options: [.prettyPrinted, .withoutEscapingSlashes])
        try out.write(to: URL(fileURLWithPath: kSettingsPath), options: .atomic)
    }

    static func env() -> [String: Any] {
        guard let data = FileManager.default.contents(atPath: kSettingsPath),
              let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else { return [:] }
        return root["env"] as? [String: Any] ?? [:]
    }

    /// Adds (on) or removes (off) the two Kiro env vars.
    static func apply(on: Bool) throws {
        try updateEnv { env in
            if on {
                env["ANTHROPIC_BASE_URL"] = kBaseURL
                env["ANTHROPIC_AUTH_TOKEN"] = kDummyToken
            } else {
                if env["ANTHROPIC_BASE_URL"] as? String == kBaseURL { env.removeValue(forKey: "ANTHROPIC_BASE_URL") }
                if env["ANTHROPIC_AUTH_TOKEN"] as? String == kDummyToken { env.removeValue(forKey: "ANTHROPIC_AUTH_TOKEN") }
            }
        }
    }

    static func isOn() -> Bool { env()["ANTHROPIC_BASE_URL"] as? String == kBaseURL }

    /// Points every new `claude` session at a profile folder (nil = the default ~/.claude).
    static func setConfigDir(_ dir: String?) throws {
        try updateEnv { env in
            if let dir { env["CLAUDE_CONFIG_DIR"] = dir } else { env.removeValue(forKey: "CLAUDE_CONFIG_DIR") }
        }
    }

    static func configDir() -> String? { env()["CLAUDE_CONFIG_DIR"] as? String }
}

// MARK: - Claude account profiles
//
// Each extra account gets its own Claude Code config folder (CLAUDE_CONFIG_DIR), the method
// Anthropic documents for multiple accounts: every folder holds its own `/login`, done once
// through Claude Code's own sign-in. This app never reads, copies or stores Claude login tokens.
// Settings, skills, plugins, history etc. are symlinked to ~/.claude so all profiles share them.

struct Profile: Codable, Identifiable, Equatable {
    var id: String
    var name: String
}

let kProfilesRoot = kHome + "/.claude-profiles"
let kProfilesFile = kSupportDir + "/profiles.json"
let kDefaultProfileID = "default"

enum Profiles {
    struct Failure: LocalizedError { let errorDescription: String? }

    /// Items in ~/.claude shared by every profile (account-specific files are NOT shared).
    static let sharedFiles = ["settings.json", "settings.local.json", "CLAUDE.md", "keybindings.json",
                              "statusline-command.sh", "history.jsonl"]
    static let sharedDirs = ["skills", "commands", "agents", "plugins", "output-styles", "hooks", "projects", "plans"]

    static func dir(_ id: String) -> String { id == kDefaultProfileID ? kClaudeDir : kProfilesRoot + "/" + id }

    static func load() -> [Profile] {
        var list: [Profile] = []
        if let data = FileManager.default.contents(atPath: kProfilesFile),
           let decoded = try? JSONDecoder().decode([Profile].self, from: data) { list = decoded }
        if !list.contains(where: { $0.id == kDefaultProfileID }) {
            list.insert(Profile(id: kDefaultProfileID, name: "Default"), at: 0)
        }
        return list
    }

    static func save(_ list: [Profile]) {
        try? FileManager.default.createDirectory(atPath: kSupportDir, withIntermediateDirectories: true)
        if let data = try? JSONEncoder().encode(list) {
            try? data.write(to: URL(fileURLWithPath: kProfilesFile), options: .atomic)
        }
    }

    /// The signed-in email for a profile, read from Claude Code's account file (no tokens).
    static func email(_ id: String) -> String? {
        let path = id == kDefaultProfileID ? kHome + "/.claude.json" : dir(id) + "/.claude.json"
        guard let data = FileManager.default.contents(atPath: path),
              let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let account = root["oauthAccount"] as? [String: Any] else { return nil }
        return account["emailAddress"] as? String
    }

    /// Which profile new sessions use, from settings.json.
    static func activeID(in list: [Profile]) -> String {
        guard let configured = ClaudeSettings.configDir() else { return kDefaultProfileID }
        return list.first { dir($0.id) == configured }?.id ?? kDefaultProfileID
    }

    /// Creates a new profile folder with links to the shared ~/.claude items.
    static func create(name: String) throws -> Profile {
        let fm = FileManager.default
        let slug = name.lowercased().map { $0.isLetter || $0.isNumber ? String($0) : "-" }.joined()
            .split(separator: "-").joined(separator: "-").prefix(20)
        let id = (slug.isEmpty ? "account" : String(slug)) + "-" + String(UUID().uuidString.prefix(6)).lowercased()
        let path = dir(id)
        try fm.createDirectory(atPath: path, withIntermediateDirectories: true)

        if !fm.fileExists(atPath: kSettingsPath) { try? "{}\n".write(toFile: kSettingsPath, atomically: true, encoding: .utf8) }
        for item in sharedDirs {
            let src = kClaudeDir + "/" + item
            if !fm.fileExists(atPath: src) { try? fm.createDirectory(atPath: src, withIntermediateDirectories: true) }
            try? fm.createSymbolicLink(atPath: path + "/" + item, withDestinationPath: src)
        }
        for item in sharedFiles where fm.fileExists(atPath: kClaudeDir + "/" + item) {
            try? fm.createSymbolicLink(atPath: path + "/" + item, withDestinationPath: kClaudeDir + "/" + item)
        }
        return Profile(id: id, name: name)
    }

    /// Signs the profile out (through Claude Code) and removes its folder.
    /// Shared items are symlinks, so removing the folder never touches ~/.claude.
    static func delete(_ id: String) throws {
        guard id != kDefaultProfileID else { return }
        let path = dir(id)
        guard path.hasPrefix(kProfilesRoot + "/"), !path.contains("..") else {
            throw Failure(errorDescription: "Refusing to delete an unexpected folder.")
        }
        if email(id) != nil { sh("claude auth logout", env: ["CLAUDE_CONFIG_DIR": path]) }
        try FileManager.default.removeItem(atPath: path)
    }
}

// MARK: - Plan usage (from Claude Code's own `/usage`)

struct UsageLimit: Identifiable, Equatable {
    var id: String { label }
    let label: String     // "Session", "Week", "Week · Sonnet"
    let percent: Int
    let resets: String?   // "Dec 7 at 8pm"
}

enum Usage {
    /// Runs `claude -p /usage` for one profile. User settings are skipped
    /// (`--setting-sources project`) so neither Kiro mode nor the active-profile
    /// redirect affects which account is asked.
    static func fetch(_ id: String) -> [UsageLimit]? {
        let cwd = kSupportDir + "/usage-cwd"
        try? FileManager.default.createDirectory(atPath: cwd, withIntermediateDirectories: true)
        var env: [String: String] = [:]
        var cmd = "cd \(shellQuote(cwd)) && unset ANTHROPIC_BASE_URL ANTHROPIC_AUTH_TOKEN ANTHROPIC_API_KEY CLAUDE_CODE_OAUTH_TOKEN; "
        if id == kDefaultProfileID { cmd += "unset CLAUDE_CONFIG_DIR; " } else { env["CLAUDE_CONFIG_DIR"] = Profiles.dir(id) }
        // perl alarm = portable timeout (macOS has no `timeout`)
        cmd += "perl -e 'alarm shift; exec @ARGV' 45 claude -p /usage --setting-sources project"
        let r = sh(cmd, env: env)
        let limits = parse(r.out)
        return limits.isEmpty ? nil : limits
    }

    static func parse(_ text: String) -> [UsageLimit] {
        let pattern = #"^Current (.+?): (\d+)% used(?:\s*·\s*resets (.+?))?\s*$"#
        guard let re = try? NSRegularExpression(pattern: pattern, options: [.anchorsMatchLines]) else { return [] }
        let ns = text as NSString
        return re.matches(in: text, range: NSRange(location: 0, length: ns.length)).compactMap { m in
            func group(_ i: Int) -> String? {
                let r = m.range(at: i)
                return r.location == NSNotFound ? nil : ns.substring(with: r)
            }
            guard let raw = group(1), let pct = group(2).flatMap(Int.init) else { return nil }
            let reset = group(3)?.replacingOccurrences(of: #"\s*\([^)]*\)$"#, with: "", options: .regularExpression)
            return UsageLimit(label: label(for: raw), percent: min(pct, 100), resets: reset)
        }
    }

    static func label(for raw: String) -> String {
        let s = raw.lowercased()
        if s == "session" { return "Session" }
        if s.hasPrefix("week") {
            if s.contains("all models") || s == "week" { return "Week" }
            if let open = raw.firstIndex(of: "("), let close = raw.lastIndex(of: ")") {
                let inner = raw[raw.index(after: open)..<close].replacingOccurrences(of: " only", with: "")
                return "Week · " + inner
            }
        }
        return raw.prefix(1).uppercased() + raw.dropFirst()
    }
}

// MARK: - kirocc server

enum Server {
    struct Failure: LocalizedError { let errorDescription: String? }

    static func start(key: String) throws {
        if portOpen() {
            if let o = portOwner(), !o.name.contains("kirocc") {
                throw Failure(errorDescription: "Port \(kPort) is used by another app (\(o.name)). Quit it and try again.")
            }
            return // a kirocc is already running — reuse it
        }
        try? FileManager.default.createDirectory(atPath: kLogDir, withIntermediateDirectories: true)
        sh("nohup kirocc -port \(kPort) >> \(shellQuote(kServerLog)) 2>&1 &", env: ["KIRO_API_KEY": key])
        for _ in 0..<40 {
            if portOpen() { return }
            usleep(250_000)
        }
        throw Failure(errorDescription: "kirocc did not start. See Logs for details.")
    }

    static func stop() {
        guard let o = portOwner(), o.name.contains("kirocc") else { return }
        sh("kill \(o.pid)")
        for _ in 0..<20 where portOpen() { usleep(250_000) }
    }
}

// MARK: - App state

@MainActor
final class AppModel: ObservableObject {
    @Published var enabled = false
    @Published var serverUp = false
    @Published var hasKirocc = false
    @Published var hasClaude = false
    @Published var hasBrew = false
    @Published var hasKey = false
    @Published var busy: String?
    @Published var error: String?
    @Published var editingKey = false
    @Published var keyDraft = ""
    @Published var launchAtLogin = SMAppService.mainApp.status == .enabled

    // Claude account profiles
    @Published var profiles: [Profile] = Profiles.load()
    @Published var activeProfileID = kDefaultProfileID
    @Published var emails: [String: String] = [:]
    @Published var renamingID: String?
    @Published var nameDraft = ""
    @Published var addingProfile = false
    @Published var usage: [String: [UsageLimit]] = [:]
    @Published var usageUpdated: [String: Date] = [:]
    @Published var loadingUsage: Set<String> = []
    @Published var hoveredID: String?

    var activeProfileName: String { profiles.first { $0.id == activeProfileID }?.name ?? "Default" }

    var ready: Bool { hasKirocc && hasClaude && hasKey }
    private var timer: Timer?
    private var lastRestart = Date.distantPast

    init() {
        refreshProfiles()
        Task {
            await refresh()
            // Restore last state (e.g. after reboot / relaunch)
            if UserDefaults.standard.bool(forKey: "enabled") || ClaudeSettings.isOn() {
                if ready { await setEnabled(true) } else { try? ClaudeSettings.apply(on: false) }
            }
        }
        timer = Timer.scheduledTimer(withTimeInterval: 3, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.tick() }
        }
    }

    private func bg<T>(_ work: @escaping () -> T) async -> T {
        await withCheckedContinuation { c in
            DispatchQueue.global(qos: .userInitiated).async { c.resume(returning: work()) }
        }
    }

    func refresh() async {
        let r = await bg { (which("kirocc"), which("claude"), which("brew"), Keychain.get() != nil, portOpen()) }
        (hasKirocc, hasClaude, hasBrew, hasKey, serverUp) = r
    }

    private func tick() {
        serverUp = portOpen()
        refreshProfiles() // picks up a login finished in Terminal
        // Watchdog: if Kiro mode is on but the proxy died, bring it back.
        if enabled, !serverUp, busy == nil, Date().timeIntervalSince(lastRestart) > 10 {
            lastRestart = Date()
            Task { await startServerOnly() }
        }
    }

    private func startServerOnly() async {
        guard let key = await bg({ Keychain.get() }) else { return }
        let err: String? = await bg {
            do { try Server.start(key: key); return nil } catch { return error.localizedDescription }
        }
        if let err { error = err }
        serverUp = portOpen()
    }

    func setEnabled(_ on: Bool) async {
        error = nil
        busy = on ? "Starting Kiro proxy…" : "Switching back to normal Claude…"
        defer { busy = nil }
        if on {
            guard let key = await bg({ Keychain.get() }) else { error = "Add your Kiro API key first."; enabled = false; return }
            let err: String? = await bg {
                do {
                    try Server.start(key: key)
                    try ClaudeSettings.apply(on: true)
                    return nil
                } catch { return error.localizedDescription }
            }
            if let err {
                error = err
                await bg { try? ClaudeSettings.apply(on: false) }
                enabled = false
            } else {
                enabled = true
            }
        } else {
            let err: String? = await bg {
                do { try ClaudeSettings.apply(on: false) } catch { return error.localizedDescription }
                Server.stop()
                return nil
            }
            error = err
            enabled = false
        }
        UserDefaults.standard.set(enabled, forKey: "enabled")
        serverUp = portOpen()
    }

    func saveKey() async {
        let key = keyDraft.trimmingCharacters(in: .whitespacesAndNewlines)
        guard key.hasPrefix("ksk_"), key.count > 10 else { error = "That doesn't look like a Kiro key (it starts with ksk_)."; return }
        error = nil
        let ok = await bg { Keychain.set(key) }
        guard ok else { error = "Couldn't save the key to Keychain."; return }
        keyDraft = ""
        editingKey = false
        hasKey = true
        if enabled { // restart proxy with the new key
            busy = "Restarting proxy with new key…"
            await bg { Server.stop() }
            busy = nil
            await setEnabled(true)
        }
    }

    func install(_ what: String) async {
        error = nil
        let (label, cmd, log): (String, String, String) = what == "kirocc"
            ? ("Installing kirocc…", "brew install --cask d-kuro/tap/kirocc", "install-kirocc.log")
            : ("Installing Claude Code…", "curl -fsSL https://claude.ai/install.sh | bash", "install-claude.log")
        busy = label
        let logPath = kLogDir + "/" + log
        let r = await bg { () -> Int32 in
            try? FileManager.default.createDirectory(atPath: kLogDir, withIntermediateDirectories: true)
            return sh("(\(cmd)) > \(shellQuote(logPath)) 2>&1").code
        }
        busy = nil
        if r != 0 { error = "Install failed — see ~/Library/Logs/ClaudeSwitch/\(log)" }
        await refresh()
    }

    func installHomebrew() {
        runInTerminal("/bin/bash -c \"$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)\"; echo; echo 'Done! Go back to the Claude Switch menu and click Check again.'", name: "install-homebrew")
    }

    func openClaudeInFolder() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.prompt = "Open Claude Here"
        panel.message = "Choose a project folder"
        NSApp.activate(ignoringOtherApps: true)
        guard panel.runModal() == .OK, let url = panel.url else { return }
        runInTerminal("cd \(shellQuote(url.path)) && clear && claude", name: "launch")
    }

    func runInTerminal(_ command: String, name: String) {
        try? FileManager.default.createDirectory(atPath: kSupportDir, withIntermediateDirectories: true)
        let path = kSupportDir + "/\(name).command"
        let script = "#!/bin/bash\nexport PATH=\"\(kPathEnv):$PATH\"\n\(command)\n"
        try? script.write(toFile: path, atomically: true, encoding: .utf8)
        chmod(path, 0o755)
        NSWorkspace.shared.open([URL(fileURLWithPath: path)],
                                withApplicationAt: URL(fileURLWithPath: "/System/Applications/Utilities/Terminal.app"),
                                configuration: NSWorkspace.OpenConfiguration())
    }

    // MARK: Accounts

    func refreshProfiles() {
        let list = Profiles.load()
        if list != profiles { profiles = list }
        activeProfileID = Profiles.activeID(in: list)
        var found: [String: String] = [:]
        for p in list { if let e = Profiles.email(p.id) { found[p.id] = e } }
        if found != emails { emails = found; refreshUsage() } // e.g. a login just finished
    }

    /// Refreshes plan usage for signed-in accounts (skips ones checked in the last 2 minutes unless forced).
    func refreshUsage(force: Bool = false) {
        for p in profiles where emails[p.id] != nil && !loadingUsage.contains(p.id) {
            if !force, let t = usageUpdated[p.id], Date().timeIntervalSince(t) < 120 { continue }
            loadingUsage.insert(p.id)
            let id = p.id
            Task {
                let result = await bg { Usage.fetch(id) }
                if let result { usage[id] = result }
                usageUpdated[id] = Date()
                loadingUsage.remove(id)
            }
        }
    }

    /// New `claude` sessions (any terminal) use this account from now on.
    func switchTo(_ id: String) {
        error = nil
        do {
            try ClaudeSettings.setConfigDir(id == kDefaultProfileID ? nil : Profiles.dir(id))
        } catch { self.error = error.localizedDescription }
        refreshProfiles()
    }

    func startAdding() { addingProfile = true; renamingID = nil; nameDraft = ""; error = nil }

    func confirmAdd() {
        let name = cleanName(nameDraft)
        guard !name.isEmpty else { error = "Give the account a name, e.g. Work or Personal."; return }
        do {
            let p = try Profiles.create(name: name)
            profiles.append(p)
            Profiles.save(profiles)
            addingProfile = false
            nameDraft = ""
            login(p.id)
        } catch { self.error = "Couldn't create the profile: \(error.localizedDescription)" }
    }

    func startRename(_ id: String) {
        renamingID = id
        addingProfile = false
        nameDraft = profiles.first { $0.id == id }?.name ?? ""
        error = nil
    }

    func confirmRename() {
        guard let id = renamingID else { return }
        let name = cleanName(nameDraft)
        guard !name.isEmpty else { error = "The name can't be empty."; return }
        if let i = profiles.firstIndex(where: { $0.id == id }) { profiles[i].name = name }
        Profiles.save(profiles)
        renamingID = nil
        nameDraft = ""
    }

    func cancelEditing() { renamingID = nil; addingProfile = false; nameDraft = ""; error = nil }

    /// Opens Claude Code's own sign-in for this profile in Terminal (done once per account).
    func login(_ id: String) {
        if id == kDefaultProfileID {
            // The default folder can only be signed into while it is the active one.
            if activeProfileID != kDefaultProfileID { switchTo(kDefaultProfileID) }
            runInTerminal("unset CLAUDE_CONFIG_DIR; clear; echo 'Sign in to your Claude account in the browser…'; claude auth login; echo; echo 'Done. You can close this window.'", name: "login")
        } else {
            let dir = shellQuote(Profiles.dir(id))
            runInTerminal("export CLAUDE_CONFIG_DIR=\(dir); clear; echo 'Sign in to your Claude account in the browser…'; claude auth login; echo; echo 'Done. You can close this window.'", name: "login")
        }
    }

    func deleteProfile(_ id: String) {
        guard id != kDefaultProfileID, let p = profiles.first(where: { $0.id == id }) else { return }
        let alert = NSAlert()
        alert.messageText = "Remove \"\(p.name)\"?"
        alert.informativeText = "Claude Code will sign this account out on this Mac. Your shared settings, skills and history are not touched."
        alert.addButton(withTitle: "Remove")
        alert.addButton(withTitle: "Cancel")
        alert.alertStyle = .warning
        NSApp.activate(ignoringOtherApps: true)
        guard alert.runModal() == .alertFirstButtonReturn else { return }
        if activeProfileID == id { switchTo(kDefaultProfileID) }
        do {
            try Profiles.delete(id)
            profiles.removeAll { $0.id == id }
            Profiles.save(profiles)
        } catch { self.error = "Couldn't remove the profile: \(error.localizedDescription)" }
        refreshProfiles()
    }

    private func cleanName(_ s: String) -> String {
        String(s.trimmingCharacters(in: .whitespacesAndNewlines).prefix(30))
    }

    func toggleLaunchAtLogin(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch {
            self.error = "Launch at login failed: \(error.localizedDescription). Move the app to Applications first."
        }
        launchAtLogin = SMAppService.mainApp.status == .enabled
    }

    func showLogs() {
        try? FileManager.default.createDirectory(atPath: kLogDir, withIntermediateDirectories: true)
        NSWorkspace.shared.open(URL(fileURLWithPath: kLogDir))
    }

    /// Called on quit/logout: always leave Claude Code in its normal state.
    nonisolated static func cleanupOnQuit() {
        try? ClaudeSettings.apply(on: false)
        Server.stop()
    }
}

// MARK: - UI

struct MenuView: View {
    @ObservedObject var m: AppModel

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            header
            Divider()
            if m.ready && !m.editingKey { mainSection } else { setupSection }
            if m.hasClaude && !m.editingKey {
                Divider()
                accountsSection
            }
            if let busy = m.busy {
                HStack(spacing: 8) { ProgressView().controlSize(.small); Text(busy).font(.callout) }
            }
            if let err = m.error {
                Label(err, systemImage: "exclamationmark.triangle.fill")
                    .font(.callout).foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Divider()
            footer
        }
        .padding(14)
        .frame(width: 360)
        .onAppear { m.refreshProfiles(); m.refreshUsage() }
    }

    // MARK: Accounts

    var accountsSection: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(spacing: 10) {
                Text("Accounts").font(.subheadline.weight(.semibold))
                Spacer()
                Button { m.refreshUsage(force: true) } label: {
                    Image(systemName: "arrow.clockwise")
                        .rotationEffect(.degrees(m.loadingUsage.isEmpty ? 0 : 360))
                        .animation(m.loadingUsage.isEmpty ? .default : .linear(duration: 1).repeatForever(autoreverses: false),
                                   value: m.loadingUsage.isEmpty)
                }
                .buttonStyle(.borderless)
                .help("Refresh usage")
                Button { m.startAdding() } label: { Image(systemName: "plus") }
                    .buttonStyle(.borderless)
                    .help("Add another Claude account")
                    .disabled(m.addingProfile)
            }

            if m.enabled {
                Label("Kiro is ON, so new sessions use Kiro. Turn it off to use an account.", systemImage: "info.circle")
                    .font(.caption).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }

            ForEach(m.profiles) { p in AccountCard(m: m, profile: p) }

            if m.addingProfile {
                VStack(alignment: .leading, spacing: 6) {
                    Text("New account").font(.caption.weight(.semibold)).foregroundStyle(.secondary)
                    NameEditor(m: m, placeholder: "Name, e.g. Personal", action: "Add & Log in") { m.confirmAdd() }
                    Text("A Terminal window opens Claude's own sign-in. Log in with the other account.")
                        .font(.caption2).foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
                .padding(10)
                .background(RoundedRectangle(cornerRadius: 10).strokeBorder(Color.accentColor.opacity(0.5), style: StrokeStyle(lineWidth: 1, dash: [4, 3])))
            }

            if !m.enabled {
                Text("New `claude` sessions use the active account. Restart sessions that are already open.")
                    .font(.caption2).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    var header: some View {
        HStack(spacing: 10) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 34, height: 34)
            VStack(alignment: .leading, spacing: 2) {
                Text("Claude Switch").font(.headline)
                HStack(spacing: 5) {
                    Circle().fill(m.enabled ? (m.serverUp ? Color.green : Color.orange) : Color.accentColor)
                        .frame(width: 7, height: 7)
                    Text(m.enabled ? (m.serverUp ? "Using Kiro API" : "Proxy starting…") : "Using \(m.activeProfileName)")
                        .font(.caption).foregroundStyle(.secondary)
                        .lineLimit(1)
                }
            }
            Spacer()
        }
    }

    var mainSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            Toggle(isOn: Binding(get: { m.enabled }, set: { v in Task { await m.setEnabled(v) } })) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Use Kiro API").font(.body.weight(.semibold))
                    Text(m.enabled
                         ? "New `claude` sessions in any terminal or repo use Kiro."
                         : "Claude Code uses your normal account.")
                        .font(.caption).foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            .toggleStyle(.switch)
            .disabled(m.busy != nil)

            if m.enabled {
                Text("Already-open Claude sessions keep their old setting — restart them.")
                    .font(.caption2).foregroundStyle(.secondary)
            }

            Button { m.openClaudeInFolder() } label: {
                Label("Open Claude in a Folder…", systemImage: "folder")
            }
            .buttonStyle(.link)
        }
    }

    var setupSection: some View {
        VStack(alignment: .leading, spacing: 10) {
            if !m.editingKey {
                Text("Setup").font(.subheadline.weight(.semibold))
                stepRow(done: m.hasKirocc, title: "Install kirocc (Kiro proxy)") {
                    if m.hasBrew {
                        Button("Install") { Task { await m.install("kirocc") } }
                    } else {
                        Button("Get Homebrew") { m.installHomebrew() }
                    }
                }
                stepRow(done: m.hasClaude, title: "Install Claude Code") {
                    Button("Install") { Task { await m.install("claude") } }
                }
                stepRow(done: m.hasKey, title: "Add your Kiro API key") { EmptyView() }
            } else {
                Text("Change Kiro API key").font(.subheadline.weight(.semibold))
            }
            if !m.hasKey || m.editingKey {
                HStack {
                    SecureField("ksk_…", text: $m.keyDraft)
                        .textFieldStyle(.roundedBorder)
                        .onSubmit { Task { await m.saveKey() } }
                    Button("Save") { Task { await m.saveKey() } }
                        .keyboardShortcut(.defaultAction)
                    if m.editingKey { Button("Cancel") { m.editingKey = false; m.keyDraft = "" } }
                }
                Text("Stored securely in your macOS Keychain.").font(.caption2).foregroundStyle(.secondary)
            }
            if !m.editingKey && !m.ready {
                Button("Check again") { Task { await m.refresh() } }.buttonStyle(.link).font(.caption)
            }
        }
        .disabled(m.busy != nil)
    }

    func stepRow<Content: View>(done: Bool, title: String, @ViewBuilder action: () -> Content) -> some View {
        HStack {
            Image(systemName: done ? "checkmark.circle.fill" : "circle")
                .foregroundStyle(done ? Color.green : Color.secondary)
            Text(title).font(.callout)
            Spacer()
            if !done { action().controlSize(.small) }
        }
    }

    var footer: some View {
        VStack(alignment: .leading, spacing: 6) {
            if m.ready {
                Toggle("Launch at login", isOn: Binding(get: { m.launchAtLogin }, set: { m.toggleLaunchAtLogin($0) }))
                    .toggleStyle(.checkbox).font(.callout)
            }
            HStack(spacing: 14) {
                if m.hasKey && !m.editingKey {
                    Button("Change API Key") { m.editingKey = true; m.error = nil }
                }
                Button("Logs") { m.showLogs() }
                Spacer()
                Button("Quit") { NSApp.terminate(nil) }
            }
            .buttonStyle(.link).font(.callout)
        }
    }
}

// MARK: - Account card

struct AccountCard: View {
    @ObservedObject var m: AppModel
    let profile: Profile
    var hover: Bool { m.hoveredID == profile.id }

    private static let palette: [Color] = [
        Color(red: 0.45, green: 0.22, blue: 0.75), Color(red: 0.85, green: 0.47, blue: 0.34),
        Color(red: 0.13, green: 0.55, blue: 0.85), Color(red: 0.16, green: 0.62, blue: 0.45),
        Color(red: 0.80, green: 0.30, blue: 0.55), Color(red: 0.90, green: 0.62, blue: 0.15),
    ]

    var active: Bool { m.activeProfileID == profile.id }
    var email: String? { m.emails[profile.id] }
    var tint: Color { Self.palette[profile.id.unicodeScalars.reduce(0) { $0 + Int($1.value) } % Self.palette.count] }
    var initial: String { String(profile.name.trimmingCharacters(in: .whitespaces).prefix(1)).uppercased() }

    var body: some View {
        VStack(alignment: .leading, spacing: 9) {
            HStack(spacing: 10) {
                ZStack {
                    Circle().fill(tint.gradient)
                    Text(initial.isEmpty ? "?" : initial)
                        .font(.system(size: 13, weight: .bold)).foregroundStyle(.white)
                }
                .frame(width: 30, height: 30)

                if m.renamingID == profile.id {
                    NameEditor(m: m, placeholder: "Name", action: "Save") { m.confirmRename() }
                } else {
                    VStack(alignment: .leading, spacing: 2) {
                        HStack(spacing: 6) {
                            Text(profile.name).font(.callout.weight(.semibold)).lineLimit(1)
                            if active {
                                Text("ACTIVE")
                                    .font(.system(size: 8.5, weight: .bold)).tracking(0.4)
                                    .padding(.horizontal, 5).padding(.vertical, 2)
                                    .background(Capsule().fill(Color.accentColor.opacity(0.18)))
                                    .foregroundStyle(Color.accentColor)
                            }
                        }
                        Text(email ?? "Not signed in")
                            .font(.caption2)
                            .foregroundStyle(email == nil ? Color.orange : Color.secondary)
                            .lineLimit(1).truncationMode(.middle)
                    }
                    Spacer(minLength: 4)
                    if email == nil {
                        Button("Log in") { m.login(profile.id) }
                            .controlSize(.small).buttonStyle(.borderedProminent)
                    } else if !active {
                        Button("Use") { m.switchTo(profile.id) }.controlSize(.small)
                    }
                    Menu {
                        Button("Rename…") { m.startRename(profile.id) }
                        Button(email == nil ? "Log in" : "Log in again") { m.login(profile.id) }
                        if profile.id != kDefaultProfileID {
                            Divider()
                            Button("Remove…", role: .destructive) { m.deleteProfile(profile.id) }
                        }
                    } label: {
                        Image(systemName: "ellipsis").frame(width: 18, height: 18)
                    }
                    .menuStyle(.borderlessButton)
                    .menuIndicator(.hidden)
                    .fixedSize()
                }
            }

            if email != nil && m.renamingID != profile.id { usageView }
        }
        .padding(10)
        .background(
            RoundedRectangle(cornerRadius: 10)
                .fill(active ? Color.accentColor.opacity(0.08) : Color.primary.opacity(hover ? 0.07 : 0.04))
        )
        .overlay(
            RoundedRectangle(cornerRadius: 10)
                .strokeBorder(active ? Color.accentColor.opacity(0.5) : Color.primary.opacity(0.08), lineWidth: 1)
        )
        .contentShape(Rectangle())
        .onHover { inside in
            if inside { m.hoveredID = profile.id } else if m.hoveredID == profile.id { m.hoveredID = nil }
        }
        .onTapGesture { if !active && email != nil && m.renamingID == nil { m.switchTo(profile.id) } }
        .help(active ? "Active account" : (email == nil ? "Log in to use this account" : "Click to use this account"))
        .animation(.easeOut(duration: 0.15), value: active)
    }

    @ViewBuilder
    var usageView: some View {
        if let limits = m.usage[profile.id], !limits.isEmpty {
            HStack(alignment: .top, spacing: 14) {
                ForEach(limits.prefix(2)) { UsageBar(limit: $0) }
            }
        } else if m.loadingUsage.contains(profile.id) {
            HStack(spacing: 6) {
                ProgressView().controlSize(.mini)
                Text("Checking usage…").font(.caption2).foregroundStyle(.secondary)
            }
        } else {
            Text("Usage not available yet").font(.caption2).foregroundStyle(.tertiary)
        }
    }
}

struct UsageBar: View {
    let limit: UsageLimit

    var color: Color { limit.percent >= 85 ? .red : limit.percent >= 60 ? .orange : .green }

    var body: some View {
        VStack(alignment: .leading, spacing: 3) {
            HStack(spacing: 4) {
                Text(limit.label).font(.caption2.weight(.medium))
                Spacer(minLength: 2)
                Text("\(limit.percent)%").font(.caption2.weight(.semibold).monospacedDigit()).foregroundStyle(color)
            }
            GeometryReader { g in
                ZStack(alignment: .leading) {
                    Capsule().fill(Color.primary.opacity(0.1))
                    Capsule().fill(color.gradient)
                        .frame(width: max(5, g.size.width * CGFloat(limit.percent) / 100))
                }
            }
            .frame(height: 5)
            if let resets = limit.resets {
                Text("Resets \(resets)").font(.system(size: 9.5)).foregroundStyle(.secondary).lineLimit(1)
            }
        }
        .frame(maxWidth: .infinity)
        .animation(.easeOut(duration: 0.4), value: limit.percent)
    }
}

struct NameEditor: View {
    @ObservedObject var m: AppModel
    let placeholder: String
    let action: String
    let onSave: () -> Void

    var body: some View {
        HStack(spacing: 6) {
            TextField(placeholder, text: $m.nameDraft)
                .textFieldStyle(.roundedBorder)
                .onSubmit(onSave)
            Button(action, action: onSave)
                .keyboardShortcut(.defaultAction)
                .buttonStyle(.borderedProminent)
            Button("Cancel") { m.cancelEditing() }
        }
        .controlSize(.small)
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationWillTerminate(_ notification: Notification) {
        AppModel.cleanupOnQuit()
    }
}

@main
struct ClaudeSwitchApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) var delegate
    @StateObject private var model = AppModel()

    var body: some Scene {
        MenuBarExtra {
            MenuView(m: model)
        } label: {
            Image(systemName: model.enabled ? "arrow.left.arrow.right.circle.fill" : "arrow.left.arrow.right.circle")
        }
        .menuBarExtraStyle(.window)
    }
}
