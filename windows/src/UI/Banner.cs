using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Rounded message strip for errors (red) and info (accent).</summary>
    sealed class Banner : SmoothControl
    {
        public bool IsError { get; private set; }

        public void Set(string message, bool isError)
        {
            Text = message ?? "";
            IsError = isError;
            Invalidate();
        }

        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.Left;

        public int HeightFor(int width)
        {
            var size = TextRenderer.MeasureText(Text, Theme.Small, new Size(width - Theme.S(48), int.MaxValue), Wrap);
            return Math.Max(Theme.S(36), size.Height + Theme.S(20));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            var tint = IsError ? Theme.ErrorTint : Theme.AccentTint;
            using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(6)))
            using (var brush = new SolidBrush(tint))
                g.FillPath(brush, path);

            DrawGlyph(g, IsError ? Theme.GlyphError : Theme.GlyphInfo, Theme.Icon,
                new Rectangle(Theme.S(8), Theme.S(9), Theme.S(24), Theme.S(18)), IsError ? Theme.Error : Theme.Accent, tint);
            TextRenderer.DrawText(g, Text, Theme.Small,
                new Rectangle(Theme.S(38), Theme.S(10), Width - Theme.S(48), Height - Theme.S(16)), Theme.Text, tint, Wrap);
        }
    }
}
