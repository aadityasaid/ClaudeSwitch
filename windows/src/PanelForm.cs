using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using ClaudeSwitch.UI;
using Microsoft.Win32;

namespace ClaudeSwitch
{
    /// <summary>
    /// The Windows 11-style flyout opened from the tray icon: status, Kiro ON/OFF switch,
    /// quick actions, and the first-run setup / change-key screens.
    /// </summary>
    sealed class PanelForm : Form
    {
        readonly TrayApp app;
        static readonly string Version = FormatVersion(Assembly.GetExecutingAssembly().GetName().Version);

        /// <summary>Set while a dialog (folder picker) is open so the flyout doesn't hide.</summary>
        public bool SuppressAutoHide { get; set; }
        DateTime lastHidden = DateTime.MinValue;
        public bool RecentlyHidden => (DateTime.Now - lastHidden).TotalMilliseconds < 300;

        bool roundedByDwm;
        int dividerY;
        string layoutKey;

        // Header
        readonly PictureBox picIcon;
        readonly Label lblTitle;
        readonly StatusPill pill;
        // Main screen
        readonly Card hero;
        readonly GlyphBadge heroBadge;
        readonly Label heroTitle, heroSub, hint;
        readonly ToggleSwitch heroSwitch;
        readonly ListRow rowFolder, rowStartup, rowKey, rowLogs;
        // Setup / change-key screen
        readonly Label setupTitle, setupSub;
        readonly Card stepClaude, stepKey;
        readonly GlyphBadge claudeBadge, keyBadge;
        readonly Label claudeTitle, claudeSub, keyTitle, keySub, keyNote;
        readonly AccentButton btnInstall, btnSave, btnCancel;
        readonly KeyInput keyInput;
        // Accounts
        readonly Label lblAccounts, kiroNote, accountsHint, addTitle, addHint;
        readonly IconButton btnRefreshUsage, btnAddAccount;
        readonly Dictionary<string, AccountCard> cards = new Dictionary<string, AccountCard>();
        readonly Card addCard;
        readonly KeyInput addInput;
        readonly AccentButton btnAddConfirm, btnAddCancel;
        // Message + footer
        readonly Banner banner;
        readonly Label lblFooter;
        readonly AccentButton btnQuit;

        public PanelForm(TrayApp app)
        {
            this.app = app;
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            Text = AppPaths.AppName;
            Font = Theme.Body;
            LoadIcons(out var windowIcon, out var headerImage);
            Icon = windowIcon;

            // --- Header
            picIcon = Add(this, new PictureBox { Image = headerImage, SizeMode = PictureBoxSizeMode.Zoom });
            lblTitle = Add(this, NewLabel(AppPaths.AppName, Theme.Title));
            pill = Add(this, new StatusPill());

            // --- Main screen
            hero = Add(this, new Card());
            heroBadge = Add(hero, new GlyphBadge());
            heroTitle = Add(hero, NewLabel("Kiro API", Theme.BodyStrong));
            heroSub = Add(hero, NewLabel("", Theme.Small, sub: true));
            heroSwitch = Add(hero, new ToggleSwitch());
            heroSwitch.Toggled += async (s, e) => await app.SetEnabledAsync(heroSwitch.Checked);
            hint = Add(this, NewLabel("Restart any claude sessions that were already open.", Theme.Caption, sub: true));

            rowFolder = Add(this, new ListRow(Theme.GlyphTerminal, "Open Claude in a folder"));
            rowFolder.Activated += (s, e) => app.OpenClaudeInFolder();
            rowStartup = Add(this, new ListRow(Theme.GlyphPower, "Start with Windows", withSwitch: true));
            rowStartup.Switch.Toggled += (s, e) => app.SetStartup(rowStartup.Switch.Checked);
            rowKey = Add(this, new ListRow(Theme.GlyphKey, "Change API key"));
            rowKey.Activated += (s, e) => { app.StartEditKey(); FocusKey(); };
            rowLogs = Add(this, new ListRow(Theme.GlyphDocument, "View logs"));
            rowLogs.Activated += (s, e) => app.OpenLogs();

            // --- Setup / change-key screen
            setupTitle = Add(this, NewLabel("", Theme.BodyStrong));
            setupSub = Add(this, NewLabel("", Theme.Small, sub: true));

            stepClaude = Add(this, new Card());
            claudeBadge = Add(stepClaude, new GlyphBadge());
            claudeTitle = Add(stepClaude, NewLabel("", Theme.BodyStrong));
            claudeSub = Add(stepClaude, NewLabel("", Theme.Small, sub: true));
            btnInstall = Add(stepClaude, new AccentButton("Install"));
            btnInstall.Click += (s, e) => app.InstallClaude();

            stepKey = Add(this, new Card());
            keyBadge = Add(stepKey, new GlyphBadge());
            keyTitle = Add(stepKey, NewLabel("", Theme.BodyStrong));
            keySub = Add(stepKey, NewLabel("Paste the key that starts with ksk_", Theme.Small, sub: true));
            keyInput = Add(stepKey, new KeyInput());
            keyInput.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; app.SaveKey(keyInput.Box.Text); }
            };
            btnSave = Add(stepKey, new AccentButton("Save"));
            btnSave.Click += (s, e) => app.SaveKey(keyInput.Box.Text);
            btnCancel = Add(stepKey, new AccentButton("Cancel", primary: false));
            btnCancel.Click += (s, e) => app.CancelEditKey();
            keyNote = Add(stepKey, NewLabel("Encrypted on this PC - only your Windows user can read it.", Theme.Caption, sub: true));

