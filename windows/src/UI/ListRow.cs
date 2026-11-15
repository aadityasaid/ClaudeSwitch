using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>A clickable row: icon, title and a chevron or a toggle switch on the right.</summary>
    sealed class ListRow : SmoothControl
    {
        readonly string glyph;
        public ToggleSwitch Switch { get; }

        /// <summary>Raised when a row without a switch is clicked.</summary>
        public event EventHandler Activated;

        public ListRow(string glyph, string title, bool withSwitch = false)
        {
            this.glyph = glyph;
            Text = title;
            Cursor = Cursors.Hand;
            if (withSwitch)
            {
                Switch = new ToggleSwitch();
                Switch.MouseEnter += (s, e) => SetHover(true);
                Switch.MouseLeave += (s, e) => SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
                Controls.Add(Switch);
            }
        }

        void SetHover(bool hover)
        {
            Hover = hover;
            if (Switch != null) Switch.BackColor = CurrentBack;
            Invalidate();
        }

        Color CurrentBack => !Enabled ? BackColor : Pressed ? Theme.RowPressed : Hover ? Theme.RowHover : BackColor;

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); SetHover(true); }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
        }
        protected override void OnBackColorChanged(EventArgs e) { base.OnBackColorChanged(e); if (Switch != null) Switch.BackColor = CurrentBack; }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            if (Switch != null) Switch.PerformToggle();
            else Activated?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Switch == null) return;
            int w = Theme.S(40), h = Theme.S(20);
            Switch.SetBounds(Width - Theme.S(10) - w, (Height - h) / 2, w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            var back = CurrentBack;
            if (back != BackColor)
                using (var path = Theme.RoundedRect(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), Theme.S(6)))
                using (var brush = new SolidBrush(back))
                    g.FillPath(brush, path);

            var fore = Enabled ? Theme.Text : Theme.DisabledText;
            DrawGlyph(g, glyph, Theme.Icon, new Rectangle(Theme.S(8), 0, Theme.S(28), Height), fore, back);
            DrawText(g, Text, Theme.Body, new Rectangle(Theme.S(44), 0, Width - Theme.S(100), Height), fore, back);
            if (Switch == null)
                DrawGlyph(g, Theme.GlyphChevron, Theme.IconSmall,
                    new Rectangle(Width - Theme.S(34), 0, Theme.S(24), Height), Enabled ? Theme.SubText : Theme.DisabledText, back);
        }
    }
}
