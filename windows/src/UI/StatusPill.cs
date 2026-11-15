using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Small rounded status label with a coloured dot (e.g. "● Kiro ON").</summary>
    sealed class StatusPill : SmoothControl
    {
        public enum Kind { Neutral, On, Working }
        Kind kind;

        public void Set(string text, Kind state)
        {
            Text = text;
            kind = state;
            Invalidate();
        }

        public int PreferredWidth =>
            TextRenderer.MeasureText(Text, Theme.Caption, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(30);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            Color tint = kind == Kind.On ? Theme.SuccessTint : kind == Kind.Working ? Theme.AccentTint : Theme.Neutral;
            Color dot = kind == Kind.On ? Theme.Success : kind == Kind.Working ? Theme.Accent : Theme.SubText;

            using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f))
            using (var brush = new SolidBrush(tint))
                g.FillPath(brush, path);

            float d = Theme.S(7);
            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, Theme.S(10), (Height - d) / 2f, d, d);
            DrawText(g, Text, Theme.Caption, new Rectangle(Theme.S(21), 0, Width - Theme.S(25), Height),
                kind == Kind.Neutral ? Theme.SubText : Theme.Text, tint);
        }
    }
}
