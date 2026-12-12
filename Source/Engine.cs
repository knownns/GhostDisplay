using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace GhostDisplay
{
    /// <summary>Decides which look should be on screen right now and applies it.</summary>
    internal class Engine
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        private readonly DisplaySettings _s;
        private DisplaySettings _applied;
        private readonly int _ownPid = Process.GetCurrentProcess().Id;

        public bool Paused;
        public bool Compare;   // before/after: show Windows default while held
        public string ActiveReason { get; private set; }
        public string ActiveName { get; private set; }
        public string LastForegroundExe { get; private set; }
        public event Action StateChanged;

        public Engine(DisplaySettings s) { _s = s; ActiveReason = ""; ActiveName = ""; }

        /// <summary>Called by timers. force = re-apply even if unchanged (driver/game reset).</summary>
        public void Tick(bool force)
        {
            string reason, name;
            var target = Target(out name, out reason);
            if (force || !target.SamePicture(_applied))
            {
                Apply(target);
                if (ActiveName != name || ActiveReason != reason)
                {
                    ActiveName = name; ActiveReason = reason;
                    Log.Write("Active: " + name + " (" + reason + ")");
                }
                var h = StateChanged; if (h != null) h();
            }
        }

        public void Apply(DisplaySettings pic)
        {
            Native.SetVibrance(pic.Vibrance);
            Native.ApplyRamp(pic);
            _applied = pic.Clone();
        }

        public void RestoreWindowsDefault()
        {
            Apply(Preset.Identity.ToSettings());
        }

        private DisplaySettings Target(out string name, out string reason)
        {
            if (Compare) { name = "Standart"; reason = "müqayisə (əvvəl)"; return Preset.Identity.ToSettings(); }
            if (Paused) { name = "Standart"; reason = "fasilə (Ctrl+Alt+0)"; return Preset.Identity.ToSettings(); }

            if (_s.AutoSwitch)
            {
                string exe = ForegroundExe();
                if (exe != null)
                {
                    LastForegroundExe = exe;
                    var rule = _s.Rules.FirstOrDefault(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
                    var p = rule == null ? null : Preset.Find(rule.Preset);
                    if (p != null) { name = p.Name; reason = "avtomatik: " + exe; return p.ToSettings(); }
                }
            }
            if (_s.BatteryAuto && _s.BatteryPreset.Length > 0 && DisplayHw.OnBattery)
            {
                var bp = Preset.Find(_s.BatteryPreset);
                if (bp != null) { name = bp.Name; reason = "batareya rejimi"; return bp.ToSettings(); }
            }
            if (_s.NightSchedule && _s.IsNightNow(DateTime.Now))
            {
                name = "Gecə"; reason = "gecə saatı " + _s.NightFrom + "–" + _s.NightTo;
                return Preset.Find("Gecə").ToSettings();
            }
            name = _s.Preset; reason = "əsas görünüş";
            return _s;
        }

        private string ForegroundExe()
        {
            try
            {
                uint pid;
                GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                if (pid == 0 || pid == _ownPid) return null;
                using (var p = Process.GetProcessById((int)pid)) return p.ProcessName + ".exe";
            }
            catch { return null; }
        }
    }
}
