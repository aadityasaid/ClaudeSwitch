using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Base for owner-drawn controls: double-buffered, tracks hover/press.</summary>
    abstract class SmoothControl : Control
    {
        protected bool Hover, Pressed;

        protected SmoothControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected static void DrawText(Graphics g, string text, Font font, Rectangle bounds, Color fore, Color back,
                                       TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left)
        {
            TextRenderer.DrawText(g, text, font, bounds, fore, back, flags | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        protected static void DrawGlyph(Graphics g, string glyph, Font font, Rectangle bounds, Color fore, Color back)
        {
            TextRenderer.DrawText(g, glyph, font, bounds, fore, back,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
