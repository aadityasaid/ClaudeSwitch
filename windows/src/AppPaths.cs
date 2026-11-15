using System;
using System.IO;

namespace ClaudeSwitch
{
    /// <summary>Constants, file locations and the app log.</summary>
    static class AppPaths
    {
        public const string AppName = "Claude Switch";
        public const int Port = 3456;
        public const string BaseUrl = "http://127.0.0.1:3456";
        public const string DummyToken = "dummy";

        static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        /// <summary>%LOCALAPPDATA%\ClaudeSwitch - install folder and app data.</summary>
        public static readonly string AppDir = Path.Combine(LocalAppData, "ClaudeSwitch");
        public static readonly string LogDir = Path.Combine(AppDir, "logs");
        public static readonly string AppLog = Path.Combine(LogDir, "app.log");
        public static readonly string ServerLog = Path.Combine(LogDir, "kirocc.log");
        public static readonly string KeyFile = Path.Combine(AppDir, "key.dat");
        public static readonly string StateFile = Path.Combine(AppDir, "enabled.txt");

        /// <summary>kirocc.exe ships next to ClaudeSwitch.exe.</summary>
        public static readonly string KiroccExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kirocc.exe");

        public static readonly string ClaudeDir = Path.Combine(UserProfile, ".claude");
        public static readonly string SettingsPath = Path.Combine(ClaudeDir, "settings.json");
        public static readonly string SettingsBackup = Path.Combine(ClaudeDir, "settings.json.before-claudeswitch");

        public static void EnsureDirs()
        {
            Directory.CreateDirectory(AppDir);
            Directory.CreateDirectory(LogDir);
        }

        public static void Log(string message)
        {
            try { File.AppendAllText(AppLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine); }
            catch { /* logging must never crash the app */ }
        }
    }
}
