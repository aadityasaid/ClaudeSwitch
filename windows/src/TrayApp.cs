using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace ClaudeSwitch
{
    /// <summary>
    /// The app: tray icon + menu, ON/OFF logic, watchdog. Owns the state shown by <see cref="PanelForm"/>.
    /// </summary>
    sealed class TrayApp : ApplicationContext
    {
        // ------------------------------------------------------------------ state
        public bool Enabled { get; private set; }
        public bool ServerUp { get; private set; }
        public bool HasKirocc { get; private set; }
        public bool HasClaude { get; private set; }
        public bool HasKey { get; private set; }
        public bool EditingKey { get; private set; }
        public bool Busy { get; private set; }
        public bool Quitting { get; private set; }
        public string LastError { get; private set; }
        public string Info { get; private set; }

        public bool Ready => HasKirocc && HasClaude && HasKey;

        // Claude account profiles
        public List<Profile> Profiles { get; private set; } = ClaudeSwitch.Profiles.Load();
        public string ActiveProfileId { get; private set; } = ClaudeSwitch.Profiles.DefaultId;
        public Dictionary<string, string> Emails { get; private set; } = new Dictionary<string, string>();
        public Dictionary<string, List<UsageLimit>> UsageById { get; } = new Dictionary<string, List<UsageLimit>>();
        readonly Dictionary<string, DateTime> usageUpdated = new Dictionary<string, DateTime>();
        public HashSet<string> LoadingUsage { get; } = new HashSet<string>();
        public string RenamingId { get; private set; }
        public bool AddingProfile { get; private set; }
        public string ActiveProfileName => Profiles.FirstOrDefault(p => p.Id == ActiveProfileId)?.Name ?? "Default";

        public string StatusText =>
            Busy ? "Working..." :
            Enabled && ServerUp ? "Using Kiro API" :
            Enabled ? "Proxy starting..." :
            "Normal Claude Code";

        // ------------------------------------------------------------------ UI
        readonly Icon iconOn = TrayIcons.Create(true);
        readonly Icon iconOff = TrayIcons.Create(false);
        readonly NotifyIcon tray;
        readonly PanelForm panel;
        readonly Timer timer;
        readonly ToolStripMenuItem miToggle, miFolder, miStartup;

        DateTime lastRestart = DateTime.MinValue;
        bool restarting;

        public TrayApp(EventWaitHandle showSignal)
        {
            panel = new PanelForm(this);
            var _ = panel.Handle; // create the window handle so other threads can BeginInvoke

            var menu = new ContextMenuStrip();
            var miOpen = new ToolStripMenuItem("Open Claude Switch", null, (s, e) => ShowPanel());
            miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
            miToggle = new ToolStripMenuItem("Use Kiro API", null, async (s, e) => await SetEnabledAsync(!Enabled));
            miFolder = new ToolStripMenuItem("Open Claude in a Folder...", null, (s, e) => OpenClaudeInFolder());
            var miKey = new ToolStripMenuItem("Change API Key...", null, (s, e) => { StartEditKey(); ShowPanel(); });
            miStartup = new ToolStripMenuItem("Start with Windows", null, (s, e) => SetStartup(!Autostart.IsEnabled));
            var miLogs = new ToolStripMenuItem("Logs", null, (s, e) => OpenLogs());
            var miQuit = new ToolStripMenuItem("Quit", null, (s, e) => Quit());
            menu.Items.AddRange(new ToolStripItem[] {
                miOpen, new ToolStripSeparator(), miToggle, miFolder, miKey, miStartup, miLogs, new ToolStripSeparator(), miQuit });

            tray = new NotifyIcon { Icon = iconOff, Text = AppPaths.AppName, ContextMenuStrip = menu, Visible = true };
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) TogglePanel(); };

            timer = new Timer { Interval = 3000 };
            timer.Tick += (s, e) => Tick();

            SystemEvents.SessionEnding += OnSessionEnding;

            // A second launch (Start Menu, Desktop) signals us to show the window.
            new Thread(() =>
            {
                while (showSignal.WaitOne())
                {
                    if (Quitting) return;
                    try { panel.BeginInvoke((Action)ShowPanel); } catch { return; }
                }
            }) { IsBackground = true }.Start();

            AppPaths.Log("Claude Switch started");
            ClaudeSettings.ExtraFiles = ClaudeSwitch.Profiles.SettingsCopies;
            RefreshProfiles();
            RefreshChecks();
            RefreshUI();

            // Restore the last state (e.g. after a reboot).
            if (ReadSavedState() || ClaudeSettings.IsOn())
            {
                if (Ready) { var __ = SetEnabledAsync(true); }
                else TryApplySettings(false);
            }

            if (Ready) tray.ShowBalloonTip(4000, AppPaths.AppName, "Running in the tray. Click the icon to switch Claude Code to Kiro.", ToolTipIcon.Info);
            else ShowPanel(); // first run: show the setup checklist

            timer.Start();
        }

        // ------------------------------------------------------------------ actions
        public async Task SetEnabledAsync(bool on)
        {
            if (Busy) return;
            Busy = true; LastError = null; Info = null;
            RefreshUI();

            string error = await Task.Run(() =>
            {
                try
                {
                    if (on)
                    {
                        var key = KeyStore.Get();
                        if (key == null) return "Add your Kiro API key first.";
                        Kirocc.Start(key);
                        ClaudeSettings.Apply(true);
                    }
                    else
                    {
                        try { ClaudeSettings.Apply(false); }
                        finally { Kirocc.Stop(); }
                    }
                    return null;
                }
                catch (Exception e) { return e.Message; }
            });

            if (error != null)
            {
                LastError = error;
                AppPaths.Log("ERROR: " + error);
                if (on) TryApplySettings(false);
                Enabled = false;
            }
            else Enabled = on;

            SaveState();
            ServerUp = Kirocc.IsPortOpen();
            Busy = false;
            RefreshUI();
        }

        public async void SaveKey(string text)
        {
            var key = (text ?? "").Trim();
            if (!KeyStore.LooksValid(key))
            {
                LastError = "That doesn't look like a Kiro key (it starts with ksk_).";
                RefreshUI();
                return;
            }
            try { KeyStore.Set(key); }
            catch (Exception e) { LastError = "Couldn't save the key: " + e.Message; RefreshUI(); return; }

            LastError = null; EditingKey = false; HasKey = true;
            panel.ClearKey();
            RefreshUI();

            if (Enabled)
            {
                // Restart the proxy so it uses the new key.
                Busy = true; RefreshUI();
                await Task.Run(() => Kirocc.Stop());
                Busy = false;
                await SetEnabledAsync(true);
            }
        }

        public void StartEditKey() { EditingKey = true; LastError = null; RefreshUI(); }
        public void CancelEditKey() { EditingKey = false; LastError = null; panel.ClearKey(); RefreshUI(); }

        public void InstallClaude()
        {
            try
            {
                ClaudeCode.Install();
                LastError = null;
                Info = "Installer opened - this window updates by itself when it finishes.";
            }
            catch (Exception e) { LastError = "Couldn't start the installer: " + e.Message; }
            RefreshUI();
        }

        public void OpenClaudeInFolder()
        {
            var claude = ClaudeCode.Find();
            if (claude == null) { LastError = "Claude Code is not installed."; ShowPanel(); return; }
            panel.SuppressAutoHide = true;
            try
            {
                using (var dialog = new FolderBrowserDialog { Description = "Choose a project folder to open Claude Code in" })
                {
                    if (dialog.ShowDialog(panel.Visible ? panel : null) != DialogResult.OK) return;
                    panel.HideFlyout();
                    try { ClaudeCode.OpenInFolder(dialog.SelectedPath, claude); }
                    catch (Exception e) { LastError = "Couldn't open a terminal: " + e.Message; ShowPanel(); }
                }
            }
            finally { panel.SuppressAutoHide = false; }
        }

        public void SetStartup(bool on)
        {
            try { Autostart.Set(on); }
            catch (Exception e) { LastError = "Start with Windows failed: " + e.Message; }
            RefreshUI();
        }

        // ------------------------------------------------------------------ accounts
        public void RefreshProfiles()
        {
            Profiles = ClaudeSwitch.Profiles.Load();
            ActiveProfileId = ClaudeSwitch.Profiles.ActiveId(Profiles);
            var found = new Dictionary<string, string>();
            foreach (var p in Profiles) { var e = ClaudeSwitch.Profiles.Email(p.Id); if (e != null) found[p.Id] = e; }
            bool changed = found.Count != Emails.Count || found.Any(kv => !Emails.TryGetValue(kv.Key, out var v) || v != kv.Value);
            Emails = found;
            if (changed) RefreshUsage(); // e.g. a login just finished
        }

        /// <summary>Refreshes plan usage for signed-in accounts (skips ones checked in the last 2 minutes unless forced).</summary>
        public async void RefreshUsage(bool force = false)
        {
            foreach (var p in Profiles.ToList())
            {
                if (!Emails.ContainsKey(p.Id) || LoadingUsage.Contains(p.Id)) continue;
                if (!force && usageUpdated.TryGetValue(p.Id, out var t) && (DateTime.Now - t).TotalSeconds < 120) continue;
                LoadingUsage.Add(p.Id);
                RefreshUI();
                var id = p.Id;
                var result = await Task.Run(() => Usage.Fetch(id));
                if (result != null) UsageById[id] = result;
                usageUpdated[id] = DateTime.Now;
                LoadingUsage.Remove(id);
                RefreshUI();
            }
        }

        /// <summary>New claude sessions (any terminal) use this account from now on.</summary>
        public void SwitchTo(string id)
        {
            LastError = null;
            try { ClaudeSettings.SetConfigDir(id == ClaudeSwitch.Profiles.DefaultId ? null : ClaudeSwitch.Profiles.Dir(id)); }
            catch (Exception e) { LastError = e.Message; }
            RefreshProfiles();
            RefreshUI();
        }

        public void StartAdding() { AddingProfile = true; RenamingId = null; LastError = null; RefreshUI(); }
        public void StartRename(string id) { RenamingId = id; AddingProfile = false; LastError = null; RefreshUI(); }
        public void CancelEditing() { RenamingId = null; AddingProfile = false; LastError = null; RefreshUI(); }

        public void ConfirmAdd(string name)
        {
            name = CleanName(name);
            if (name.Length == 0) { LastError = "Give the account a name, e.g. Work or Personal."; RefreshUI(); return; }
            try
            {
                var p = ClaudeSwitch.Profiles.Create(name);
                Profiles.Add(p);
                ClaudeSwitch.Profiles.Save(Profiles);
                AddingProfile = false;
                LastError = null;
                Login(p.Id);
            }
            catch (Exception e) { LastError = "Couldn't create the profile: " + e.Message; }
            RefreshProfiles();
            RefreshUI();
        }

        public void ConfirmRename(string name)
        {
            name = CleanName(name);
            if (name.Length == 0) { LastError = "The name can't be empty."; RefreshUI(); return; }
            var p = Profiles.FirstOrDefault(x => x.Id == RenamingId);
            if (p != null) { p.Name = name; ClaudeSwitch.Profiles.Save(Profiles); }
            RenamingId = null;
            LastError = null;
            RefreshUI();
        }

        /// <summary>Opens Claude Code's own sign-in for this profile in a PowerShell window (once per account).</summary>
        public void Login(string id)
        {
            var claude = ClaudeCode.Find();
            if (claude == null) { LastError = "Claude Code is not installed."; RefreshUI(); return; }
            string setDir;
            if (id == ClaudeSwitch.Profiles.DefaultId)
            {
                // The default folder can only be signed into while it is the active one.
                if (ActiveProfileId != ClaudeSwitch.Profiles.DefaultId) SwitchTo(ClaudeSwitch.Profiles.DefaultId);
                setDir = "Remove-Item Env:CLAUDE_CONFIG_DIR -ErrorAction SilentlyContinue";
            }
            else setDir = "$env:CLAUDE_CONFIG_DIR = '" + ClaudeSwitch.Profiles.Dir(id).Replace("'", "''") + "'";
            var command = setDir + "; Write-Host 'Sign in to your Claude account in the browser...' -ForegroundColor Cyan; " +
                          "& '" + claude.Replace("'", "''") + "' auth login; " +
                          "Write-Host ''; Write-Host 'Done. You can close this window.' -ForegroundColor Green";
            try
            {
                Process.Start(new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -NoExit -Command \"" + command + "\"") { UseShellExecute = true });
            }
            catch (Exception e) { LastError = "Couldn't open the sign-in window: " + e.Message; RefreshUI(); }
        }

        public async void DeleteProfile(string id)
        {
            var p = Profiles.FirstOrDefault(x => x.Id == id);
            if (p == null || id == ClaudeSwitch.Profiles.DefaultId) return;
            panel.SuppressAutoHide = true;
            var answer = MessageBox.Show(
                "Claude Code will sign \"" + p.Name + "\" out on this PC. Your shared settings, skills and history are not touched.",
                "Remove " + p.Name + "?", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
            panel.SuppressAutoHide = false;
            if (answer != DialogResult.OK) return;
            if (ActiveProfileId == id) SwitchTo(ClaudeSwitch.Profiles.DefaultId);
            Busy = true; RefreshUI();
            var error = await Task.Run(() => { try { ClaudeSwitch.Profiles.Delete(id); return null; } catch (Exception e) { return e.Message; } });
            Busy = false;
            if (error != null) LastError = "Couldn't remove the profile: " + error;
            Profiles.RemoveAll(x => x.Id == id);
            ClaudeSwitch.Profiles.Save(Profiles);
            UsageById.Remove(id);
            RefreshProfiles();
            RefreshUI();
        }

        static string CleanName(string s)
        {
            s = (s ?? "").Trim();
            return s.Length > 30 ? s.Substring(0, 30) : s;
        }

        public void OpenLogs() => Process.Start("explorer.exe", "\"" + AppPaths.LogDir + "\"");

        public void Quit()
        {
            if (Quitting) return;
            Quitting = true;
            timer.Stop();
            SystemEvents.SessionEnding -= OnSessionEnding;
            // Always leave Claude Code in its normal state. The saved ON/OFF state is kept,
            // so the next launch restores it.
            Cleanup();
            tray.Visible = false;
            tray.Dispose();
            panel.Close();
            panel.Dispose();
            ExitThread();
        }

        /// <summary>Switch OFF and stop kirocc. Also used by "ClaudeSwitch.exe --cleanup" (uninstaller).</summary>
        public static void Cleanup()
        {
            TryApplySettings(false);
            Kirocc.Stop();
        }

        // ------------------------------------------------------------------ window
        public void ShowPanel()
        {
            RefreshChecks();
            RefreshUI();
            panel.ShowNearTray();
        }

        void TogglePanel()
        {
            // Clicking the tray icon while the flyout is open first deactivates (hides) it,
            // so don't immediately reopen it.
            if (panel.Visible) panel.HideFlyout();
            else if (!panel.RecentlyHidden) ShowPanel();
        }

        public void RefreshUI()
        {
            if (Quitting) return;
            var status = StatusText;
            tray.Icon = Enabled ? iconOn : iconOff;
            tray.Text = AppPaths.AppName + " - " + status;
            miToggle.Checked = Enabled;
            miToggle.Enabled = Ready && !Busy;
            miFolder.Enabled = HasClaude;
            miStartup.Checked = Autostart.IsEnabled;
            panel.RefreshUI();
        }

        // ------------------------------------------------------------------ internals
        void RefreshChecks()
        {
            HasKirocc = File.Exists(AppPaths.KiroccExe);
            HasClaude = ClaudeCode.Find() != null;
            HasKey = KeyStore.HasKey;
            RefreshProfiles();
            ServerUp = Kirocc.IsPortOpen();
            if (HasClaude && Info != null && Info.StartsWith("Installer")) Info = null;
        }

        void Tick()
        {
            if (Busy || Quitting) return;
            RefreshChecks();
            // Watchdog: keep the proxy alive while ON.
            if (Enabled && !ServerUp && !restarting && (DateTime.Now - lastRestart).TotalSeconds > 10)
            {
                lastRestart = DateTime.Now;
                RestartServer();
            }
            RefreshUI();
        }

        async void RestartServer()
        {
            restarting = true;
            AppPaths.Log("Watchdog: kirocc not running, restarting");
            string error = await Task.Run(() =>
            {
                try
                {
                    var key = KeyStore.Get();
                    if (key == null) return "No Kiro API key saved.";
                    Kirocc.Start(key);
                    return null;
                }
                catch (Exception e) { return e.Message; }
            });
            if (error != null) LastError = error;
            restarting = false;
            ServerUp = Kirocc.IsPortOpen();
            RefreshUI();
        }

        void OnSessionEnding(object sender, SessionEndingEventArgs e) => Cleanup();

        static void TryApplySettings(bool on)
        {
            try { ClaudeSettings.Apply(on); }
            catch (Exception e) { AppPaths.Log("settings.json: " + e.Message); }
        }

        bool ReadSavedState()
        {
            try { return File.Exists(AppPaths.StateFile) && File.ReadAllText(AppPaths.StateFile).Trim() == "1"; }
            catch { return false; }
        }

        void SaveState()
        {
            try { File.WriteAllText(AppPaths.StateFile, Enabled ? "1" : "0"); } catch { }
        }
    }
}
