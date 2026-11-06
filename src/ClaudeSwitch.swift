// Claude Switch — menu bar switch that routes Claude Code through the kirocc proxy.
//
// ON : starts kirocc with the Kiro API key (from Keychain) and adds
//      ANTHROPIC_BASE_URL / ANTHROPIC_AUTH_TOKEN to ~/.claude/settings.json "env",
//      so every new `claude` session (any terminal, any repo, IDE) uses Kiro.
// OFF: removes those two entries and stops kirocc — Claude Code is back to normal.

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

    /// Adds (on) or removes (off) our two env vars. Leaves everything else intact.
    static func apply(on: Bool) throws {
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
        if on {
            env["ANTHROPIC_BASE_URL"] = kBaseURL
            env["ANTHROPIC_AUTH_TOKEN"] = kDummyToken
        } else {
            if env["ANTHROPIC_BASE_URL"] as? String == kBaseURL { env.removeValue(forKey: "ANTHROPIC_BASE_URL") }
            if env["ANTHROPIC_AUTH_TOKEN"] as? String == kDummyToken { env.removeValue(forKey: "ANTHROPIC_AUTH_TOKEN") }
        }
        if env.isEmpty { root.removeValue(forKey: "env") } else { root["env"] = env }
        let out = try JSONSerialization.data(withJSONObject: root, options: [.prettyPrinted, .withoutEscapingSlashes])
        try out.write(to: URL(fileURLWithPath: kSettingsPath), options: .atomic)
    }

    static func isOn() -> Bool {
        guard let data = FileManager.default.contents(atPath: kSettingsPath),
              let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let env = root["env"] as? [String: Any] else { return false }
        return env["ANTHROPIC_BASE_URL"] as? String == kBaseURL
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

    var ready: Bool { hasKirocc && hasClaude && hasKey }
    private var timer: Timer?
    private var lastRestart = Date.distantPast

    init() {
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
        .frame(width: 320)
    }

    var header: some View {
        HStack(spacing: 10) {
            Image(nsImage: NSApp.applicationIconImage).resizable().frame(width: 34, height: 34)
            VStack(alignment: .leading, spacing: 2) {
                Text("Claude Switch").font(.headline)
                HStack(spacing: 5) {
                    Circle().fill(m.enabled && m.serverUp ? Color.green : Color.secondary.opacity(0.5))
                        .frame(width: 7, height: 7)
                    Text(m.enabled ? (m.serverUp ? "Using Kiro API" : "Proxy starting…") : "Normal Claude Code")
                        .font(.caption).foregroundStyle(.secondary)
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
