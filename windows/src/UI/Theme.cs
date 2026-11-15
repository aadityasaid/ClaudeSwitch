using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using Microsoft.Win32;

namespace ClaudeSwitch.UI
{
    /// <summary>Windows 11-style colours (light + dark, follows the Windows setting), fonts, icons and sizing.</summary>
    static class Theme
    {
        public static bool Dark { get; private set; }

        // Surfaces
        public static Color Bg, Surface, Border, RowHover, RowPressed, Divider, Neutral;
        // Text
        public static Color Text, SubText, DisabledText;
        // Accent (brand purple) and states
        public static Color Accent, AccentHover, AccentPressed, OnAccent, AccentTint, Disabled;
        public static Color Success, SuccessTint, Error, ErrorTint;
        // Inputs / switches
        public static Color InputBg, InputBorder, SwitchOffBorder, SwitchOffKnob;

        public static Font Title, Body, BodyStrong, Small, Caption, Icon, IconSmall, IconLarge, Number;

        /// <summary>DPI scale (1.0 = 100%).</summary>
        public static float Scale { get; private set; } = 1f;
        public static int S(float value) => (int)Math.Round(value * Scale);

        // Segoe Fluent Icons (Windows 11) / Segoe MDL2 Assets (Windows 10) code points.
        public const string GlyphSwitch = "";
        public const string GlyphTerminal = "";
        public const string GlyphPower = "";
        public const string GlyphKey = "";
        public const string GlyphDocument = "";
        public const string GlyphChevron = "";
        public const string GlyphCheck = "";
        public const string GlyphInfo = "";
        public const string GlyphError = "";

        public static void Init(float dpi)
        {
            Scale = dpi / 96f;
            string iconFamily = HasFont("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
            Title = new Font("Segoe UI Semibold", 12f);
            Body = new Font("Segoe UI", 9.5f);
            BodyStrong = new Font("Segoe UI Semibold", 10f);
            Small = new Font("Segoe UI", 8.5f);
            Caption = new Font("Segoe UI", 8f);
            Number = new Font("Segoe UI Semibold", 10.5f);
            Icon = new Font(iconFamily, 12f);
            IconSmall = new Font(iconFamily, 8f);
            IconLarge = new Font(iconFamily, 14f);
            Load();
        }

        /// <summary>Reads the Windows light/dark setting and sets the palette.</summary>
        public static void Load()
        {
            Dark = false;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    Dark = key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
            catch { }

            if (Dark)
            {
                Bg = C(32, 32, 32); Surface = C(43, 43, 43); Border = C(58, 58, 58);
                RowHover = C(45, 45, 45); RowPressed = C(40, 40, 40); Divider = C(56, 56, 56); Neutral = C(55, 55, 55);
                Text = C(255, 255, 255); SubText = C(200, 200, 200); DisabledText = C(120, 120, 120);
                Accent = C(176, 136, 245); AccentHover = C(188, 152, 248); AccentPressed = C(160, 120, 230);
                OnAccent = C(20, 12, 36); AccentTint = C(58, 46, 84); Disabled = C(70, 70, 70);
                Success = C(108, 203, 95); SuccessTint = C(38, 60, 36); Error = C(255, 153, 164); ErrorTint = C(68, 39, 38);
                InputBg = C(36, 36, 36); InputBorder = C(80, 80, 80); SwitchOffBorder = C(205, 205, 205); SwitchOffKnob = C(205, 205, 205);
            }
            else
            {
                Bg = C(243, 243, 243); Surface = C(255, 255, 255); Border = C(229, 229, 229);
                RowHover = C(233, 233, 233); RowPressed = C(226, 226, 226); Divider = C(225, 225, 225); Neutral = C(230, 230, 230);
                Text = C(26, 26, 26); SubText = C(96, 96, 96); DisabledText = C(160, 160, 160);
                Accent = C(115, 56, 191); AccentHover = C(128, 72, 204); AccentPressed = C(100, 46, 170);
                OnAccent = Color.White; AccentTint = C(238, 231, 250); Disabled = C(205, 205, 205);
                Success = C(16, 124, 16); SuccessTint = C(223, 246, 221); Error = C(196, 43, 28); ErrorTint = C(253, 231, 233);
                InputBg = Color.White; InputBorder = C(200, 200, 200); SwitchOffBorder = C(120, 120, 120); SwitchOffKnob = C(95, 95, 95);
            }
        }

        static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

        static bool HasFont(string name)
        {
            try { using (var fonts = new InstalledFontCollection()) return fonts.Families.Any(f => f.Name == name); }
            catch { return false; }
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }
    }
}
