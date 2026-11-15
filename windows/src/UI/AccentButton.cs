using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Rounded button: Primary (accent fill) or subtle (outline / hover only).</summary>
    sealed class AccentButton : SmoothControl
    {
        public bool Primary { get; set; } = true;

        public AccentButton(string text, bool primary = true)
        {
            Text = text;
            Primary = primary;
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);

            Color fill, fore;
            if (Primary)
            {
                fill = !Enabled ? Theme.Disabled : Pressed ? Theme.AccentPressed : Hover ? Theme.AccentHover : Theme.Accent;
                fore = Enabled ? Theme.OnAccent : Theme.DisabledText;
            }
            else
            {
                fill = !Enabled ? BackColor : Pressed ? Theme.RowPressed : Hover ? Theme.RowHover : BackColor;
                fore = Enabled ? Theme.Text : Theme.DisabledText;
            }

            using (var path = Theme.RoundedRect(rect, Theme.S(5)))
            {
                using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (!Primary) using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, path);
            }
            DrawText(g, Text, Theme.BodyStrong, ClientRectangle, fore, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
