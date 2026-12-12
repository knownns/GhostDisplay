using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GhostDisplay
{
    internal class DisplaySettings
    {
        // ---- Picture (the user's base look) ----
        public int Vibrance = 55;     // 50..100 %
        public int Gamma = 122;       // 80..150  (x/100)
        public int Contrast = 0;      // 0..30 %
        public int Warmth = -5;       // -10..+10
        public int Brightness = 100;  // 50..100 %
        public string Preset = "OLED";

        // ---- Behaviour ----
        public bool KeepApplied = true;
        public bool AutoSwitch = true;
        public bool NightSchedule = false;
        public string NightFrom = "23:00";
        public string NightTo = "07:00";
        public bool Hotkeys = true;
        public bool RestoreOnExit = true;
        public bool AutoFixOnStart = true;
        public bool BatteryAuto = false;      // master switch for power-based behaviour
        public int BatteryHz = 60;            // 0 = do not change on battery
        public string BatteryPreset = "";     // "" = keep current look on battery
        public bool AcMaxHz = true;           // back to the highest Hz when plugged in
        public List<AppRule> Rules = AppRule.Defaults();

        public DisplaySettings Clone()
        {
            var c = (DisplaySettings)MemberwiseClone();
            c.Rules = Rules.Select(r => new AppRule(r.Exe, r.Preset)).ToList();
            return c;
        }

        public void CopyPictureFrom(DisplaySettings o)
        {
            Vibrance = o.Vibrance; Gamma = o.Gamma; Contrast = o.Contrast;
            Warmth = o.Warmth; Brightness = o.Brightness; Preset = o.Preset;
        }

        public bool SamePicture(DisplaySettings o)
        {
            return o != null && Vibrance == o.Vibrance && Gamma == o.Gamma && Contrast == o.Contrast
                && Warmth == o.Warmth && Brightness == o.Brightness;
        }

        internal static string FileOnDisk { get { return FilePath; } }

        internal static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GhostDisplay"); } }
        private static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static DisplaySettings Load()
        {
            var s = new DisplaySettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var rules = new List<AppRule>();
                var userPresets = new List<GhostDisplay.Preset>();
                bool sawRules = false;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim(), v = line.Substring(eq + 1).Trim();
                    if (k.StartsWith("UserPreset.", StringComparison.OrdinalIgnoreCase))
                    {
                        var up = GhostDisplay.Preset.Parse(k.Substring(11), v);
                        if (up != null) userPresets.Add(up);
                    }
                    else if (k.StartsWith("Rule.", StringComparison.OrdinalIgnoreCase))
                    {
                        sawRules = true;
                        string exe = k.Substring(5);
                        if (exe.Length > 0 && v.Length > 0) rules.Add(new AppRule(exe, v));
                    }
                    else d[k] = v;
                }
                s.Vibrance = GetInt(d, "Vibrance", s.Vibrance, 50, 100);
                s.Gamma = GetInt(d, "Gamma", s.Gamma, 80, 150);
                s.Contrast = GetInt(d, "Contrast", s.Contrast, 0, 30);
                s.Warmth = GetInt(d, "Warmth", s.Warmth, -10, 10);
                s.Brightness = GetInt(d, "Brightness", s.Brightness, 50, 100);
                s.Preset = GetStr(d, "Preset", s.Preset);
                s.KeepApplied = GetBool(d, "KeepApplied", s.KeepApplied);
                s.AutoSwitch = GetBool(d, "AutoSwitch", s.AutoSwitch);
                s.NightSchedule = GetBool(d, "NightSchedule", s.NightSchedule);
                s.NightFrom = ValidTime(GetStr(d, "NightFrom", s.NightFrom), s.NightFrom);
                s.NightTo = ValidTime(GetStr(d, "NightTo", s.NightTo), s.NightTo);
                s.Hotkeys = GetBool(d, "Hotkeys", s.Hotkeys);
                s.RestoreOnExit = GetBool(d, "RestoreOnExit", s.RestoreOnExit);
                s.AutoFixOnStart = GetBool(d, "AutoFixOnStart", s.AutoFixOnStart);
                s.BatteryAuto = GetBool(d, "BatteryAuto", s.BatteryAuto);
                s.BatteryHz = GetInt(d, "BatteryHz", s.BatteryHz, 0, 500);
                s.BatteryPreset = d.ContainsKey("BatteryPreset") ? d["BatteryPreset"] : s.BatteryPreset;
                s.AcMaxHz = GetBool(d, "AcMaxHz", s.AcMaxHz);
                GhostDisplay.Preset.User.Clear();
                GhostDisplay.Preset.User.AddRange(userPresets);
                if (sawRules) s.Rules = rules;
            }
            catch (Exception ex) { Log.Write("Settings load failed: " + ex.Message); }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Dir);
            var lines = new List<string>
            {
                "Vibrance=" + Vibrance, "Gamma=" + Gamma, "Contrast=" + Contrast,
                "Warmth=" + Warmth, "Brightness=" + Brightness, "Preset=" + Preset,
                "KeepApplied=" + B(KeepApplied), "AutoSwitch=" + B(AutoSwitch),
                "NightSchedule=" + B(NightSchedule), "NightFrom=" + NightFrom, "NightTo=" + NightTo,
                "Hotkeys=" + B(Hotkeys), "RestoreOnExit=" + B(RestoreOnExit), "AutoFixOnStart=" + B(AutoFixOnStart)
            };
            lines.Add("BatteryAuto=" + B(BatteryAuto));
            lines.Add("BatteryHz=" + BatteryHz);
            lines.Add("BatteryPreset=" + BatteryPreset);
            lines.Add("AcMaxHz=" + B(AcMaxHz));
            lines.AddRange(GhostDisplay.Preset.User.Select(u => "UserPreset." + u.Name + "=" + u.Serialize()));
            lines.AddRange(Rules.Select(r => "Rule." + r.Exe + "=" + r.Preset));
            File.WriteAllLines(FilePath, lines);
        }

        public bool IsNightNow(DateTime now)
        {
            TimeSpan from, to;
            if (!TimeSpan.TryParse(NightFrom, CultureInfo.InvariantCulture, out from)) return false;
            if (!TimeSpan.TryParse(NightTo, CultureInfo.InvariantCulture, out to)) return false;
            var t = now.TimeOfDay;
            return from <= to ? (t >= from && t < to) : (t >= from || t < to);
        }

        internal static string ValidTime(string v, string fallback)
        {
            TimeSpan ts;
            return TimeSpan.TryParse(v, CultureInfo.InvariantCulture, out ts) && ts.TotalHours < 24
                ? ts.ToString(@"hh\:mm") : fallback;
        }

        private static string B(bool b) { return b ? "1" : "0"; }
        private static string GetStr(Dictionary<string, string> d, string k, string def) { string v; return d.TryGetValue(k, out v) && v.Length > 0 ? v : def; }
        private static bool GetBool(Dictionary<string, string> d, string k, bool def) { string v; return d.TryGetValue(k, out v) ? v == "1" : def; }
        private static int GetInt(Dictionary<string, string> d, string key, int def, int min, int max)
        {
            string v; int n;
            if (d.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                return Math.Max(min, Math.Min(max, n));
            return def;
        }
    }

    internal class AppRule
    {
        public string Exe, Preset;
        public AppRule(string exe, string preset) { Exe = exe; Preset = preset; }

        public static List<AppRule> Defaults()
        {
            return new List<AppRule>
            {
                new AppRule("cs2.exe", "Oyun"),
                new AppRule("GTA5_Enhanced.exe", "Oyun"),
                new AppRule("RDR2.exe", "Oyun"),
                new AppRule("acs.exe", "Oyun"),
                new AppRule("Bodycam-Win64-Shipping.exe", "Oyun"),
                new AppRule("vlc.exe", "Kino"),
                new AppRule("PotPlayerMini64.exe", "Kino"),
                new AppRule("Code.exe", "İş / Kod"),
                new AppRule("devenv.exe", "İş / Kod"),
                new AppRule("CapCut.exe", "Foto"),
                new AppRule("obs64.exe", "Foto"),
            };
        }
    }

    internal class Preset
    {
        public string Name, Hint;
        public int Vibrance, Gamma, Contrast, Warmth, Brightness;

        public Preset(string name, string hint, int vib, int gam, int con, int warm, int bri)
        { Name = name; Hint = hint; Vibrance = vib; Gamma = gam; Contrast = con; Warmth = warm; Brightness = bri; }

        public static readonly Preset[] All =
        {
            new Preset("OLED",     "Dərin qara, neytral-soyuq ağ (sizin bəyəndiyiniz)", 55, 122, 0, -5, 100),
            new Preset("OLED Max", "Maksimum qara və kontrast",                        58, 128, 10, -6, 100),
            new Preset("Oyun",     "Qaranlıq yerlərdə düşmən görünsün, canlı rəng",      62, 108, 4, -3, 100),
            new Preset("Kino",     "Film üçün dərin qara, təbii dəri rəngi",           54, 124, 6, -2, 100),
            new Preset("İş / Kod", "Göz yormayan, kəskin mətn",                         52, 108, 0, -2, 100),
            new Preset("Foto",     "Dəqiq rəng (montaj üçün) - heç bir düzəliş yoxdur",  50, 100, 0, 0, 100),
            new Preset("Gecə",     "İsti, az mavi işıq, yatmazdan əvvəl",              50, 112, 0, 6, 78),
        };

        public static readonly List<Preset> User = new List<Preset>();
        public bool IsUser;

        public static IEnumerable<Preset> Everything { get { return All.Concat(User); } }

        public static Preset Find(string name)
        {
            return Everything.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public string Serialize()
        {
            return string.Join(",", new[] { Vibrance, Gamma, Contrast, Warmth, Brightness }.Select(i => i.ToString(CultureInfo.InvariantCulture)));
        }

        public static Preset Parse(string name, string csv)
        {
            var parts = csv.Split(',');
            if (name.Length == 0 || parts.Length != 5) return null;
            var n = new int[5];
            for (int i = 0; i < 5; i++) if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out n[i])) return null;
            return new Preset(name, "Sizin presetiniz",
                Math.Max(50, Math.Min(100, n[0])), Math.Max(80, Math.Min(150, n[1])), Math.Max(0, Math.Min(30, n[2])),
                Math.Max(-10, Math.Min(10, n[3])), Math.Max(50, Math.Min(100, n[4]))) { IsUser = true };
        }

        public static Preset Identity { get { return All[5]; } }

        public void ApplyTo(DisplaySettings s)
        {
            s.Vibrance = Vibrance; s.Gamma = Gamma; s.Contrast = Contrast;
            s.Warmth = Warmth; s.Brightness = Brightness; s.Preset = Name;
        }

        public DisplaySettings ToSettings()
        {
            var s = new DisplaySettings();
            ApplyTo(s);
            return s;
        }
    }

    internal static class Log
    {
        public static void Write(string msg)
        {
            try
            {
                Directory.CreateDirectory(DisplaySettings.Dir);
                string p = Path.Combine(DisplaySettings.Dir, "log.txt");
                if (File.Exists(p) && new FileInfo(p).Length > 256 * 1024) File.Delete(p);
                File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
