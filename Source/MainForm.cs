using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GhostDisplay
{
    internal class MainForm : Form
    {
        public const string Version = "1.2.0";
        internal static Color Accent { get { return Ui.Accent; } }

        private readonly DisplaySettings _s;
        private readonly Engine _engine;
        private readonly bool _startHidden;
        private bool _loading, _exiting;

        private int W, CW, X0;                // window width, content width, left margin
        private readonly List<FlatBtn> _tabs = new List<FlatBtn>();
        private readonly List<Panel> _pages = new List<Panel>();
        private Label _active, _status;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayAuto, _trayPause;

        // Ekran
        private Slider _vib, _gam, _con, _warm, _bri;
        private Label _vibV, _gamV, _conV, _warmV, _briV, _presetHint;
        private FlowLayoutPanel _presetPanel;

        // Monitor
        private Slider _hwBri; private Label _hwBriV, _info;
        private FlowLayoutPanel _hzPanel;
        private Toggle _batAuto, _acMax;
        private ComboBox _batHz, _batPreset;
        private bool _hwBriAvailable;

        // Avtomatik
        private Toggle _autoSwitch, _night;
        private ListView _rules;
        private TextBox _exeBox, _nightFrom, _nightTo;
        private ComboBox _rulePreset;
        private Label _lastApp;

        // Ayarlar
        private Toggle _keep, _autostart, _hotkeys, _restoreExit, _autoFix;
        private ListBox _userPresets;

        // Diaqnostika
        private Panel _healthList;

        private readonly Timer _tick = new Timer { Interval = 1500 };
        private readonly Timer _reapply = new Timer { Interval = 8000 };
        private readonly Timer _debounce = new Timer { Interval = 60 };
        private readonly Timer _hwDebounce = new Timer { Interval = 150 };
        private readonly Timer _startupCheck = new Timer { Interval = 4000 };

        public MainForm(bool startHidden)
        {
            Ui.InitDpi();
            _startHidden = startHidden;
            _s = DisplaySettings.Load();
            _engine = new Engine(_s);
            _engine.StateChanged += OnEngineState;

            Text = "Ghost Display Tuner " + Version;
            Icon = AppIcon.Create();
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Ui.Bg; ForeColor = Ui.Fg;
            Font = Ui.Body.Value;
            DoubleBuffered = true;

            BuildShell();
            BuildTray();

            _debounce.Tick += (o, e) => { _debounce.Stop(); SaveQuiet(); _engine.Tick(true); };
            _hwDebounce.Tick += (o, e) => { _hwDebounce.Stop(); DisplayHw.SetBrightness(_hwBri.Value); };
            _tick.Tick += (o, e) => _engine.Tick(false);
            _reapply.Tick += (o, e) => { if (_s.KeepApplied) _engine.Tick(true); };
            _startupCheck.Tick += (o, e) => { _startupCheck.Stop(); StartupHealth(); };
            SystemEvents.PowerModeChanged += OnPowerChanged;

            if (_s.AutoFixOnStart) Health.AutoFixQuiet();
            LoadIntoUi();
            ApplyPowerPolicy();
            _engine.Tick(true);
            _tick.Start(); _reapply.Start(); _startupCheck.Start();
            Log.Write("Started v" + Version + (startHidden ? " (tray)" : "") + " dpi=" + Ui.K);
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RegisterHotkeys(); }

        // =====================================================================
        // Shell
        // =====================================================================
        private void BuildShell()
        {
            W = Ui.S(600); X0 = Ui.S(24); CW = W - 2 * X0 - Ui.S(14);
            var work = Screen.PrimaryScreen.WorkingArea;
            int H = Math.Min(Ui.S(900), work.Height - Ui.S(30));
            ClientSize = new Size(W, H);

            Controls.Add(Ui.Text("GHOST DISPLAY", Ui.Big.Value, Ui.Fg, X0 - Ui.S(2), Ui.S(14), CW));
            Controls.Add(Ui.Text("v" + Version + "  ·  OLED görünüşü, avtomatik profillər, monitor idarəsi", Ui.Small.Value, Ui.Muted, X0, Ui.S(54), CW));

            string[] names = { "Ekran", "Monitor", "Avtomatik", "Ayarlar", "Diaqnostika" };
            int gap = Ui.S(6), tw = (W - 2 * X0 - gap * (names.Length - 1)) / names.Length;
            int tabY = Ui.S(84);
            for (int i = 0; i < names.Length; i++)
            {
                var b = new FlatBtn(names[i], 10, 36) { Width = tw, Location = new Point(X0 + i * (tw + gap), tabY) };
                int idx = i;
                b.Click += (o, e) => ShowPage(idx);
                _tabs.Add(b); Controls.Add(b);
            }

            int footerH = Ui.S(58);
            int top = tabY + Ui.S(36) + Ui.S(12);
            var pageRect = new Rectangle(0, top, W, H - top - footerH);
            var builders = new Action<Panel>[] { BuildScreenPage, BuildMonitorPage, BuildAutoPage, BuildSettingsPage, BuildHealthPage };
            foreach (var build in builders)
            {
                var p = new Panel { Bounds = pageRect, BackColor = Ui.Bg, AutoScroll = true };
                build(p);
                _pages.Add(p); Controls.Add(p);
            }

            var line = new Panel { BackColor = Ui.Border, Bounds = new Rectangle(0, H - footerH, W, Math.Max(1, Ui.S(1))) };
            Controls.Add(line);
            _active = Ui.Text("", Ui.Body.Value, Ui.Accent, X0, H - footerH + Ui.S(8), CW);
            _status = Ui.Text("", Ui.Small.Value, Ui.Muted, X0, H - footerH + Ui.S(32), CW);
            Controls.Add(_active); Controls.Add(_status);
            ShowPage(0);
        }

        private void ShowPage(int idx)
        {
            for (int i = 0; i < _pages.Count; i++) { _pages[i].Visible = i == idx; _tabs[i].Selected = i == idx; }
            if (idx == 1) RefreshMonitor();
            if (idx == 4) RefreshHealth();
        }

        private Label SectionTitle(Stack st, string text)
        {
            st.Gap(6);
            return st.Add(Ui.Text(text.ToUpperInvariant(), Ui.Section.Value, Ui.Muted, 0, 0, CW), 6);
        }

        /// <summary>Title + value on one line, hint below, slider below — measured from real font heights, so nothing overlaps.</summary>
        private Slider SliderRow(Stack st, string title, string hint, int min, int max, out Label value)
        {
            int y = st.Y;
            var t = Ui.Text(title, Ui.Title.Value, Ui.Fg, st.X, y, CW * 2 / 3);
            value = Ui.Text("", Ui.Title.Value, Ui.Accent, st.X + CW * 2 / 3, y, CW - CW * 2 / 3);
            value.TextAlign = ContentAlignment.TopRight;
            st.Host.Controls.Add(t); st.Host.Controls.Add(value);
            st.Y += t.Height;
            st.Add(Ui.Text(hint, Ui.Small.Value, Ui.Muted, 0, 0, CW), 0);
            var s = st.Add(new Slider { Minimum = min, Maximum = max, Width = CW + Ui.S(8) }, 14);
            s.Left = st.X - Ui.S(10) + Ui.S(6);
            return s;
        }

        private FlowLayoutPanel Flow(Stack st, int height)
        {
            var f = new FlowLayoutPanel { Width = CW + Ui.S(8), Height = height, BackColor = Color.Transparent, WrapContents = true, Margin = Padding.Empty };
            st.Add(f, 4);
            f.Left = st.X - Ui.S(4);
            return f;
        }

        private FlatBtn Btn(string text, int widthPx, EventHandler click)
        {
            var b = new FlatBtn(text, 10, 34) { Width = widthPx, Margin = new Padding(Ui.S(4)) };
            if (click != null) b.Click += click;
            return b;
        }

        private ComboBox Combo(int width)
        {
            return new ComboBox { Width = width, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Ui.Card, ForeColor = Ui.Fg, Font = Ui.Body.Value };
        }

        private TextBox Box(int width)
        {
            return new TextBox { Width = width, BackColor = Ui.Card, ForeColor = Ui.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Ui.Body.Value };
        }

        // =====================================================================
        // Page 1 — Ekran
        // =====================================================================
        private void BuildScreenPage(Panel pg)
        {
            var st = new Stack(pg, X0, CW, Ui.S(4));
            SectionTitle(st, "Presetlər  (Ctrl+Alt+1…7)");
            _presetPanel = Flow(st, PresetPanelHeight());
            st.Y = _presetPanel.Bottom + Ui.S(4);
            FillPresetButtons();
            _presetHint = st.Add(Ui.Text("", Ui.Body.Value, Ui.Accent, 0, 0, CW), 6);

            _vib = SliderRow(st, "Rəng canlılığı", "NVIDIA digital vibrance — rəngləri doyurur", 50, 100, out _vibV);
            _gam = SliderRow(st, "Qara dərinliyi", "Gamma — böyük dəyər = daha dərin, OLED kimi qara", 80, 150, out _gamV);
            _con = SliderRow(st, "Kontrast", "Qaranı daha qara, ağı daha parlaq edir", 0, 30, out _conV);
            _warm = SliderRow(st, "Rəng temperaturu", "Sol = soyuq / mavi   ·   sağ = isti / sarı", -10, 10, out _warmV);
            _warm.Center = 0;
            _bri = SliderRow(st, "Proqram parlaqlığı", "Qaranlıq otaq üçün əlavə qaraltma (fiziki parlaqlıq Monitor bölməsində)", 50, 100, out _briV);
            foreach (var s in new[] { _vib, _gam, _con, _warm, _bri }) s.ValueChanged += (o, e) => OnSlider();

            var row = Flow(st, Ui.S(88));
            int bw = (CW - Ui.S(24)) / 2;
            var cmp = Btn("Əvvəl / Sonra  (basılı saxla)", bw, null);
            cmp.MouseDown += (o, e) => { _engine.Compare = true; _engine.Tick(true); };
            cmp.MouseUp += (o, e) => { _engine.Compare = false; _engine.Tick(true); };
            cmp.MouseLeave += (o, e) => { if (_engine.Compare) { _engine.Compare = false; _engine.Tick(true); } };
            row.Controls.Add(cmp);
            row.Controls.Add(Btn("Preset kimi saxla", bw, (o, e) => SaveUserPreset()));
            row.Controls.Add(Btn("Kalibrasiya testi", bw, (o, e) => OpenCalibration()));
            row.Controls.Add(Btn("Standarta qaytar", bw, (o, e) => SelectPreset(Preset.Identity)));
            _screenPage = pg;
        }

        private Panel _screenPage;

        /// <summary>Preset rows can grow when user presets are added — shift everything below.</summary>
        private void RelayoutScreen()
        {
            if (_presetHint == null || _screenPage == null) return;
            int newTop = _presetPanel.Bottom + Ui.S(4);
            int dy = newTop - _presetHint.Top;
            if (dy == 0) return;
            foreach (Control c in _screenPage.Controls)
                if (c != _presetPanel && c.Top >= _presetHint.Top) c.Top += dy;
        }

        private int PresetPanelHeight()
        {
            int rows = (Preset.Everything.Count() + 3) / 4;
            return rows * (Ui.S(34) + 2 * Ui.S(4));
        }

        private void FillPresetButtons()
        {
            _presetPanel.Height = PresetPanelHeight();
            RelayoutScreen();
            _presetPanel.SuspendLayout();
            _presetPanel.Controls.Clear();
            int bw = (CW - Ui.S(32)) / 4;
            foreach (var p in Preset.Everything)
            {
                var b = Btn(p.Name, bw, null);
                b.Tag = p;
                b.Click += (o, e) => SelectPreset((Preset)((Control)o).Tag);
                _presetPanel.Controls.Add(b);
            }
            _presetPanel.ResumeLayout();
        }

        // =====================================================================
        // Page 2 — Monitor
        // =====================================================================
        private void BuildMonitorPage(Panel pg)
        {
            var st = new Stack(pg, X0, CW, Ui.S(4));
            SectionTitle(st, "Ekran məlumatı");
            _info = st.Add(Ui.Text("", Ui.Body.Value, Ui.Fg, 0, 0, CW, 4), 4);

            SectionTitle(st, "Fiziki parlaqlıq (ekranın işığı)");
            _hwBri = SliderRow(st, "Parlaqlıq", "Noutbuk ekranının arxa işığı — F7/F8 ilə eyni", 0, 100, out _hwBriV);
            _hwBri.ValueChanged += (o, e) => { _hwBriV.Text = _hwBri.Value + " %"; if (!_loading) { _hwDebounce.Stop(); _hwDebounce.Start(); } };

            SectionTitle(st, "Yenilənmə tezliyi");
            _hzPanel = Flow(st, Ui.S(44));

            SectionTitle(st, "Batareya və şarj");
            _batAuto = st.Add(new Toggle("Enerji mənbəyinə görə avtomatik dəyiş", CW), 6);
            _batAuto.CheckedChanged += (o, e) => { if (_loading) return; _s.BatteryAuto = _batAuto.Checked; SaveQuiet(); ApplyPowerPolicy(); _engine.Tick(true); };

            int lw = CW / 2;
            var l1 = Ui.Text("Batareyada tezlik:", Ui.Body.Value, Ui.Fg, st.X, st.Y + Ui.S(4), lw);
            _batHz = Combo(CW - lw); _batHz.Location = new Point(st.X + lw, st.Y);
            pg.Controls.Add(l1); pg.Controls.Add(_batHz); st.Y += _batHz.Height + Ui.S(8);
            _batHz.SelectedIndexChanged += (o, e) =>
            {
                if (_loading) return;
                var t = (string)_batHz.SelectedItem;
                int hz; _s.BatteryHz = t != null && int.TryParse(t.Split(' ')[0], out hz) ? hz : 0;
                SaveQuiet(); ApplyPowerPolicy();
            };

            var l2 = Ui.Text("Batareyada preset:", Ui.Body.Value, Ui.Fg, st.X, st.Y + Ui.S(4), lw);
            _batPreset = Combo(CW - lw); _batPreset.Location = new Point(st.X + lw, st.Y);
            pg.Controls.Add(l2); pg.Controls.Add(_batPreset); st.Y += _batPreset.Height + Ui.S(8);
            _batPreset.SelectedIndexChanged += (o, e) =>
            {
                if (_loading) return;
                _s.BatteryPreset = _batPreset.SelectedIndex <= 0 ? "" : (string)_batPreset.SelectedItem;
                SaveQuiet(); _engine.Tick(true);
            };

            _acMax = st.Add(new Toggle("Şarja qoşulanda ən yüksək tezliyə qayıt", CW), 6);
            _acMax.CheckedChanged += (o, e) => { if (_loading) return; _s.AcMaxHz = _acMax.Checked; SaveQuiet(); ApplyPowerPolicy(); };
            st.Add(Ui.Text("Məsələn: batareyada 60 Hz + Gecə preseti batareyanı 20–30% uzadır; şarja qoşulanda 165 Hz və əsas görünüş qayıdır.", Ui.Small.Value, Ui.Muted, 0, 0, CW, 2), 8);
        }

        private void RefreshMonitor()
        {
            _loading = true;
            _info.Text = "GPU:  " + DisplayHw.Gpus() + "\nRejim:  " + DisplayHw.CurrentMode() + "\nEnerji:  " + DisplayHw.BatteryText() + "\nNVIDIA:  " + Native.NvStatus + "   ·   " + Native.GammaStatus;

            int b = DisplayHw.GetBrightness();
            _hwBriAvailable = b >= 0;
            _hwBri.Enabled = _hwBriAvailable;
            if (_hwBriAvailable) { _hwBri.Value = b; _hwBriV.Text = b + " %"; } else _hwBriV.Text = "əlçatan deyil";

            var hz = DisplayHw.SupportedHz();
            int cur = DisplayHw.CurrentHz();
            _hzPanel.SuspendLayout(); _hzPanel.Controls.Clear();
            int bw = Math.Max(Ui.S(80), (CW - Ui.S(8) * Math.Max(1, hz.Count)) / Math.Max(1, Math.Min(6, hz.Count)));
            foreach (int h in hz)
            {
                int hh = h;
                var btn = Btn(h + " Hz", Math.Min(bw, Ui.S(120)), (o, e) => { DisplayHw.SetHz(hh); RefreshMonitor(); });
                btn.Selected = h == cur;
                _hzPanel.Controls.Add(btn);
            }
            if (hz.Count == 0) _hzPanel.Controls.Add(Ui.Text("Tezlik siyahısı oxunmadı.", Ui.Body.Value, Ui.Muted, 0, 0, CW));
            _hzPanel.ResumeLayout();

            _batHz.Items.Clear(); _batHz.Items.Add("Dəyişmə");
            foreach (int h in hz) _batHz.Items.Add(h + " Hz");
            int idx = _batHz.Items.IndexOf(_s.BatteryHz + " Hz");
            _batHz.SelectedIndex = _s.BatteryHz > 0 && idx > 0 ? idx : 0;

            _batPreset.Items.Clear(); _batPreset.Items.Add("Dəyişmə");
            foreach (var p in Preset.Everything) _batPreset.Items.Add(p.Name);
            int pidx = _batPreset.Items.IndexOf(_s.BatteryPreset);
            _batPreset.SelectedIndex = pidx > 0 ? pidx : 0;

            _batAuto.Checked = _s.BatteryAuto; _acMax.Checked = _s.AcMaxHz;
            _loading = false;
        }

        private void OnPowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.StatusChange) return;
            BeginInvoke(new Action(() => { ApplyPowerPolicy(); _engine.Tick(true); if (_pages[1].Visible) RefreshMonitor(); }));
        }

        private void ApplyPowerPolicy()
        {
            if (!_s.BatteryAuto) return;
            if (DisplayHw.OnBattery) { if (_s.BatteryHz > 0) DisplayHw.SetHz(_s.BatteryHz); }
            else if (_s.AcMaxHz)
            {
                var hz = DisplayHw.SupportedHz();
                if (hz.Count > 0) DisplayHw.SetHz(hz.Max());
            }
        }

        // =====================================================================
        // Page 3 — Avtomatik
        // =====================================================================
        private void BuildAutoPage(Panel pg)
        {
            var st = new Stack(pg, X0, CW, Ui.S(4));
            SectionTitle(st, "Proqrama görə preset");
            _autoSwitch = st.Add(new Toggle("Oyun açılanda Oyun, film açılanda Kino… avtomatik", CW), 8);
            _autoSwitch.CheckedChanged += (o, e) => { if (_loading) return; _s.AutoSwitch = _autoSwitch.Checked; SaveQuiet(); if (_trayAuto != null) _trayAuto.Checked = _s.AutoSwitch; _engine.Tick(true); };

            _rules = new ListView
            {
                View = View.Details, FullRowSelect = true, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable,
                Width = CW, Height = Ui.S(230), BackColor = Ui.Card, ForeColor = Ui.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Ui.Body.Value
            };
            _rules.Columns.Add("Proqram (.exe)", CW * 62 / 100);
            _rules.Columns.Add("Preset", CW * 33 / 100);
            st.Add(_rules, 8);

            int y = st.Y;
            _exeBox = Box(CW * 45 / 100); _exeBox.Location = new Point(st.X, y);
            _rulePreset = Combo(CW * 28 / 100); _rulePreset.Location = new Point(st.X + CW * 47 / 100, y);
            var add = Btn("Əlavə et", CW * 23 / 100, (o, e) => AddRule(_exeBox.Text, (string)_rulePreset.SelectedItem));
            add.Location = new Point(st.X + CW * 77 / 100, y - Ui.S(2));
            pg.Controls.Add(_exeBox); pg.Controls.Add(_rulePreset); pg.Controls.Add(add);
            st.Y += Math.Max(add.Height, _exeBox.Height) + Ui.S(8);

            var row = Flow(st, Ui.S(44));
            int bw = (CW - Ui.S(24)) / 3;
            row.Controls.Add(Btn("Son proqramı götür", bw, (o, e) => { if (!string.IsNullOrEmpty(_engine.LastForegroundExe)) _exeBox.Text = _engine.LastForegroundExe; }));
            row.Controls.Add(Btn("Seçiləni sil", bw, (o, e) => RemoveSelectedRules()));
            row.Controls.Add(Btn("Standart siyahı", bw, (o, e) => { _s.Rules = AppRule.Defaults(); SaveQuiet(); FillRules(); }));
            _lastApp = st.Add(Ui.Text("", Ui.Small.Value, Ui.Muted, 0, 0, CW), 6);

            SectionTitle(st, "Gecə rejimi");
            _night = st.Add(new Toggle("Bu saatlarda Gecə presetini avtomatik aç", CW), 6);
            _night.CheckedChanged += (o, e) => { if (_loading) return; _s.NightSchedule = _night.Checked; SaveQuiet(); _engine.Tick(true); };
            y = st.Y;
            var lf = Ui.Text("Başlanğıc:", Ui.Body.Value, Ui.Fg, st.X, y + Ui.S(4), Ui.S(100));
            _nightFrom = Box(Ui.S(80)); _nightFrom.Location = new Point(st.X + Ui.S(100), y); _nightFrom.TextAlign = HorizontalAlignment.Center;
            var lt = Ui.Text("Son:", Ui.Body.Value, Ui.Fg, st.X + Ui.S(210), y + Ui.S(4), Ui.S(60));
            _nightTo = Box(Ui.S(80)); _nightTo.Location = new Point(st.X + Ui.S(270), y); _nightTo.TextAlign = HorizontalAlignment.Center;
            _nightFrom.Leave += (o, e) => { _s.NightFrom = DisplaySettings.ValidTime(_nightFrom.Text, _s.NightFrom); _nightFrom.Text = _s.NightFrom; SaveQuiet(); _engine.Tick(true); };
            _nightTo.Leave += (o, e) => { _s.NightTo = DisplaySettings.ValidTime(_nightTo.Text, _s.NightTo); _nightTo.Text = _s.NightTo; SaveQuiet(); _engine.Tick(true); };
            pg.Controls.Add(lf); pg.Controls.Add(_nightFrom); pg.Controls.Add(lt); pg.Controls.Add(_nightTo);
            st.Y += _nightFrom.Height + Ui.S(10);
            st.Add(Ui.Text("Prioritet: proqram qaydası → batareya → gecə → əsas görünüş (Ekran).", Ui.Small.Value, Ui.Muted, 0, 0, CW), 8);
        }

        private void FillRules()
        {
            _rules.BeginUpdate(); _rules.Items.Clear();
            foreach (var r in _s.Rules) _rules.Items.Add(new ListViewItem(new[] { r.Exe, r.Preset }) { Tag = r });
            _rules.EndUpdate();
            var sel = (string)_rulePreset.SelectedItem;
            _rulePreset.Items.Clear();
            foreach (var p in Preset.Everything) _rulePreset.Items.Add(p.Name);
            int i = sel == null ? 2 : _rulePreset.Items.IndexOf(sel);
            _rulePreset.SelectedIndex = Math.Max(0, i);
        }

        private void AddRule(string exe, string preset)
        {
            exe = (exe ?? "").Trim().Trim('"');
            if (exe.Length == 0 || preset == null) return;
            exe = Path.GetFileName(exe);
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
            _s.Rules.RemoveAll(r => string.Equals(r.Exe, exe, StringComparison.OrdinalIgnoreCase));
            _s.Rules.Add(new AppRule(exe, preset));
            SaveQuiet(); FillRules(); _exeBox.Clear();
        }

        private void RemoveSelectedRules()
        {
            foreach (ListViewItem it in _rules.SelectedItems) _s.Rules.Remove((AppRule)it.Tag);
            SaveQuiet(); FillRules();
        }

        // =====================================================================
        // Page 4 — Ayarlar
        // =====================================================================
        private void BuildSettingsPage(Panel pg)
        {
            var st = new Stack(pg, X0, CW, Ui.S(4));
            SectionTitle(st, "Ümumi");
            _autostart = st.Add(new Toggle("Windows ilə avtomatik başla (gizli, saatın yanında)", CW), 4);
            _keep = st.Add(new Toggle("Daim tətbiq et — oyun və ya drayver sıfırlasa 8 saniyədə geri qaytar", CW), 4);
            _hotkeys = st.Add(new Toggle("Qısayol düymələri (Ctrl+Alt+1…7, Ctrl+Alt+0)", CW), 4);
            _restoreExit = st.Add(new Toggle("Çıxanda ekranı standarta qaytar", CW), 4);
            _autoFix = st.Add(new Toggle("Başlayanda problemləri yoxla və sadələrini özü düzəlt", CW), 8);
            _autostart.CheckedChanged += (o, e) => { if (!_loading) Autostart.Set(_autostart.Checked); };
            _keep.CheckedChanged += (o, e) => { if (_loading) return; _s.KeepApplied = _keep.Checked; SaveQuiet(); };
            _hotkeys.CheckedChanged += (o, e) => { if (_loading) return; _s.Hotkeys = _hotkeys.Checked; SaveQuiet(); RegisterHotkeys(); };
            _restoreExit.CheckedChanged += (o, e) => { if (_loading) return; _s.RestoreOnExit = _restoreExit.Checked; SaveQuiet(); };
            _autoFix.CheckedChanged += (o, e) => { if (_loading) return; _s.AutoFixOnStart = _autoFix.Checked; SaveQuiet(); };

            SectionTitle(st, "Mənim presetlərim");
            _userPresets = new ListBox { Width = CW, Height = Ui.S(96), BackColor = Ui.Card, ForeColor = Ui.Fg, BorderStyle = BorderStyle.FixedSingle, Font = Ui.Body.Value };
            st.Add(_userPresets, 6);
            var prow = Flow(st, Ui.S(44));
            int bw = (CW - Ui.S(24)) / 3;
            prow.Controls.Add(Btn("Seçiləni tətbiq et", bw, (o, e) => { var p = SelectedUserPreset(); if (p != null) SelectPreset(p); }));
            prow.Controls.Add(Btn("Seçiləni sil", bw, (o, e) => DeleteUserPreset()));
            prow.Controls.Add(Btn("Yeni (Ekrandan)", bw, (o, e) => SaveUserPreset()));

            SectionTitle(st, "Qısayollar");
            st.Add(Ui.Text("Ctrl+Alt+1 OLED     Ctrl+Alt+2 OLED Max   Ctrl+Alt+3 Oyun\nCtrl+Alt+4 Kino     Ctrl+Alt+5 İş / Kod   Ctrl+Alt+6 Foto\nCtrl+Alt+7 Gecə     Ctrl+Alt+0 fasilə (standart ekran)", Ui.Mono.Value, Ui.Fg, 0, 0, CW, 3), 8);

            SectionTitle(st, "Fayllar");
            var frow = Flow(st, Ui.S(88));
            frow.Controls.Add(Btn("Ayarları ixrac et", bw, (o, e) => ExportSettings()));
            frow.Controls.Add(Btn("Ayarları idxal et", bw, (o, e) => ImportSettings()));
            frow.Controls.Add(Btn("Ayarlar qovluğu", bw, (o, e) => { Directory.CreateDirectory(DisplaySettings.Dir); Health.Shell(DisplaySettings.Dir); }));
            frow.Controls.Add(Btn("NVIDIA paneli", bw, (o, e) => { if (!Health.Shell("shell:AppsFolder\\NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj!NVIDIACorp.NVIDIAControlPanel")) Health.Shell("nvcplui.exe"); }));
            frow.Controls.Add(Btn("Zavod ayarları", bw, (o, e) => FactoryReset()));

            st.Add(Ui.Text("Ghost Display Tuner " + Version + "  ·  KeraCODING\nRəng canlılığı: NVIDIA NVAPI  ·  Qara/temperatur: Windows gamma cədvəli  ·  Parlaqlıq: WMI", Ui.Small.Value, Ui.Muted, 0, 0, CW, 2), 8);
        }

        private Preset SelectedUserPreset()
        {
            var name = _userPresets.SelectedItem as string;
            return name == null ? null : Preset.User.FirstOrDefault(p => p.Name == name);
        }

        private void FillUserPresets()
        {
            _userPresets.Items.Clear();
            foreach (var p in Preset.User) _userPresets.Items.Add(p.Name);
            if (Preset.User.Count == 0) _userPresets.Items.Add("(hələ yoxdur — Ekran → \"Preset kimi saxla\")");
        }

        private void SaveUserPreset()
        {
            string name = Prompt("Presetin adı:", "Mənim " + (Preset.User.Count + 1));
            if (string.IsNullOrWhiteSpace(name)) return;
            name = name.Trim().Replace("=", "-").Replace(",", " ");
            if (Preset.All.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            { MessageBox.Show("Bu ad hazır presetə məxsusdur. Başqa ad seçin.", "Ghost Display"); return; }
            Preset.User.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            Preset.User.Add(new Preset(name, "Sizin presetiniz", _s.Vibrance, _s.Gamma, _s.Contrast, _s.Warmth, _s.Brightness) { IsUser = true });
            _s.Preset = name;
            SaveQuiet(); RebuildPresetUi();
        }

        private void DeleteUserPreset()
        {
            var p = SelectedUserPreset();
            if (p == null) return;
            Preset.User.Remove(p);
            _s.Rules.RemoveAll(r => r.Preset == p.Name);
            if (_s.BatteryPreset == p.Name) _s.BatteryPreset = "";
            SaveQuiet(); RebuildPresetUi();
        }

        private void RebuildPresetUi()
        {
            FillPresetButtons(); FillUserPresets(); FillRules(); HighlightPreset(); BuildTrayMenu();
        }

        private void ExportSettings()
        {
            SaveQuiet();
            using (var d = new SaveFileDialog { FileName = "GhostDisplay-ayarlar.ini", Filter = "Ghost Display ayarları (*.ini)|*.ini" })
                if (d.ShowDialog(this) == DialogResult.OK) { File.Copy(DisplaySettings.FileOnDisk, d.FileName, true); SetStatus("İxrac edildi: " + d.FileName, false); }
        }

        private void ImportSettings()
        {
            using (var d = new OpenFileDialog { Filter = "Ghost Display ayarları (*.ini)|*.ini" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.Copy(d.FileName, DisplaySettings.FileOnDisk, true);
                Log.Write("Settings imported from " + d.FileName);
                _exiting = true; _tray.Visible = false;
                Application.Restart();
            }
        }

        private void FactoryReset()
        {
            if (MessageBox.Show("Bütün ayarlar, qaydalar və sizin presetləriniz silinsin?", "Ghost Display", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try { File.Delete(DisplaySettings.FileOnDisk); } catch { }
            Log.Write("Factory reset");
            _exiting = true; _tray.Visible = false;
            Application.Restart();
        }

        private string Prompt(string label, string def)
        {
            using (var f = new Form { Text = "Ghost Display", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, BackColor = Ui.Bg, ForeColor = Ui.Fg, AutoScaleMode = AutoScaleMode.None })
            {
                f.ClientSize = new Size(Ui.S(380), Ui.S(140));
                var l = Ui.Text(label, Ui.Body.Value, Ui.Fg, Ui.S(16), Ui.S(14), Ui.S(348));
                var t = Box(Ui.S(348)); t.Location = new Point(Ui.S(16), Ui.S(44)); t.Text = def;
                var ok = new FlatBtn("Saxla", 110) { Location = new Point(Ui.S(254), Ui.S(90)), Primary = true };
                ok.Click += (o, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                f.Controls.Add(l); f.Controls.Add(t); f.Controls.Add(ok);
                f.Shown += (o, e) => { t.Focus(); t.SelectAll(); };
                t.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); } };
                return f.ShowDialog(this) == DialogResult.OK ? t.Text : null;
            }
        }

        // =====================================================================
        // Page 5 — Diaqnostika
        // =====================================================================
        private void BuildHealthPage(Panel pg)
        {
            var st = new Stack(pg, X0, CW, Ui.S(4));
            SectionTitle(st, "Ekran sağlamlığı və avtomatik düzəlişlər");
            var row = Flow(st, Ui.S(44));
            int bw = (CW - Ui.S(24)) / 3;
            row.Controls.Add(Btn("Yenidən yoxla", bw, (o, e) => RefreshHealth()));
            var all = Btn("Hamısını düzəlt", bw, (o, e) => FixAll()); all.Primary = true;
            row.Controls.Add(all);
            row.Controls.Add(Btn("Jurnalı aç", bw, (o, e) => Health.Shell(Path.Combine(DisplaySettings.Dir, "log.txt"))));
            _healthList = new Panel { Width = CW + Ui.S(4), Height = Ui.S(520), BackColor = Color.Transparent };
            st.Add(_healthList, 8);
        }

        private void RefreshHealth()
        {
            var items = Health.Check();
            _engine.Tick(true);
            _healthList.SuspendLayout(); _healthList.Controls.Clear();
            int y = 0;
            int btnW = Ui.S(140), textW = CW - btnW - Ui.S(48);
            foreach (var h in items)
            {
                var item = h;
                var dot = Ui.Text(h.Ok ? "✔" : "!", Ui.Title.Value, h.Ok ? Ui.Good : Ui.Warn, 0, y, Ui.S(28));
                var t = Ui.Text(h.Title, Ui.Title.Value, Ui.Fg, Ui.S(30), y, textW);
                var d = Ui.Text(h.Detail, Ui.Small.Value, Ui.Muted, Ui.S(30), y + t.Height, textW, 2);
                _healthList.Controls.Add(dot); _healthList.Controls.Add(t); _healthList.Controls.Add(d);
                if (!h.Ok && h.Fix != null)
                {
                    var b = new FlatBtn(h.FixLabel, 10, 34) { Width = btnW, Location = new Point(CW - btnW, y + Ui.S(6)) };
                    b.Click += (o, e) => RunFix(item);
                    _healthList.Controls.Add(b);
                }
                y += t.Height + d.Height + Ui.S(12);
            }
            _healthList.Height = y;
            _healthList.ResumeLayout();
            int bad = items.Count(x => !x.Ok);
            SetStatus(bad == 0 ? "Diaqnostika: hər şey qaydasındadır." : "Diaqnostika: " + bad + " problem tapıldı.", bad > 0);
        }

        private void RunFix(HealthItem h)
        {
            bool ok = false;
            try { ok = h.Fix(); } catch (Exception ex) { Log.Write("Fix failed (" + h.Title + "): " + ex.Message); }
            Log.Write("Fix '" + h.Title + "': " + (ok ? "OK" : "not applied"));
            RefreshHealth();
            if (ok && h.Title.StartsWith("Gamma"))
                MessageBox.Show("Düzəldildi. Tam təsir üçün kompüteri yenidən başladın.", "Ghost Display", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void FixAll()
        {
            foreach (var h in Health.Check().Where(x => !x.Ok && x.Fix != null && !x.FixLabel.StartsWith("Ayarları") && !x.FixLabel.StartsWith("Armoury")))
            {
                try { h.Fix(); Log.Write("FixAll: " + h.Title); } catch (Exception ex) { Log.Write("FixAll failed: " + ex.Message); }
            }
            RefreshHealth();
        }

        private void StartupHealth()
        {
            if (!_s.AutoFixOnStart) return;
            var bad = Health.Check().Where(x => !x.Ok).ToList();
            _engine.Tick(true);
            if (bad.Count > 0 && _tray != null)
                _tray.ShowBalloonTip(4000, "Ghost Display", bad.Count + " problem: " + string.Join(", ", bad.Select(b => b.Title)) + ". Diaqnostika bölməsinə baxın.", ToolTipIcon.Warning);
        }

        // =====================================================================
        // Tray + hotkeys
        // =====================================================================
        private void BuildTray()
        {
            _trayMenu = new ContextMenuStrip();
            _tray = new NotifyIcon { Icon = Icon, Text = "Ghost Display", ContextMenuStrip = _trayMenu, Visible = true };
            _tray.DoubleClick += (o, e) => ShowMain();
            BuildTrayMenu();
        }

        private void BuildTrayMenu()
        {
            if (_trayMenu == null) return;
            _trayMenu.Items.Clear();
            _trayMenu.Items.Add("Aç", null, (o, e) => ShowMain());
            _trayMenu.Items.Add(new ToolStripSeparator());
            foreach (var p in Preset.Everything) { var pp = p; _trayMenu.Items.Add(p.Name, null, (o, e) => SelectPreset(pp)); }
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayAuto = new ToolStripMenuItem("Avtomatik keçid", null, (o, e) => { _autoSwitch.Checked = !_autoSwitch.Checked; }) { Checked = _s.AutoSwitch };
            _trayPause = new ToolStripMenuItem("Fasilə (standart ekran)", null, (o, e) => TogglePause()) { Checked = _engine.Paused };
            _trayMenu.Items.Add(_trayAuto); _trayMenu.Items.Add(_trayPause);
            _trayMenu.Items.Add("Kalibrasiya testi", null, (o, e) => OpenCalibration());
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add("Çıxış", null, (o, e) => ExitApp());
        }

        private void ShowMain() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        private void ExitApp()
        {
            _exiting = true;
            if (_s.RestoreOnExit) _engine.RestoreWindowsDefault();
            _tray.Visible = false;
            Log.Write("Exit");
            Application.Exit();
        }

        private void TogglePause()
        {
            _engine.Paused = !_engine.Paused;
            if (_trayPause != null) _trayPause.Checked = _engine.Paused;
            _engine.Tick(true);
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        private const uint ModAlt = 1, ModCtrl = 2, ModNoRepeat = 0x4000;
        private const int WmHotkey = 0x0312;

        private void RegisterHotkeys()
        {
            if (!IsHandleCreated) return;
            for (int i = 0; i <= 7; i++) { try { UnregisterHotKey(Handle, 100 + i); } catch { } }
            if (!_s.Hotkeys) return;
            int failed = 0;
            for (int i = 0; i <= 7; i++)
            {
                try { if (!RegisterHotKey(Handle, 100 + i, ModCtrl | ModAlt | ModNoRepeat, (uint)('0' + i))) failed++; }
                catch { failed++; }
            }
            if (failed > 0) Log.Write(failed + " hotkey(s) could not be registered (used by another app).");
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey)
            {
                int n = m.WParam.ToInt32() - 100;
                if (n == 0) TogglePause();
                else if (n >= 1 && n <= Preset.All.Length) SelectPreset(Preset.All[n - 1]);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true; Hide();
                _tray.ShowBalloonTip(2500, "Ghost Display", "Arxa fonda işləyir. Saatın yanındakı ikondan açın.", ToolTipIcon.Info);
                return;
            }
            SystemEvents.PowerModeChanged -= OnPowerChanged;
            _tray.Visible = false;
            base.OnFormClosing(e);
        }

        // =====================================================================
        // Logic
        // =====================================================================
        private void LoadIntoUi()
        {
            _loading = true;
            _vib.Value = _s.Vibrance; _gam.Value = _s.Gamma; _con.Value = _s.Contrast;
            _warm.Value = _s.Warmth; _bri.Value = _s.Brightness;
            _keep.Checked = _s.KeepApplied; _autostart.Checked = Autostart.IsEnabled();
            _hotkeys.Checked = _s.Hotkeys; _restoreExit.Checked = _s.RestoreOnExit; _autoFix.Checked = _s.AutoFixOnStart;
            _autoSwitch.Checked = _s.AutoSwitch; _night.Checked = _s.NightSchedule;
            _nightFrom.Text = _s.NightFrom; _nightTo.Text = _s.NightTo;
            if (_trayAuto != null) _trayAuto.Checked = _s.AutoSwitch;
            FillRules(); FillUserPresets();
            _loading = false;
            UpdateLabels(); HighlightPreset();
        }

        private void OnSlider()
        {
            UpdateLabels();
            if (_loading) return;
            _s.Vibrance = _vib.Value; _s.Gamma = _gam.Value; _s.Contrast = _con.Value;
            _s.Warmth = _warm.Value; _s.Brightness = _bri.Value;
            var match = Preset.Everything.FirstOrDefault(p => p.ToSettings().SamePicture(_s));
            _s.Preset = match != null ? match.Name : "Xüsusi";
            HighlightPreset();
            _debounce.Stop(); _debounce.Start();
        }

        private void UpdateLabels()
        {
            _vibV.Text = _vib.Value + " %";
            _gamV.Text = (_gam.Value / 100.0).ToString("0.00");
            _conV.Text = "+" + _con.Value + " %";
            _warmV.Text = _warm.Value == 0 ? "neytral" : _warm.Value < 0 ? "soyuq " + (-_warm.Value) : "isti " + _warm.Value;
            _briV.Text = _bri.Value + " %";
        }

        internal void SelectPreset(Preset p)
        {
            p.ApplyTo(_s);
            _engine.Paused = false; if (_trayPause != null) _trayPause.Checked = false;
            LoadIntoUi(); SaveQuiet(); _engine.Tick(true);
        }

        internal void Nudge(int dVib, int dGam, int dWarm)
        {
            _vib.Value += dVib; _gam.Value += dGam; _warm.Value += dWarm;
        }

        internal string Summary()
        {
            return "Canlılıq " + _vibV.Text + "   Qara " + _gamV.Text + "   Temperatur " + _warmV.Text + "   Kontrast " + _conV.Text;
        }

        private void HighlightPreset()
        {
            Preset match = null;
            foreach (Control c in _presetPanel.Controls)
            {
                var p = c.Tag as Preset;
                var b = c as FlatBtn;
                if (p == null || b == null) continue;
                bool on = p.ToSettings().SamePicture(_s);
                b.Selected = on;
                if (on && (match == null || p.Name == _s.Preset)) match = p;
            }
            foreach (Control c in _presetPanel.Controls)
            {
                var b = c as FlatBtn;
                if (b != null && match != null && c.Tag is Preset) b.Selected = ((Preset)c.Tag) == match;
            }
            _presetHint.Text = match != null ? match.Name + " — " + match.Hint : "Xüsusi ayar — \"Preset kimi saxla\" ilə adlandıra bilərsiniz";
        }

        private void OnEngineState()
        {
            _active.Text = "Aktiv: " + _engine.ActiveName + "  ·  " + _engine.ActiveReason;
            string tip = "Ghost Display — " + _engine.ActiveName;
            _tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            if (_lastApp != null) _lastApp.Text = string.IsNullOrEmpty(_engine.LastForegroundExe) ? "" : "Son aktiv proqram: " + _engine.LastForegroundExe;
            bool nv = Native.NvStatus.EndsWith("OK"), gm = Native.GammaStatus.EndsWith("OK");
            SetStatus((nv ? "✔ " : "✖ ") + Native.NvStatus + "      " + (gm ? "✔ " : "✖ ") + Native.GammaStatus, !(nv && gm));
        }

        private void SetStatus(string text, bool warn) { _status.Text = text; _status.ForeColor = warn ? Ui.Warn : Ui.Muted; }

        private void SaveQuiet() { try { _s.Save(); } catch (Exception ex) { Log.Write("Save failed: " + ex.Message); } }

        internal void OpenCalibration()
        {
            bool wasAuto = _s.AutoSwitch;
            _s.AutoSwitch = false; _engine.Paused = false; _engine.Tick(true);
            using (var f = new CalibrationForm(this)) f.ShowDialog();
            _s.AutoSwitch = wasAuto; SaveQuiet(); _engine.Tick(true);
        }
    }
}
