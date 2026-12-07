using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace ClaudeSwitch
{
    /// <summary>A named Claude account (one Claude Code config folder).</summary>
    sealed class Profile
    {
        public string Id;
        public string Name;
    }

    /// <summary>
    /// Claude account profiles. Each extra account gets its own Claude Code config folder
    /// (CLAUDE_CONFIG_DIR), the method Anthropic documents for multiple accounts: every folder
    /// holds its own login, done once through Claude Code's own sign-in. This app never reads,
    /// copies or stores Claude login tokens. Settings, skills, history etc. are linked to
    /// %USERPROFILE%\.claude so all profiles share them.
    /// </summary>
    static class Profiles
    {
        public const string DefaultId = "default";
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude-profiles");
        static readonly string ListFile = Path.Combine(AppPaths.AppDir, "profiles.json");

        /// <summary>Shared with every profile (account-specific files are NOT shared).</summary>
        static readonly string[] SharedDirs = { "skills", "commands", "agents", "plugins", "output-styles", "hooks", "projects", "plans" };
        static readonly string[] SharedFiles = { "settings.json", "settings.local.json", "CLAUDE.md", "keybindings.json", "history.jsonl" };

        public static string Dir(string id) => id == DefaultId ? AppPaths.ClaudeDir : Path.Combine(Root, id);

        public static List<Profile> Load()
        {
            var list = new List<Profile>();
            try
            {
                if (File.Exists(ListFile) && Json.Parse(File.ReadAllText(ListFile, Encoding.UTF8)) is List<object> items)
                {
                    foreach (var o in items.OfType<JsonObject>())
                        if (o.Get("id") is string id && o.Get("name") is string name) list.Add(new Profile { Id = id, Name = name });
                }
            }
            catch (Exception e) { AppPaths.Log("profiles.json: " + e.Message); }
            if (!list.Any(p => p.Id == DefaultId)) list.Insert(0, new Profile { Id = DefaultId, Name = "Default" });
            return list;
        }

        public static void Save(List<Profile> list)
        {
            var arr = new List<object>();
            foreach (var p in list)
            {
                var o = new JsonObject();
                o.Set("id", p.Id);
                o.Set("name", p.Name);
                arr.Add(o);
            }
            File.WriteAllText(ListFile, Json.Write(arr) + "\n", new UTF8Encoding(false));
        }

        /// <summary>The signed-in email, read from Claude Code's account file (no tokens).</summary>
        public static string Email(string id)
        {
            var path = id == DefaultId
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude.json")
                : Path.Combine(Dir(id), ".claude.json");
            try
            {
                if (!File.Exists(path)) return null;
                var root = Json.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject;
                return (root?.Get("oauthAccount") as JsonObject)?.Get("emailAddress") as string;
            }
            catch { return null; }
        }

        public static string ActiveId(List<Profile> list)
        {
            var configured = ClaudeSettings.ConfigDir();
            if (string.IsNullOrEmpty(configured)) return DefaultId;
            var match = list.FirstOrDefault(p => SamePath(Dir(p.Id), configured));
            return match?.Id ?? DefaultId;
        }

        static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>Creates a profile folder with links to the shared .claude items.</summary>
        public static Profile Create(string name)
        {
            var slug = new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) && c < 128 ? c : '-').ToArray());
            slug = string.Join("-", slug.Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries));
            if (slug.Length > 20) slug = slug.Substring(0, 20);
            if (slug.Length == 0) slug = "account";
            var id = slug + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var dir = Dir(id);
            Directory.CreateDirectory(dir);

            if (!File.Exists(AppPaths.SettingsPath)) File.WriteAllText(AppPaths.SettingsPath, "{}\n", new UTF8Encoding(false));

            foreach (var item in SharedDirs)
            {
                var src = Path.Combine(AppPaths.ClaudeDir, item);
                Directory.CreateDirectory(src);
                CreateJunction(Path.Combine(dir, item), src);
            }
            foreach (var item in SharedFiles)
            {
                var src = Path.Combine(AppPaths.ClaudeDir, item);
                if (!File.Exists(src)) continue;
                var dst = Path.Combine(dir, item);
                if (TryFileSymlink(dst, src)) continue;
                // No symlink rights (Developer Mode off): keep a copy of settings.json and
                // let ClaudeSettings sync the Kiro entries into it.
                if (item == "settings.json") File.Copy(src, dst, true);
            }
            return new Profile { Id = id, Name = name };
        }

        /// <summary>Profile settings.json files that are real copies (not links) and need syncing.</summary>
        public static IEnumerable<string> SettingsCopies()
        {
            if (!Directory.Exists(Root)) yield break;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var f = Path.Combine(dir, "settings.json");
                if (File.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0) yield return f;
            }
        }

        /// <summary>Signs the profile out (through Claude Code) and removes its folder (links only, never their targets).</summary>
        public static void Delete(string id)
        {
            if (id == DefaultId) return;
            var dir = Path.GetFullPath(Dir(id));
            if (!dir.StartsWith(Path.GetFullPath(Root) + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Refusing to delete an unexpected folder.");
            if (Email(id) != null) RunClaude("auth logout", dir, 30000);
            DeleteTree(dir);
        }

        static void DeleteTree(string dir)
        {
            foreach (var entry in Directory.GetFileSystemEntries(dir))
            {
                var attrs = File.GetAttributes(entry);
                bool isDir = (attrs & FileAttributes.Directory) != 0;
                bool isLink = (attrs & FileAttributes.ReparsePoint) != 0;
                if (isDir && isLink) Directory.Delete(entry, false);  // removes the junction only
                else if (isDir) DeleteTree(entry);
                else { File.SetAttributes(entry, FileAttributes.Normal); File.Delete(entry); }
            }
            Directory.Delete(dir, false);
        }

        /// <summary>Runs claude with a profile's config folder. Returns stdout (or null on timeout/failure).</summary>
        public static string RunClaude(string args, string configDir, int timeoutMs)
        {
            var claude = ClaudeCode.Find();
            if (claude == null) return null;
            var cwd = Path.Combine(AppPaths.AppDir, "usage-cwd");
            Directory.CreateDirectory(cwd);
            var psi = new ProcessStartInfo(claude, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = cwd,
            };
            foreach (var k in new[] { "ANTHROPIC_BASE_URL", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_API_KEY", "CLAUDE_CODE_OAUTH_TOKEN", "CLAUDE_CONFIG_DIR" })
                psi.EnvironmentVariables.Remove(k);
            if (configDir != null) psi.EnvironmentVariables["CLAUDE_CONFIG_DIR"] = configDir;
            try
            {
                using (var p = Process.Start(psi))
                {
                    var stdout = p.StandardOutput.ReadToEndAsync();
                    p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return null; }
                    return stdout.Result;
                }
            }
            catch (Exception e) { AppPaths.Log("claude " + args + ": " + e.Message); return null; }
        }

        // ------------------------------------------------------------------ links
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        static extern bool CreateSymbolicLink(string link, string target, int flags);
        const int SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE = 0x2;

        static bool TryFileSymlink(string link, string target)
        {
            try { return CreateSymbolicLink(link, target, SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE); }
            catch { return false; }
        }

        /// <summary>Directory junction: works without admin rights or Developer Mode.</summary>
        static void CreateJunction(string link, string target)
        {
            if (Directory.Exists(link)) return;
            var psi = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var p = Process.Start(psi)) p.WaitForExit(10000);
        }
    }

    /// <summary>One plan limit from Claude Code's own /usage, e.g. Session 40% (resets Dec 7 at 8pm).</summary>
    sealed class UsageLimit
    {
        public string Label;
        public int Percent;
        public string Resets;
    }

    static class Usage
    {
        /// <summary>
        /// Runs `claude -p /usage` for one profile. User settings are skipped
        /// (--setting-sources project) so neither Kiro mode nor the active-profile redirect
        /// changes which account is asked. Checking usage uses no tokens.
        /// </summary>
        public static List<UsageLimit> Fetch(string id)
        {
            var output = Profiles.RunClaude("-p /usage --setting-sources project",
                id == Profiles.DefaultId ? null : Profiles.Dir(id), 45000);
            var limits = Parse(output ?? "");
            return limits.Count > 0 ? limits : null;
        }

        static readonly System.Text.RegularExpressions.Regex Line = new System.Text.RegularExpressions.Regex(
            @"^Current (.+?): (\d+)% used(?:\s*·\s*resets (.+?))?\s*$",
            System.Text.RegularExpressions.RegexOptions.Multiline);

        public static List<UsageLimit> Parse(string text)
        {
            var list = new List<UsageLimit>();
            foreach (System.Text.RegularExpressions.Match m in Line.Matches(text.Replace("\r", "")))
            {
                var resets = m.Groups[3].Success
                    ? System.Text.RegularExpressions.Regex.Replace(m.Groups[3].Value, @"\s*\([^)]*\)$", "")
                    : null;
                list.Add(new UsageLimit { Label = LabelFor(m.Groups[1].Value), Percent = Math.Min(100, int.Parse(m.Groups[2].Value)), Resets = resets });
            }
            return list;
        }

        static string LabelFor(string raw)
        {
            var s = raw.ToLowerInvariant();
            if (s == "session") return "Session";
            if (s.StartsWith("week"))
            {
                if (s.Contains("all models") || s == "week") return "Week";
                int open = raw.IndexOf('('), close = raw.LastIndexOf(')');
                if (open >= 0 && close > open) return "Week · " + raw.Substring(open + 1, close - open - 1).Replace(" only", "");
            }
            return char.ToUpperInvariant(raw[0]) + raw.Substring(1);
        }
    }
}
