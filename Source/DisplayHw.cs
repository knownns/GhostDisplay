using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GhostDisplay
{
    /// <summary>Real panel brightness (WMI), refresh-rate switching and system info.</summary>
    internal static class DisplayHw
    {
        // ---------- Backlight brightness (laptop panels) ----------
        public static int GetBrightness()
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) using (o) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch (Exception ex) { Log.Write("GetBrightness: " + ex.Message); }
            return -1;
        }

        public static bool SetBrightness(int percent)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(@"root\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get())
                        using (o) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, percent)) }); return true; }
            }
            catch (Exception ex) { Log.Write("SetBrightness: " + ex.Message); }
            return false;
        }

        // ---------- Refresh rate ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr hwnd, int flags, IntPtr param);
        private const int ENUM_CURRENT = -1, DM_DISPLAYFREQUENCY = 0x400000, CDS_UPDATEREGISTRY = 1;

        private static string PrimaryDevice { get { return Screen.PrimaryScreen.DeviceName; } }

        private static DEVMODE NewMode() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); return d; }

        public static int CurrentHz()
        {
            try { var d = NewMode(); return EnumDisplaySettings(PrimaryDevice, ENUM_CURRENT, ref d) ? d.dmDisplayFrequency : 0; }
            catch { return 0; }
        }

        public static string CurrentMode()
        {
            try { var d = NewMode(); return EnumDisplaySettings(PrimaryDevice, ENUM_CURRENT, ref d) ? d.dmPelsWidth + "×" + d.dmPelsHeight + " · " + d.dmDisplayFrequency + " Hz" : "?"; }
            catch { return "?"; }
        }

        /// <summary>Refresh rates available at the current resolution and colour depth.</summary>
        public static List<int> SupportedHz()
        {
            var set = new SortedSet<int>();
            try
            {
                var cur = NewMode();
                if (!EnumDisplaySettings(PrimaryDevice, ENUM_CURRENT, ref cur)) return set.ToList();
                for (int i = 0; ; i++)
                {
                    var d = NewMode();
                    if (!EnumDisplaySettings(PrimaryDevice, i, ref d)) break;
                    if (d.dmPelsWidth == cur.dmPelsWidth && d.dmPelsHeight == cur.dmPelsHeight && d.dmBitsPerPel == cur.dmBitsPerPel && d.dmDisplayFrequency > 1)
                        set.Add(d.dmDisplayFrequency);
                }
            }
            catch (Exception ex) { Log.Write("SupportedHz: " + ex.Message); }
            return set.ToList();
        }

        public static bool SetHz(int hz)
        {
            try
            {
                var d = NewMode();
                if (!EnumDisplaySettings(PrimaryDevice, ENUM_CURRENT, ref d)) return false;
                if (d.dmDisplayFrequency == hz) return true;
                d.dmDisplayFrequency = hz;
                d.dmFields = DM_DISPLAYFREQUENCY;
                int r = ChangeDisplaySettingsEx(PrimaryDevice, ref d, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
                Log.Write("SetHz " + hz + " -> " + r);
                return r == 0;
            }
            catch (Exception ex) { Log.Write("SetHz: " + ex.Message); return false; }
        }

        // ---------- Power / info ----------
        public static bool OnBattery
        {
            get { try { return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; } catch { return false; } }
        }

        public static string BatteryText()
        {
            try
            {
                var p = SystemInformation.PowerStatus;
                string src = p.PowerLineStatus == PowerLineStatus.Online ? "Şarjda" : p.PowerLineStatus == PowerLineStatus.Offline ? "Batareyada" : "Naməlum";
                return p.BatteryLifePercent <= 1 ? src + " · " + (int)Math.Round(p.BatteryLifePercent * 100) + " %" : src;
            }
            catch { return "?"; }
        }

        private static string _gpus;
        public static string Gpus()
        {
            if (_gpus != null) return _gpus;
            try
            {
                var names = new List<string>();
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    foreach (ManagementObject o in s.Get()) using (o) names.Add(Convert.ToString(o["Name"]));
                _gpus = names.Count == 0 ? "?" : string.Join(" + ", names);
            }
            catch { _gpus = "?"; }
            return _gpus;
        }
    }
}
