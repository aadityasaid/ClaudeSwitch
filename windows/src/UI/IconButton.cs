using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Small round icon button (Fluent glyph) with a hover circle.</summary>
    sealed class IconButton : SmoothControl
    {
        public string Glyph { get; set; }
        public bool Spinning { get; set; }

        public IconButton(string glyph, string tooltip)
        {
            Glyph = glyph;
            Cursor = Cursors.Hand;
            new ToolTip().SetToolTip(this, tooltip);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            var back = BackColor;
            if (Enabled && (Hover || Pressed))
            {
                back = Pressed ? Theme.RowPressed : Theme.RowHover;
                using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(5)))
                using (var brush = new SolidBrush(back))
                    g.FillPath(brush, path);
            }
            DrawGlyph(g, Glyph, Theme.Icon, ClientRectangle,
                !Enabled ? Theme.DisabledText : Spinning ? Theme.Accent : Theme.Text, back);
        }
    }
}
