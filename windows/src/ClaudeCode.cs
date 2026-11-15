using System;
using System.Diagnostics;
using System.IO;

namespace ClaudeSwitch
{
    /// <summary>Finds, installs and launches Claude Code.</summary>
    static class ClaudeCode
    {
        /// <summary>Full path of claude.exe / claude.cmd, or null.</summary>
        public static string Find()
        {
            // Read PATH fresh from the registry so a just-finished install is picked up.
            var path = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) + ";" +
                       Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine);
            foreach (var dir in path.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var name in new[] { "claude.exe", "claude.cmd" })
                {
                    try
                    {
                        var candidate = Path.Combine(Environment.ExpandEnvironmentVariables(dir.Trim().Trim('"')), name);
                        if (File.Exists(candidate)) return candidate;
                    }
                    catch { /* ignore malformed PATH entries */ }
                }
            }
            var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "claude.exe");
            return File.Exists(fallback) ? fallback : null;
        }

        /// <summary>Runs the official installer in a visible PowerShell window.</summary>
        public static void Install()
        {
            const string command =
                "Write-Host 'Installing Claude Code...' -ForegroundColor Cyan; " +
                "irm https://claude.ai/install.ps1 | iex; " +
                "Write-Host ''; Write-Host 'Done! You can close this window.' -ForegroundColor Green";
            Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -NoExit -Command \"" + command + "\"") { UseShellExecute = true });
        }

        /// <summary>Opens Windows Terminal (or PowerShell) in a folder and runs claude.</summary>
        public static void OpenInFolder(string dir, string claudePath)
        {
            var run = "& '" + claudePath.Replace("'", "''") + "'";
            var quotedDir = "\"" + (dir.EndsWith("\\") ? dir + "." : dir) + "\"";
            if (FindOnPath("wt.exe") != null)
            {
                Process.Start(new ProcessStartInfo("wt.exe",
                    "-d " + quotedDir + " powershell.exe -NoExit -Command \"" + run + "\"") { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo("powershell.exe", "-NoExit -Command \"" + run + "\"")
                {
                    UseShellExecute = true,
                    WorkingDirectory = dir,
                });
            }
        }

        static string FindOnPath(string exe)
        {
            var windowsApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");
            var path = Environment.GetEnvironmentVariable("PATH") + ";" + windowsApps;
            foreach (var dir in path.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var candidate = Path.Combine(dir.Trim().Trim('"'), exe);
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }
            return null;
        }
    }
}
