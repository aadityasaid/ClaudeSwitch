using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClaudeSwitch.UI
{
    /// <summary>Windows 11-style animated on/off switch.</summary>
    sealed class ToggleSwitch : SmoothControl
    {
        bool on;
        float position; // 0 = off, 1 = on (animated)
        readonly Timer animation = new Timer { Interval = 15 };

        /// <summary>Raised only when the user flips the switch (not when <see cref="Checked"/> is set in code).</summary>
        public event EventHandler Toggled;

        public ToggleSwitch()
        {
            Cursor = Cursors.Hand;
            animation.Tick += (s, e) =>
            {
                float target = on ? 1f : 0f;
                position += (target - position) * 0.35f;
                if (Math.Abs(target - position) < 0.02f) { position = target; animation.Stop(); }
                Invalidate();
            };
        }

        public bool Checked
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                if (IsHandleCreated && Visible) animation.Start();
                else { position = on ? 1f : 0f; Invalidate(); }
            }
        }

        public void PerformToggle()
        {
            if (!Enabled) return;
            Checked = !Checked;
            Toggled?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnClick(EventArgs e) { PerformToggle(); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Theme.Smooth(g);

            var track = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);
            float r = track.Height / 2;
            bool filled = position >= 0.5f;
            int alpha = Enabled ? 255 : 110;

            using (var path = Theme.RoundedRect(track, r))
            {
                if (filled)
                {
                    var fill = Hover && Enabled ? Theme.AccentHover : Theme.Accent;
                    using (var brush = new SolidBrush(Color.FromArgb(alpha, fill))) g.FillPath(brush, path);
                }
                else
                {
                    if (Hover && Enabled) using (var brush = new SolidBrush(Theme.RowHover)) g.FillPath(brush, path);
                    using (var pen = new Pen(Color.FromArgb(alpha, Theme.SwitchOffBorder), Math.Max(1f, Theme.Scale))) g.DrawPath(pen, path);
                }
            }

            float knob = track.Height * (filled ? 0.62f : 0.5f) + (Hover && Enabled ? Theme.Scale : 0);
            float left = track.Left + r, right = track.Right - r;
            float cx = left + (right - left) * position, cy = track.Top + track.Height / 2;
            var knobColor = filled ? Theme.OnAccent : Theme.SwitchOffKnob;
            using (var brush = new SolidBrush(Color.FromArgb(alpha, knobColor)))
                g.FillEllipse(brush, cx - knob / 2, cy - knob / 2, knob, knob);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) animation.Dispose();
            base.Dispose(disposing);
        }
    }
}
