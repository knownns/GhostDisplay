using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace GhostDisplay
{
    internal static class AppIcon
    {
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);

        public static Icon Create()
        {
            using (var bmp = new Bitmap(64, 64))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var b = new SolidBrush(Color.Black)) g.FillEllipse(b, 2, 2, 60, 60);
                    using (var p = new Pen(MainForm.Accent, 6)) g.DrawEllipse(p, 6, 6, 52, 52);
                    using (var b = new SolidBrush(MainForm.Accent)) g.FillPie(b, 18, 18, 28, 28, 90, 180);
                }
                IntPtr h = bmp.GetHicon();
                var icon = (Icon)Icon.FromHandle(h).Clone();
                try { DestroyIcon(h); } catch { }
                return icon;
            }
        }
    }
}
