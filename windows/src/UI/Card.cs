using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Rounded container with a subtle fill and border. Children sit on <see cref="Theme.Surface"/>.</summary>
    sealed class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor); // the colour behind the card
            Theme.Smooth(g);
            using (var path = Theme.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(8)))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Round badge with an icon glyph or a step number.</summary>
    sealed class GlyphBadge : SmoothControl
    {
        string glyph = "";
        bool isNumber;
        Color fore, tint;

        public void Set(string glyphOrNumber, bool number, Color foreground, Color background)
        {
            glyph = glyphOrNumber; isNumber = number; fore = foreground; tint = background;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            using (var brush = new SolidBrush(tint)) g.FillEllipse(brush, 0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            DrawGlyph(g, glyph, isNumber ? Theme.Number : Theme.IconLarge, ClientRectangle, fore, tint);
        }
    }
}
