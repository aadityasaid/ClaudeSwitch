using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ClaudeSwitch
{
    /// <summary>Draws the tray icon: grey circle with ⇄ when OFF, coloured when ON.</summary>
    static class TrayIcons
    {
        public static readonly Color Orange = Color.FromArgb(217, 120, 87);
        public static readonly Color Purple = Color.FromArgb(115, 56, 191);
        public static readonly Color Green = Color.FromArgb(46, 160, 67);
        public static readonly Color Grey = Color.FromArgb(120, 120, 120);

        public static Icon Create(bool on)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    Brush fill = on
                        ? (Brush)new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Orange, Purple, 45f)
                        : new SolidBrush(Grey);
                    using (fill) g.FillEllipse(fill, 1, 1, 30, 30);
                    using (var font = new Font("Segoe UI Symbol", 17, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("⇄", font, Brushes.White, new RectangleF(0, 0, 32, 32), format);
                }
                // Created once per state at startup, so the handle is simply kept for the app's lifetime.
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
