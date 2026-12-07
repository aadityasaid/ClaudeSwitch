using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>
    /// One Claude account: coloured initial, name, ACTIVE badge, email, Use / Log in button,
    /// a ⋯ menu (Rename, Log in again, Remove) and the plan usage bars (session + week).
    /// </summary>
    sealed class AccountCard : SmoothControl
    {
        readonly TrayApp app;
        public string ProfileId { get; }
        readonly AccentButton btnAction;
        readonly IconButton btnMore;
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        // rename editor
        readonly KeyInput nameInput = new KeyInput(password: false, placeholder: "Name");
        readonly AccentButton btnSave = new AccentButton("Save");
        readonly AccentButton btnCancel = new AccentButton("Cancel", primary: false);

        static Font pillFont, percentFont, resetsFont;
        static Font PillFont => pillFont ?? (pillFont = new Font(Theme.Caption.FontFamily, 6.5f, FontStyle.Bold));
        static Font PercentFont => percentFont ?? (percentFont = new Font(Theme.Caption, FontStyle.Bold));
        static Font ResetsFont => resetsFont ?? (resetsFont = new Font(Theme.Caption.FontFamily, 7f));

        static readonly Color[] Palette =
        {
            Color.FromArgb(115, 56, 191), Color.FromArgb(217, 120, 87), Color.FromArgb(33, 140, 217),
            Color.FromArgb(41, 158, 115), Color.FromArgb(204, 77, 140), Color.FromArgb(230, 158, 38),
        };

        public AccountCard(TrayApp app, string profileId)
        {
            this.app = app;
            ProfileId = profileId;
            Cursor = Cursors.Hand;

            btnAction = new AccentButton("Use");
            btnAction.Click += (s, e) =>
            {
                if (Email == null) app.Login(ProfileId);
                else app.SwitchTo(ProfileId);
            };
            btnMore = new IconButton("", "More");
            btnMore.Click += (s, e) => { BuildMenu(); menu.Show(btnMore, new Point(0, btnMore.Height)); };
            Controls.Add(btnAction);
            Controls.Add(btnMore);

            btnSave.Click += (s, e) => app.ConfirmRename(nameInput.Box.Text);
            btnCancel.Click += (s, e) => app.CancelEditing();
            nameInput.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; app.ConfirmRename(nameInput.Box.Text); }
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; app.CancelEditing(); }
            };
            Controls.Add(nameInput);
            Controls.Add(btnSave);
            Controls.Add(btnCancel);
        }

        Profile Profile => app.Profiles.FirstOrDefault(p => p.Id == ProfileId);
        string AccountName => Profile?.Name ?? "";
        string Email => app.Emails.TryGetValue(ProfileId, out var e) ? e : null;
        bool Active => app.ActiveProfileId == ProfileId;
        bool Renaming => app.RenamingId == ProfileId;
        List<UsageLimit> Limits => app.UsageById.TryGetValue(ProfileId, out var l) ? l : null;
        Color Tint => Palette[ProfileId.Sum(c => c) % Palette.Length];

        /// <summary>Height for the current state (with or without usage bars).</summary>
        public int PreferredHeight => Theme.S(Email != null && !Renaming ? 112 : 60);

        /// <summary>Signature of everything that changes the card's size.</summary>
        public string LayoutKey => string.Join("|", Email != null, Renaming);

        void BuildMenu()
        {
            menu.Items.Clear();
            menu.Items.Add("Rename...", null, (s, e) => app.StartRename(ProfileId));
            menu.Items.Add(Email == null ? "Log in" : "Log in again", null, (s, e) => app.Login(ProfileId));
            if (ProfileId != Profiles.DefaultId)
            {
                menu.Items.Add(new ToolStripSeparator());
                var remove = menu.Items.Add("Remove...", null, (s, e) => app.DeleteProfile(ProfileId));
                remove.ForeColor = Theme.Error;
            }
        }

        /// <summary>Syncs child controls with the app state.</summary>
        public void RefreshState()
        {
            bool renaming = Renaming;
            nameInput.Visible = btnSave.Visible = btnCancel.Visible = renaming;
            btnMore.Visible = !renaming;
            btnAction.Visible = !renaming && (Email == null || !Active);
            btnAction.Text = Email == null ? "Log in" : "Use";
            btnAction.Primary = Email == null;
            if (renaming && !nameInput.Box.Focused)
            {
                nameInput.Box.Text = AccountName;
                nameInput.Box.SelectAll();
            }
            var surface = Active ? Theme.AccentTint : Theme.Surface;
            foreach (Control c in Controls) c.BackColor = surface;
            nameInput.ApplyTheme();
            PerformLayout();
            Invalidate();
            foreach (Control c in Controls) c.Invalidate();
        }

        public void FocusName() { if (Renaming) nameInput.Box.Focus(); }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int S(float v) => Theme.S(v);
            int top = S(14);
            btnMore.SetBounds(Width - S(10) - S(28), top, S(28), S(28));
            int actionW = S(btnAction.Text == "Log in" ? 64 : 52);
            btnAction.SetBounds(btnMore.Left - S(6) - actionW, top, actionW, S(28));
            // rename editor sits where the name/email are
            int x = S(52), saveW = S(56), cancelW = S(64);
            btnCancel.SetBounds(Width - S(10) - cancelW, top - S(1), cancelW, S(30));
            btnSave.SetBounds(btnCancel.Left - S(6) - saveW, top - S(1), saveW, S(30));
            nameInput.SetBounds(x, top - S(1), btnSave.Left - S(8) - x, S(30));
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Active && Email != null && !Renaming) app.SwitchTo(ProfileId);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int S(float v) => Theme.S(v);
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            bool active = Active;
            var surface = active ? Theme.AccentTint : Theme.Surface;

            // card
            using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(8)))
            {
                using (var brush = new SolidBrush(!active && Hover ? Blend(surface, Theme.RowHover) : surface)) g.FillPath(brush, path);
                using (var pen = new Pen(active ? Theme.Accent : Theme.Border, active ? Math.Max(1f, Theme.Scale) : 1f)) g.DrawPath(pen, path);
            }
            if (!active && Hover) surface = Blend(surface, Theme.RowHover);

            // avatar
            var avatar = new Rectangle(S(12), S(14), S(30), S(30));
            using (var brush = new SolidBrush(Tint)) g.FillEllipse(brush, avatar);
            var initial = AccountName.Trim().Length > 0 ? AccountName.Trim().Substring(0, 1).ToUpperInvariant() : "?";
            DrawGlyph(g, initial, Theme.BodyStrong, avatar, Color.White, Tint);

            if (!Renaming)
            {
                int x = S(52);
                int right = (btnAction.Visible ? btnAction.Left : btnMore.Left) - S(6);
                var nameSize = TextRenderer.MeasureText(g, AccountName, Theme.BodyStrong, Size.Empty, TextFormatFlags.NoPadding);
                int nameW = Math.Min(nameSize.Width, right - x - (active ? S(56) : 0));
                DrawText(g, AccountName, Theme.BodyStrong, new Rectangle(x, S(12), nameW, S(18)), Theme.Text, surface,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                if (active)
                {
                    var pill = new Rectangle(x + nameW + S(6), S(14), S(48), S(15));
                    using (var path = Theme.RoundedRect(pill, pill.Height / 2f))
                    using (var brush = new SolidBrush(Theme.Accent))
                        g.FillPath(brush, path);
                    DrawText(g, "ACTIVE", PillFont, pill, Theme.OnAccent, Theme.Accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                DrawText(g, Email ?? "Not signed in", Theme.Small, new Rectangle(x, S(31), right - x, S(16)),
                    Email == null ? Color.FromArgb(214, 120, 0) : Theme.SubText, surface,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            if (Email != null && !Renaming) DrawUsage(g, surface);
        }

        void DrawUsage(Graphics g, Color surface)
        {
            int S(float v) => Theme.S(v);
            var top = S(58);
            var limits = Limits;
            if (limits == null)
            {
                bool loading = app.LoadingUsage.Contains(ProfileId);
                DrawText(g, loading ? "Checking usage..." : "Usage not available yet", Theme.Caption,
                    new Rectangle(S(12), top, Width - S(24), S(18)), Theme.SubText, surface);
                return;
            }
            var shown = limits.Take(2).ToList();
            int gap = S(14), colW = (Width - S(24) - gap * (shown.Count - 1)) / Math.Max(1, shown.Count);
            for (int i = 0; i < shown.Count; i++)
            {
                var l = shown[i];
                int x = S(12) + i * (colW + gap);
                var color = l.Percent >= 85 ? Theme.Error : l.Percent >= 60 ? Color.FromArgb(214, 120, 0) : Theme.Success;
                DrawText(g, l.Label, Theme.Caption, new Rectangle(x, top, colW / 2, S(16)), Theme.Text, surface);
                DrawText(g, l.Percent + "%", PercentFont, new Rectangle(x + colW / 2, top, colW / 2, S(16)),
                    color, surface, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                var track = new RectangleF(x, top + S(19), colW, S(6));
                using (var path = Theme.RoundedRect(track, track.Height / 2))
                using (var brush = new SolidBrush(Blend(surface, Theme.Dark ? Color.White : Color.Black, 0.12f)))
                    g.FillPath(brush, path);
                var fill = new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * l.Percent / 100f), track.Height);
                using (var path = Theme.RoundedRect(fill, track.Height / 2))
                using (var brush = new SolidBrush(color))
                    g.FillPath(brush, path);
                if (l.Resets != null)
                    DrawText(g, "Resets " + l.Resets, ResetsFont, new Rectangle(x, top + S(29), colW, S(14)),
                        Theme.SubText, surface, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        static Color Blend(Color a, Color b, float t = 0.5f) => Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
