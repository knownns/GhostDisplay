using Microsoft.Win32;
using System.Windows.Forms;

namespace GhostDisplay
{
    internal static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "GhostDisplay";

        public static bool IsEnabled()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(Name) != null;
        }

        public static void Set(bool enable)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" --tray");
                else k.DeleteValue(Name, false);
            }
        }
    }
}
