using System;
using System.IO;
using System.Text;

namespace ClaudeSwitch
{
    /// <summary>
    /// Adds / removes our two entries in the "env" section of Claude Code's user settings
    /// (%USERPROFILE%\.claude\settings.json). Everything else in the file is left as it is.
    /// </summary>
    static class ClaudeSettings
    {
        // Settable so the logic can be tested against a copy of the file.
        public static string SettingsPath = AppPaths.SettingsPath;
        public static string BackupPath = AppPaths.SettingsBackup;

        const string BaseUrlKey = "ANTHROPIC_BASE_URL";
        const string TokenKey = "ANTHROPIC_AUTH_TOKEN";
        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static void Apply(bool on)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));

            JsonObject root = null;
            if (File.Exists(SettingsPath))
            {
                var text = File.ReadAllText(SettingsPath, Encoding.UTF8);
                if (text.Trim().Length > 0)
                {
                    try { root = Json.Parse(text) as JsonObject; } catch (FormatException) { root = null; }
                    if (root == null) throw new InvalidOperationException(SettingsPath + " is not valid JSON - fix it and try again.");
                    if (!File.Exists(BackupPath)) File.Copy(SettingsPath, BackupPath);
                }
            }
            if (root == null) root = new JsonObject();

            var env = root.Get("env") as JsonObject ?? new JsonObject();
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

            if (env.Count > 0) root.Set("env", env);
            else root.Remove("env");

            WriteAtomic(SettingsPath, Json.Write(root) + "\n");
        }

        public static bool IsOn()
        {
            try
            {
                var root = Json.Parse(File.ReadAllText(SettingsPath, Encoding.UTF8)) as JsonObject;
                var env = root?.Get("env") as JsonObject;
                return env?.Get(BaseUrlKey) as string == AppPaths.BaseUrl;
            }
            catch { return false; }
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
