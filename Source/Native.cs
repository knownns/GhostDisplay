using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GhostDisplay
{
    /// <summary>NVIDIA digital vibrance (NVAPI) and display gamma ramps (GDI).</summary>
    internal static class Native
    {
        // ---------- NVAPI ----------
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NvQueryInterface(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int NvInitDelegate();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int NvEnumDisplayDelegate(int index, ref IntPtr handle);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int NvSetDvcDelegate(IntPtr handle, int outputId, int level);

        private const uint NvInitId = 0x0150E828;
        private const uint NvEnumDisplayId = 0x9ABDD40D;
        private const uint NvSetDvcId = 0x172409B4;

        private static bool _nvReady;
        private static NvEnumDisplayDelegate _nvEnum;
        private static NvSetDvcDelegate _nvSetDvc;

        public static string NvStatus { get; private set; } = "Yoxlanılmayıb";

        private static bool EnsureNv()
        {
            if (_nvReady) return true;
            try
            {
                IntPtr pInit = NvQueryInterface(NvInitId);
                if (pInit == IntPtr.Zero) { NvStatus = "NVAPI tapılmadı"; return false; }
                var init = (NvInitDelegate)Marshal.GetDelegateForFunctionPointer(pInit, typeof(NvInitDelegate));
                int r = init();
                if (r != 0) { NvStatus = "NVAPI başlamadı (" + r + ")"; return false; }
                IntPtr pEnum = NvQueryInterface(NvEnumDisplayId);
                IntPtr pSet = NvQueryInterface(NvSetDvcId);
                if (pEnum == IntPtr.Zero || pSet == IntPtr.Zero) { NvStatus = "NVAPI funksiyası yoxdur"; return false; }
                _nvEnum = (NvEnumDisplayDelegate)Marshal.GetDelegateForFunctionPointer(pEnum, typeof(NvEnumDisplayDelegate));
                _nvSetDvc = (NvSetDvcDelegate)Marshal.GetDelegateForFunctionPointer(pSet, typeof(NvSetDvcDelegate));
                _nvReady = true;
                return true;
            }
            catch (DllNotFoundException) { NvStatus = "NVIDIA drayveri tapılmadı"; return false; }
            catch (Exception ex) { NvStatus = "NVAPI xətası: " + ex.Message; return false; }
        }

        /// <summary>percent: 50 (standart) .. 100</summary>
        public static int LastVibrance { get; private set; }

        public static bool SetVibrance(int percent)
        {
            LastVibrance = percent;
            if (!EnsureNv()) return false;
            int level = (int)Math.Round((Math.Max(50, Math.Min(100, percent)) - 50) / 50.0 * 63);
            int ok = 0, found = 0;
            for (int i = 0; i < 8; i++)
            {
                IntPtr h = IntPtr.Zero;
                if (_nvEnum(i, ref h) != 0) break;
                found++;
                if (_nvSetDvc(h, 0, level) == 0) ok++;
            }
            NvStatus = found == 0 ? "NVIDIA-ya qoşulu ekran yoxdur (Armoury Crate → Ultimate)"
                     : ok > 0 ? "NVIDIA: OK" : "NVIDIA ayarı qəbul etmədi";
            return ok > 0;
        }

        // ---------- Gamma ramp ----------
        [StructLayout(LayoutKind.Sequential)]
        private struct GammaRamp
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Blue;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string driver, string device, string output, IntPtr initData);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr hdc, ref GammaRamp ramp);

        public static string GammaStatus { get; private set; } = "Yoxlanılmayıb";

        public static bool ApplyRamp(DisplaySettings s)
        {
            var ramp = new GammaRamp { Red = new ushort[256], Green = new ushort[256], Blue = new ushort[256] };
            double gamma = s.Gamma / 100.0;
            double contrast = s.Contrast / 100.0;
            double bright = s.Brightness / 100.0;

            // Temperature: negative = cooler (less red), positive = warmer (less blue)
            double rG = 1, gG = 1, bG = 1;
            if (s.Warmth < 0) { rG = 1 + 0.012 * s.Warmth; gG = 1 + 0.004 * s.Warmth; }
            else if (s.Warmth > 0) { gG = 1 - 0.006 * s.Warmth; bG = 1 - 0.015 * s.Warmth; }

            for (int i = 0; i < 256; i++)
            {
                double x = Math.Pow(i / 255.0, gamma);
                x = (x - 0.5) * (1 + contrast) + 0.5;
                x = Math.Max(0, Math.Min(1, x)) * bright;
                ramp.Red[i] = ToWord(x * rG);
                ramp.Green[i] = ToWord(x * gG);
                ramp.Blue[i] = ToWord(x * bG);
            }

            int ok = 0, total = 0;
            try
            {
                foreach (var screen in Screen.AllScreens)
                {
                    total++;
                    IntPtr dc = CreateDC(null, screen.DeviceName, null, IntPtr.Zero);
                    if (dc == IntPtr.Zero) continue;
                    try { if (SetDeviceGammaRamp(dc, ref ramp)) ok++; }
                    finally { DeleteDC(dc); }
                }
            }
            catch (Exception ex) { GammaStatus = "Gamma xətası: " + ex.Message; return false; }
            GammaStatus = ok == total ? "Gamma: OK"
                        : ok > 0 ? "Gamma: " + ok + "/" + total + " ekran"
                        : "Gamma qəbul olunmadı (kompu yenidən başladın)";
            return ok > 0;
        }

        private static ushort ToWord(double v)
        {
            return (ushort)Math.Max(0, Math.Min(65535, Math.Round(v * 65535)));
        }

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    }
}