            // --- Accounts
            lblAccounts = Add(this, NewLabel("Accounts", Theme.BodyStrong));
            btnRefreshUsage = Add(this, new IconButton("\uE72C", "Refresh usage"));
            btnRefreshUsage.Click += (s, e) => app.RefreshUsage(force: true);
            btnAddAccount = Add(this, new IconButton("\uE710", "Add another Claude account"));
            btnAddAccount.Click += (s, e) => app.StartAdding();
            kiroNote = Add(this, NewLabel("Kiro is ON, so new sessions use Kiro. Turn it off to use an account.", Theme.Caption, sub: true));
            kiroNote.TextAlign = ContentAlignment.TopLeft;
            accountsHint = Add(this, NewLabel("New claude sessions use the active account. Restart sessions that are already open.", Theme.Caption, sub: true));
            accountsHint.TextAlign = ContentAlignment.TopLeft;

            addCard = Add(this, new Card());
            addTitle = Add(addCard, NewLabel("New account", Theme.BodyStrong));
            addInput = Add(addCard, new KeyInput(password: false, placeholder: "Name, e.g. Personal"));
            addInput.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ConfirmAdd(); }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; app.CancelEditing(); }
            };
            btnAddConfirm = Add(addCard, new AccentButton("Add & Log in"));
            btnAddConfirm.Click += (s, e) => ConfirmAdd();
            btnAddCancel = Add(addCard, new AccentButton("Cancel", primary: false));
            btnAddCancel.Click += (s, e) => app.CancelEditing();
            addHint = Add(addCard, NewLabel("A PowerShell window opens Claude's own sign-in. Log in with the other account.", Theme.Caption, sub: true));
            addHint.TextAlign = ContentAlignment.TopLeft;

            // --- Message + footer
            banner = Add(this, new Banner());
            lblFooter = Add(this, NewLabel("v" + Version + "  ·  port " + AppPaths.Port, Theme.Caption, sub: true));
            btnQuit = Add(this, new AccentButton("Quit", primary: false));
            btnQuit.Click += (s, e) => app.Quit();

            ApplyTheme();
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            ResumeLayout(false);
        }

        // ================================================================== public API used by TrayApp
        /// <summary>Updates every control from the app state; re-lays out only when the shape changes.</summary>
        public void RefreshUI()
        {
            if (IsDisposed) return;
            bool on = app.Enabled, editing = app.EditingKey;
            bool keyNeeded = !app.HasKey || editing;

            // Header pill
            if (app.Busy) pill.Set("Working...", StatusPill.Kind.Working);
            else if (on && app.ServerUp) pill.Set("Kiro ON", StatusPill.Kind.On);
            else if (on) pill.Set("Starting...", StatusPill.Kind.Working);
            else pill.Set(app.ActiveProfileName, StatusPill.Kind.Neutral);

            // Main screen
            heroBadge.Set(Theme.GlyphSwitch, false, on ? Theme.Success : Theme.Accent, on ? Theme.SuccessTint : Theme.AccentTint);
            heroSub.Text = on ? "New claude sessions use your Kiro key" : "Using your normal Claude account";
            heroSwitch.Checked = on;
            heroSwitch.Enabled = !app.Busy && app.Ready;
            rowStartup.Switch.Checked = Autostart.IsEnabled;
            rowFolder.Enabled = app.HasClaude;

            // Setup screen
            setupTitle.Text = editing ? "Change your Kiro API key" : "Finish setup";
            setupSub.Text = editing ? "If Kiro is ON, it restarts with the new key." : "Two quick steps and you're ready.";
            SetStep(claudeBadge, "1", app.HasClaude);
            claudeTitle.Text = app.HasClaude ? "Claude Code is installed" : "Install Claude Code";
            claudeSub.Text = app.HasClaude ? "Found on this PC" : "Runs the official installer";
            if (editing) keyBadge.Set(Theme.GlyphKey, false, Theme.Accent, Theme.AccentTint);
            else SetStep(keyBadge, "2", !keyNeeded);
            keyTitle.Text = editing ? "New Kiro API key" : keyNeeded ? "Add your Kiro API key" : "Kiro API key saved";
            keySub.Text = keyNeeded ? "Paste the key that starts with ksk_" : "Stored encrypted on this PC";

            // Message
            string message = app.LastError ?? app.Info ?? (!app.HasKirocc ? "kirocc.exe is missing - please reinstall Claude Switch." : null);
            bool isError = app.LastError != null || (app.Info == null && !app.HasKirocc);
            banner.Set(message, isError);

            // Accounts
            SyncCards();
            btnRefreshUsage.Spinning = app.LoadingUsage.Count > 0;
            btnRefreshUsage.Invalidate();
            foreach (var c in cards.Values) c.RefreshState();

            string key = string.Join("|", !app.Ready || editing, editing, app.HasClaude, keyNeeded, on, message, pill.Text,
                app.AddingProfile, app.RenamingId, string.Join(",", app.Profiles.Select(p => p.Id + ":" + cards[p.Id].LayoutKey)));
            if (key != layoutKey)
            {
                layoutKey = key;
                Relayout();
                if (app.AddingProfile && !addInput.Box.Focused) { addInput.Box.Text = ""; addInput.Box.Focus(); }
                if (app.RenamingId != null && cards.TryGetValue(app.RenamingId, out var renaming)) renaming.FocusName();
            }
        }

        public void ClearKey() => keyInput.Box.Text = "";

        public void FocusKey()
        {
            if (keyInput.Visible) keyInput.Box.Focus();
        }

        /// <summary>Shows the flyout just above the tray (bottom-right).</summary>
        public void ShowNearTray()
        {
            layoutKey = null;
            RefreshUI();
            PlaceNearTray();
            Show();
            Activate();
            FocusKey();
        }

        public void HideFlyout()
        {
            if (!Visible) return;
            Hide();
            lastHidden = DateTime.Now;
        }

        // ================================================================== layout
        void Relayout()
        {
            int S(float v) => Theme.S(v);
            int W = S(360), P = S(16), inner = W - 2 * P;
            bool setup = !app.Ready || app.EditingKey;
            bool editing = app.EditingKey;
            bool keyNeeded = !app.HasKey || editing;
            SuspendLayout();
            int y = P;

            // Header
            picIcon.SetBounds(P, y, S(32), S(32));
            int pillW = pill.PreferredWidth;
            pill.SetBounds(W - P - pillW, y + S(5), pillW, S(22));
            lblTitle.SetBounds(P + S(42), y, inner - S(42) - pillW - S(8), S(32));
            y += S(32) + S(16);

            // Main screen
            foreach (Control c in new Control[] { hero, hint, rowFolder, rowStartup, rowKey, rowLogs }) c.Visible = !setup;
            if (!setup)
            {
                int h = S(76);
                hero.SetBounds(P, y, inner, h);
                heroBadge.SetBounds(S(16), (h - S(40)) / 2, S(40), S(40));
                heroTitle.SetBounds(S(68), S(17), inner - S(68) - S(72), S(22));
                heroSub.SetBounds(S(68), S(39), inner - S(68) - S(72), S(20));
                heroSwitch.SetBounds(inner - S(16) - S(44), (h - S(22)) / 2, S(44), S(22));
                y += h + S(8);

                hint.Visible = app.Enabled;
                if (hint.Visible)
                {
                    hint.SetBounds(P + S(4), y, inner - S(8), S(18));
                    y += S(18) + S(6);
                }
                y += S(6);
                foreach (var row in new[] { rowFolder, rowStartup, rowKey, rowLogs })
                {
                    row.SetBounds(P - S(4), y, inner + S(8), S(40));
                    y += S(40) + S(2);
                }
            }

            // Setup / change-key screen
            foreach (Control c in new Control[] { setupTitle, setupSub, stepClaude, stepKey }) c.Visible = setup;
            if (setup)
            {
                setupTitle.SetBounds(P, y, inner, S(24));
                setupSub.SetBounds(P, y + S(24), inner, S(20));
                y += S(44) + S(12);

                stepClaude.Visible = !editing;
                if (!editing)
                {
                    int h = S(66);
                    stepClaude.SetBounds(P, y, inner, h);
                    claudeBadge.SetBounds(S(14), (h - S(36)) / 2, S(36), S(36));
                    int textW = inner - S(62) - S(14) - (app.HasClaude ? 0 : S(92));
                    claudeTitle.SetBounds(S(62), S(13), textW, S(22));
                    claudeSub.SetBounds(S(62), S(35), textW, S(18));
                    btnInstall.Visible = !app.HasClaude;
                    btnInstall.SetBounds(inner - S(14) - S(84), (h - S(32)) / 2, S(84), S(32));
                    y += h + S(8);
                }

                int keyH = keyNeeded ? S(146) : S(66);
                stepKey.SetBounds(P, y, inner, keyH);
                keyBadge.SetBounds(S(14), keyNeeded ? S(14) : (keyH - S(36)) / 2, S(36), S(36));
                keyTitle.SetBounds(S(62), S(13), inner - S(76), S(22));
                keySub.SetBounds(S(62), S(35), inner - S(76), S(18));
                keyInput.Visible = btnSave.Visible = keyNote.Visible = keyNeeded;
                btnCancel.Visible = editing;
                if (keyNeeded)
                {
                    int saveW = S(72), cancelW = editing ? S(80) : 0, gap = S(8);
                    int inputW = inner - S(28) - saveW - gap - (editing ? cancelW + gap : 0);
                    keyInput.SetBounds(S(14), S(66), inputW, S(34));
                    int bx = S(14) + inputW + gap;
                    if (editing) { btnCancel.SetBounds(bx, S(66), cancelW, S(34)); bx += cancelW + gap; }
                    btnSave.SetBounds(bx, S(66), saveW, S(34));
                    keyNote.SetBounds(S(14), S(110), inner - S(28), S(20));
                }
                y += keyH + S(8);
            }

            // Accounts
            bool showAccounts = app.HasClaude && !app.EditingKey;
            foreach (Control c in new Control[] { lblAccounts, btnRefreshUsage, btnAddAccount }) c.Visible = showAccounts;
            kiroNote.Visible = showAccounts && app.Enabled;
            accountsHint.Visible = showAccounts && !app.Enabled;
            addCard.Visible = showAccounts && app.AddingProfile;
            foreach (var c in cards.Values) c.Visible = showAccounts;
            if (showAccounts)
            {
                y += S(10);
                btnAddAccount.SetBounds(W - P - S(30), y, S(30), S(30));
                btnRefreshUsage.SetBounds(btnAddAccount.Left - S(4) - S(30), y, S(30), S(30));
                btnAddAccount.Enabled = !app.AddingProfile;
                lblAccounts.SetBounds(P, y, inner - S(70), S(30));
                y += S(34);
                if (kiroNote.Visible) { kiroNote.SetBounds(P, y, inner, S(32)); y += S(34); }
                foreach (var p in app.Profiles)
                {
                    var card = cards[p.Id];
                    int h = card.PreferredHeight;
                    card.SetBounds(P, y, inner, h);
                    y += h + S(8);
                }
                if (addCard.Visible)
                {
                    int h = S(104);
                    addCard.SetBounds(P, y, inner, h);
                    addTitle.SetBounds(S(14), S(10), inner - S(28), S(20));
                    int cancelW = S(68), confirmW = S(104), gap = S(6);
                    btnAddCancel.SetBounds(inner - S(14) - cancelW, S(36), cancelW, S(32));
                    btnAddConfirm.SetBounds(btnAddCancel.Left - gap - confirmW, S(36), confirmW, S(32));
                    addInput.SetBounds(S(14), S(36), btnAddConfirm.Left - gap - S(14), S(32));
                    addHint.SetBounds(S(14), S(74), inner - S(28), S(26));
                    y += h + S(8);
                }
                if (accountsHint.Visible) { accountsHint.SetBounds(P, y, inner, S(32)); y += S(32); }
            }

            // Banner
            banner.Visible = !string.IsNullOrEmpty(banner.Text);
            if (banner.Visible)
            {
                y += S(4);
                int h = banner.HeightFor(inner);
                banner.SetBounds(P, y, inner, h);
                y += h + S(4);
            }

            // Footer
            y += S(10);
            dividerY = y;
            y += S(10);
            lblFooter.SetBounds(P, y, inner - S(80), S(30));
            btnQuit.SetBounds(W - P - S(68), y, S(68), S(30));
            y += S(30) + S(14);

            ClientSize = new Size(W, y);
            ResumeLayout(false);
            if (Visible) PlaceNearTray();
            Invalidate();
        }

        void PlaceNearTray()
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - Theme.S(12), area.Bottom - Height - Theme.S(12));
        }

        // ================================================================== theme + window chrome
        void ApplyTheme()
        {
            BackColor = Theme.Bg;
            ApplyTheme(this);
            keyInput.ApplyTheme();
            if (IsHandleCreated) Native.SetBorderColor(Handle, Theme.Border);
            Invalidate(true);
        }

        static void ApplyTheme(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TextBox) continue;
                if (c is AccountCard card) { card.BackColor = Theme.Bg; card.RefreshState(); continue; }
                c.BackColor = parent is Card || parent is KeyInput ? Theme.Surface : Theme.Bg;
                if (c is Label label) label.ForeColor = Equals(label.Tag, "sub") ? Theme.SubText : Theme.Text;
                if (c is ListRow) { c.BackColor = Theme.Bg; }
                ApplyTheme(c);
            }
        }

        void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color) return;
            if (IsDisposed) return;
            BeginInvoke((Action)(() => { Theme.Load(); ApplyTheme(); }));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= Native.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            roundedByDwm = Native.RoundCorners(Handle);
            Native.SetBorderColor(Handle, Theme.Border);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            using (var pen = new Pen(Theme.Divider))
                g.DrawLine(pen, Theme.S(16), dividerY, Width - Theme.S(16), dividerY);
            if (!roundedByDwm) // Windows 10: thin border instead of DWM's rounded frame
                using (var pen = new Pen(Theme.Border))
                    g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!SuppressAutoHide) HideFlyout();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) HideFlyout();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 only hides the flyout; the app keeps running in the tray.
            if (e.CloseReason == CloseReason.UserClosing && !app.Quitting)
            {
                e.Cancel = true;
                HideFlyout();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            base.Dispose(disposing);
        }

        // ================================================================== accounts
        void ConfirmAdd() => app.ConfirmAdd(addInput.Box.Text);

        /// <summary>Creates / removes account cards to match the profile list.</summary>
        void SyncCards()
        {
            var ids = new HashSet<string>(app.Profiles.Select(p => p.Id));
            foreach (var gone in cards.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                Controls.Remove(cards[gone]);
                cards[gone].Dispose();
                cards.Remove(gone);
            }
            foreach (var p in app.Profiles)
            {
                if (cards.ContainsKey(p.Id)) continue;
                var card = new AccountCard(app, p.Id) { BackColor = Theme.Bg };
                cards[p.Id] = card;
                Controls.Add(card);
            }
        }

        // ================================================================== helpers
        static T Add<T>(Control parent, T control) where T : Control
        {
            parent.Controls.Add(control);
            return control;
        }

        static Label NewLabel(string text, Font font, bool sub = false) => new Label
        {
            Text = text,
            Font = font,
            AutoSize = false,
            UseMnemonic = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Tag = sub ? "sub" : null,
        };

        static void SetStep(GlyphBadge badge, string number, bool done)
        {
            if (done) badge.Set(Theme.GlyphCheck, false, Theme.Success, Theme.SuccessTint);
            else badge.Set(number, true, Theme.Accent, Theme.AccentTint);
        }

        static string FormatVersion(Version v) => v == null ? "" : v.Major + "." + v.Minor + "." + v.Build;

        /// <summary>Window icon + header image from ClaudeSwitch.ico (falls back to the exe icon / tray icon).</summary>
        static void LoadIcons(out Icon windowIcon, out Image headerImage)
        {
            var icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ClaudeSwitch.ico");
            try
            {
                windowIcon = new Icon(icoPath);
                headerImage = new Icon(icoPath, 64, 64).ToBitmap();
                return;
            }
            catch { /* fall through */ }
            try { windowIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { windowIcon = TrayIcons.Create(true); }
            headerImage = windowIcon.ToBitmap();
        }
    }
}
