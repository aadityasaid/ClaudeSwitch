using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ClaudeSwitch.UI
{
    /// <summary>Windows 11 window styling via DWM (silently does nothing on Windows 10).</summary>
    static class Native
    {
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWA_BORDER_COLOR = 34;
        const int DWMWCP_ROUND = 2;
        public const int CS_DROPSHADOW = 0x20000;
        const int EM_SETCUEBANNER = 0x1501;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, string lParam);

        /// <summary>Rounded corners (Windows 11). Returns false where unsupported.</summary>
        public static bool RoundCorners(IntPtr hwnd)
        {
            try
            {
                int pref = DWMWCP_ROUND;
                return DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int)) == 0;
            }
            catch { return false; }
        }

        public static void SetBorderColor(IntPtr hwnd, Color color)
        {
            try
            {
                int colorRef = color.R | (color.G << 8) | (color.B << 16);
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref colorRef, sizeof(int));
            }
            catch { }
        }

        /// <summary>Grey placeholder text inside a TextBox.</summary>
        public static void SetPlaceholder(IntPtr textBoxHandle, string text)
        {
            try { SendMessage(textBoxHandle, EM_SETCUEBANNER, (IntPtr)1, text); } catch { }
        }
    }
}
