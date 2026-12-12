using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;

namespace GhostDisplay
{
    /// <summary>One diagnosable condition with an optional one-click fix.</summary>
    internal class HealthItem
    {
        public string Title, Detail;
        public bool Ok;
        public bool NeedsAdmin;
        public string FixLabel;
        public Func<bool> Fix;   // returns true if the fix was started/applied
    }

    internal static class Health
    {
        private const string IcmKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM";
        private const string OldTask = "GhostTweaks NVIDIA Vibrance";
        private const string NightKey = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
        private const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        public static List<HealthItem> Check()
        {
            var list = new List<HealthItem>();

            // 1. NVIDIA vibrance
            bool nv = Native.SetVibrance(Native.LastVibrance > 0 ? Native.LastVibrance : 50);
            list.Add(new HealthItem
            {
                Title = "NVIDIA rəng canlılığı",
                Ok = nv,
                Detail = nv ? "Ekran RTX 5060-a qoşuludur." : Native.NvStatus + ". Armoury Crate → GPU Mode → Ultimate seçin.",
                FixLabel = "Armoury Crate",
                Fix = () => Shell("armourycrate:") || Shell("shell:AppsFolder\\B9ECED6F.ArmouryCrate_qmba6cd70vzyy!App")
            });

            // 2. Gamma range
            int range = 0;
            try { using (var k = Registry.LocalMachine.OpenSubKey(IcmKey)) if (k != null) range = Convert.ToInt32(k.GetValue("GdiIcmGammaRange", 0)); } catch { }
            list.Add(new HealthItem
            {
                Title = "Gamma diapazonu (dərin qara üçün)",
                Ok = range >= 256,
                Detail = range >= 256 ? "Tam diapazon açıqdır." : "Windows böyük gamma dəyişikliyini bloklayır. Düzəldin və kompu yenidən başladın.",
                NeedsAdmin = true,
                FixLabel = "Düzəlt (admin)",
                Fix = () => Elevated("reg.exe", "add \"HKLM\\" + IcmKey + "\" /v GdiIcmGammaRange /t REG_DWORD /d 256 /f")
            });

            // 3. Old script task
            bool oldTask = TaskExists(OldTask);
            list.Add(new HealthItem
            {
                Title = "Köhnə skript tapşırığı",
                Ok = !oldTask,
                Detail = oldTask ? "Ekran-OLED.ps1-in tapşırığı proqramla toqquşur." : "Toqquşma yoxdur.",
                NeedsAdmin = true,
                FixLabel = "Sil",
                Fix = () => RunHidden("schtasks.exe", "/Delete /TN \"" + OldTask + "\" /F") || Elevated("schtasks.exe", "/Delete /TN \"" + OldTask + "\" /F")
            });

            // 4. Night light
            bool? night = NightLightOn();
            list.Add(new HealthItem
            {
                Title = "Windows Gecə işığı",
                Ok = night != true,
                Detail = night == true ? "Açıqdır — ekranı sarı/qəhvəyi edir. Söndürün (Gecə presetini proqram özü verir)."
                       : night == false ? "Sönülüdür." : "Vəziyyəti oxunmadı.",
                FixLabel = "Ayarları aç",
                Fix = () => Shell("ms-settings:nightlight")
            });

            // 5. Dark mode
            bool dark = false;
            try { using (var k = Registry.CurrentUser.OpenSubKey(ThemeKey)) dark = k != null && Convert.ToInt32(k.GetValue("AppsUseLightTheme", 1)) == 0 && Convert.ToInt32(k.GetValue("SystemUsesLightTheme", 1)) == 0; } catch { }
            list.Add(new HealthItem
            {
                Title = "Windows qaranlıq rejim",
                Ok = dark,
                Detail = dark ? "Aktivdir." : "Açıq tema OLED görünüşünü zəiflədir.",
                FixLabel = "Qaranlıq et",
                Fix = () =>
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(ThemeKey))
                    { k.SetValue("AppsUseLightTheme", 0, RegistryValueKind.DWord); k.SetValue("SystemUsesLightTheme", 0, RegistryValueKind.DWord); }
                    return true;
                }
            });

            // 6. Autostart
            bool auto = Autostart.IsEnabled();
            list.Add(new HealthItem
            {
                Title = "Windows ilə avtomatik başlama",
                Ok = auto,
                Detail = auto ? "Aktivdir." : "Söndürülüb — kompu açılanda ayarlar tətbiq olunmayacaq.",
                FixLabel = "Aktiv et",
                Fix = () => { Autostart.Set(true); return true; }
            });

            return list;
        }

        /// <summary>Fixes that are safe to run silently on startup (no UAC, no UI).</summary>
        public static void AutoFixQuiet()
        {
            if (TaskExists(OldTask) && RunHidden("schtasks.exe", "/Delete /TN \"" + OldTask + "\" /F"))
                Log.Write("Old script task removed.");
        }

        private static bool? NightLightOn()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(NightKey))
                {
                    var data = k == null ? null : k.GetValue("Data") as byte[];
                    if (data == null || data.Length < 19) return null;
                    return data[18] == 0x15;
                }
            }
            catch { return null; }
        }

        private static bool TaskExists(string name) { return RunHidden("schtasks.exe", "/Query /TN \"" + name + "\""); }

        internal static bool RunHidden(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi)) { p.StandardOutput.ReadToEnd(); p.WaitForExit(8000); return p.ExitCode == 0; }
            }
            catch { return false; }
        }

        internal static bool Elevated(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
                using (var p = Process.Start(psi)) { p.WaitForExit(15000); return p.ExitCode == 0; }
            }
            catch (Exception ex) { Log.Write("Elevation cancelled/failed: " + ex.Message); return false; }
        }

        internal static bool Shell(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); return true; }
            catch { return false; }
        }
    }
}
