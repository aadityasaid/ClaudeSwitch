using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Rounded text box (Windows 11 style: accent underline when focused). Password mode for the API key.</summary>
    sealed class KeyInput : Panel
    {
        public TextBox Box { get; } = new TextBox { BorderStyle = BorderStyle.None };

        public KeyInput(bool password = true, string placeholder = "ksk_...")
        {
            Box.UseSystemPasswordChar = password;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.IBeam;
            Box.Font = Theme.Body;
            Controls.Add(Box);
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => Invalidate();
            Box.HandleCreated += (s, e) => Native.SetPlaceholder(Box.Handle, placeholder);
            Click += (s, e) => Box.Focus();
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            Box.BackColor = Theme.InputBg;
            Box.ForeColor = Theme.Text;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = Theme.S(10);
            Box.SetBounds(pad, (Height - Box.PreferredHeight) / 2 + 1, Width - pad * 2, Box.PreferredHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = Theme.RoundedRect(rect, Theme.S(5)))
            {
                using (var brush = new SolidBrush(Theme.InputBg)) g.FillPath(brush, path);
                using (var pen = new Pen(Theme.InputBorder)) g.DrawPath(pen, path);
                if (Box.Focused)
                {
                    var clip = g.Clip;
                    g.SetClip(path);
                    using (var brush = new SolidBrush(Theme.Accent))
                        g.FillRectangle(brush, 0, Height - Theme.S(2) - 1, Width, Theme.S(2) + 1);
                    g.Clip = clip;
                }
            }
        }
    }
}
