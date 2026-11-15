using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace ClaudeSwitch
{
    /// <summary>Starts / stops the bundled kirocc.exe proxy on port 3456.</summary>
    static class Kirocc
    {
        public static bool IsPortOpen()
        {
            using (var client = new TcpClient())
            {
                try
                {
                    var result = client.BeginConnect("127.0.0.1", AppPaths.Port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(300)) return false;
                    client.EndConnect(result);
                    return true;
                }
                catch { return false; }
            }
        }

        static Process[] Running() => Process.GetProcessesByName("kirocc");

        /// <summary>Starts kirocc (or reuses one already running). Blocks up to ~10 s.</summary>
        public static void Start(string key)
        {
            if (IsPortOpen())
            {
                if (Running().Length == 0)
                    throw new InvalidOperationException("Port " + AppPaths.Port + " is used by another app. Close it and try again.");
                return; // a kirocc is already running - reuse it
            }
            if (!File.Exists(AppPaths.KiroccExe))
                throw new InvalidOperationException("kirocc.exe is missing. Reinstall Claude Switch.");

            var psi = new ProcessStartInfo(AppPaths.KiroccExe,
                "-port " + AppPaths.Port + " -log-file \"" + AppPaths.ServerLog + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = AppPaths.AppDir,
            };
            // The key goes only into kirocc's own environment.
            psi.EnvironmentVariables["KIRO_API_KEY"] = key;
            Process.Start(psi);

            for (int i = 0; i < 40; i++)
            {
                if (IsPortOpen()) { AppPaths.Log("kirocc started"); return; }
                Thread.Sleep(250);
            }
            throw new InvalidOperationException("kirocc did not start. Open Logs for details.");
        }

        public static void Stop()
        {
            foreach (var p in Running())
            {
                try { p.Kill(); p.WaitForExit(3000); AppPaths.Log("kirocc stopped"); }
                catch (Exception e) { AppPaths.Log("Could not stop kirocc: " + e.Message); }
            }
        }
    }
}
