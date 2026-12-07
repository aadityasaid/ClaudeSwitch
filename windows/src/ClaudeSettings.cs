using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ClaudeSwitch
{
    /// <summary>
    /// Edits the "env" section of Claude Code's user settings (%USERPROFILE%\.claude\settings.json):
    /// the two Kiro entries and CLAUDE_CONFIG_DIR (which account new sessions use).
    /// Everything else in the file is left as it is.
    /// </summary>
    static class ClaudeSettings
    {
        // Settable so the logic can be tested against a copy of the file.
        public static string SettingsPath = AppPaths.SettingsPath;
        public static string BackupPath = AppPaths.SettingsBackup;

        /// <summary>Extra settings files to keep in sync (profile copies where a link wasn't possible).</summary>
        public static Func<IEnumerable<string>> ExtraFiles = () => new string[0];

        const string BaseUrlKey = "ANTHROPIC_BASE_URL";
        const string TokenKey = "ANTHROPIC_AUTH_TOKEN";
        const string ConfigDirKey = "CLAUDE_CONFIG_DIR";
        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        /// <summary>Adds (on) or removes (off) the two Kiro entries.</summary>
        public static void Apply(bool on)
        {
            UpdateEnv(env =>
            {
                if (on)
                {
                    env.Set(BaseUrlKey, AppPaths.BaseUrl);
                    env.Set(TokenKey, AppPaths.DummyToken);
                }
                else
                {
                    // Only remove values we set, never the user's own.
                    if (env.Get(BaseUrlKey) as string == AppPaths.BaseUrl) env.Remove(BaseUrlKey);
                    if (env.Get(TokenKey) as string == AppPaths.DummyToken) env.Remove(TokenKey);
                }
            }, syncCopies: true);
        }

        /// <summary>Points every new claude session at a profile folder (null = the default .claude).</summary>
        public static void SetConfigDir(string dir)
        {
            UpdateEnv(env =>
            {
                if (dir != null) env.Set(ConfigDirKey, dir);
                else env.Remove(ConfigDirKey);
            }, syncCopies: false);
        }

        public static bool IsOn() => Env()?.Get(BaseUrlKey) as string == AppPaths.BaseUrl;

        public static string ConfigDir() => Env()?.Get(ConfigDirKey) as string;

        static JsonObject Env()
        {
            try
            {
                var root = Json.Parse(File.ReadAllText(SettingsPath, Encoding.UTF8)) as JsonObject;
                return root?.Get("env") as JsonObject;
            }
            catch { return null; }
        }

        static void UpdateEnv(Action<JsonObject> mutate, bool syncCopies)
        {
            UpdateFile(SettingsPath, mutate, backup: true);
            if (!syncCopies) return;
            foreach (var copy in ExtraFiles())
            {
                try { UpdateFile(copy, mutate, backup: false); }
                catch (Exception e) { AppPaths.Log("Could not sync " + copy + ": " + e.Message); }
            }
        }

        static void UpdateFile(string path, Action<JsonObject> mutate, bool backup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            JsonObject root = null;
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path, Encoding.UTF8);
                if (text.Trim().Length > 0)
                {
                    try { root = Json.Parse(text) as JsonObject; } catch (FormatException) { root = null; }
                    if (root == null) throw new InvalidOperationException(path + " is not valid JSON - fix it and try again.");
                    if (backup && !File.Exists(BackupPath)) File.Copy(path, BackupPath);
                }
            }
            if (root == null) root = new JsonObject();

            var env = root.Get("env") as JsonObject ?? new JsonObject();
            mutate(env);
            if (env.Count > 0) root.Set("env", env);
            else root.Remove("env");

            WriteAtomic(path, Json.Write(root) + "\n");
        }

        static void WriteAtomic(string path, string text)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text, Utf8NoBom);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
