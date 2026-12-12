using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GhostDisplay
{
    /// <summary>Theme, DPI scaling and own-drawn controls (Windows' TrackBar/CheckBox look poor on dark UIs and overlap text).</summary>
    internal static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(11, 11, 14);
        public static readonly Color Card = Color.FromArgb(20, 20, 25);
        public static readonly Color CardHover = Color.FromArgb(30, 30, 37);
        public static readonly Color Border = Color.FromArgb(46, 46, 54);
        public static readonly Color Fg = Color.FromArgb(236, 236, 242);
        public static readonly Color Muted = Color.FromArgb(140, 140, 152);
        public static readonly Color Accent = Color.FromArgb(0, 200, 255);
        public static readonly Color AccentDim = Color.FromArgb(0, 64, 86);
        public static readonly Color Good = Color.FromArgb(80, 220, 140);
        public static readonly Color Warn = Color.FromArgb(255, 180, 60);

        public static float K = 1f;   // DPI factor (1 = 96 dpi)
        public static int S(int px) { return (int)Math.Round(px * K); }

        public static void InitDpi()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) K = Math.Max(1f, g.DpiX / 96f);
            float forced; // test hook: GHOST_UI_SCALE=1.5
            if (float.TryParse(Environment.GetEnvironmentVariable("GHOST_UI_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out forced) && forced >= 1f && forced <= 3f) K = forced;
        }

        // Fonts are given in pixels (already DPI-scaled) so layout math stays exact.
        public static Font F(float px, bool bold = false)
        {
            return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px * K, FontStyle.Regular, GraphicsUnit.Pixel);
        }
        public static readonly Lazy<Font> Body = new Lazy<Font>(() => F(13.5f));
        public static readonly Lazy<Font> Small = new Lazy<Font>(() => F(12f));
        public static readonly Lazy<Font> Title = new Lazy<Font>(() => F(14.5f, true));
        public static readonly Lazy<Font> Section = new Lazy<Font>(() => F(11.5f, true));
        public static readonly Lazy<Font> Big = new Lazy<Font>(() => F(26f, true));
        public static readonly Lazy<Font> Mono = new Lazy<Font>(() => new Font("Consolas", 12.5f * K, FontStyle.Regular, GraphicsUnit.Pixel));

        public static Label Text(string t, Font f, Color c, int x, int y, int w, int lines = 1)
        {
            int h = (int)Math.Ceiling(f.GetHeight() * lines) + S(4);
            if (!string.IsNullOrEmpty(t))
            {
                var m = TextRenderer.MeasureText(t, f, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                h = Math.Max(h, m.Height + S(4));
            }
            return new Label { Text = t, Font = f, ForeColor = c, BackColor = Color.Transparent, AutoSize = false, Location = new Point(x, y), Size = new Size(w, h), UseMnemonic = false };
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            if (d <= 0) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>Flat rounded button with hover and "selected" state.</summary>
    internal class FlatBtn : Control
    {
        private bool _hover, _down;
        public bool Selected { get { return _sel; } set { _sel = value; Invalidate(); } }
        private bool _sel;
        public bool Primary;

        public FlatBtn(string text, int w, int h = 34)
        {
            Text = text; Size = new Size(Ui.S(w), Ui.S(h)); Font = Ui.Body.Value;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = _sel ? Ui.AccentDim : Primary ? Color.FromArgb(0, 120, 155) : _down ? Ui.Border : _hover ? Ui.CardHover : Ui.Card;
            Color edge = _sel || Primary ? Ui.Accent : _hover ? Color.FromArgb(70, 70, 80) : Ui.Border;
            using (var p = Ui.Round(r, Ui.S(7)))
            using (var b = new SolidBrush(fill))
            using (var pen = new Pen(edge, Math.Max(1f, Ui.K)))
            { g.FillPath(b, p); g.DrawPath(pen, p); }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? Ui.Fg : Ui.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Slider with rounded track, accent fill and round thumb. Arrow keys / wheel supported.</summary>
    internal class Slider : Control
    {
        private int _min, _max = 100, _val;
        private bool _drag, _hover;
        public event EventHandler ValueChanged;
        public int Minimum { get { return _min; } set { _min = value; Value = _val; } }
        public int Maximum { get { return _max; } set { _max = value; Value = _val; } }
        public int Center = int.MinValue;   // fill from this value (e.g. 0 for temperature)

        public int Value
        {
            get { return _val; }
            set
            {
                int v = Math.Max(_min, Math.Min(_max, value));
                if (v == _val) return;
                _val = v; Invalidate();
                var h = ValueChanged; if (h != null) h(this, EventArgs.Empty);
            }
        }

        public Slider()
        {
            Height = Ui.S(28); TabStop = true; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private float Pad { get { return Ui.S(10); } }
        private float X(int v) { return Pad + (Width - 2 * Pad) * (v - _min) / (float)Math.Max(1, _max - _min); }

        private void SetFromMouse(int x)
        {
            float t = (x - Pad) / Math.Max(1f, Width - 2 * Pad);
            Value = (int)Math.Round(_min + t * (_max - _min));
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); _drag = true; SetFromMouse(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromMouse(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _drag = false; base.OnMouseUp(e); }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += e.Delta > 0 ? 1 : -1; base.OnMouseWheel(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value--;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value++;
            else if (e.KeyCode == Keys.PageDown) Value -= 5;
            else if (e.KeyCode == Keys.PageUp) Value += 5;
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float cy = Height / 2f, th = Ui.S(6), r = Ui.S(9);
            var track = new RectangleF(Pad, cy - th / 2, Width - 2 * Pad, th);
            using (var p = Ui.Round(track, th / 2)) using (var b = new SolidBrush(Ui.Border)) g.FillPath(b, p);

            float from = Center == int.MinValue ? Pad : X(Math.Max(_min, Math.Min(_max, Center)));
            float to = X(_val);
            var fill = RectangleF.FromLTRB(Math.Min(from, to), track.Top, Math.Max(from, to), track.Bottom);
            if (fill.Width > 0.5f)
                using (var p = Ui.Round(fill, th / 2)) using (var b = new SolidBrush(Ui.Accent)) g.FillPath(b, p);

            float rr = _hover || _drag || Focused ? r + Ui.S(1) : r;
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, to - rr, cy - rr, rr * 2, rr * 2);
            using (var pen = new Pen(Ui.Accent, Ui.S(3))) g.DrawEllipse(pen, to - rr, cy - rr, rr * 2, rr * 2);
        }
    }

    /// <summary>Toggle switch with label to the right (replaces CheckBox).</summary>
    internal class Toggle : Control
    {
        private bool _on;
        public event EventHandler CheckedChanged;
        public bool Checked
        {
            get { return _on; }
            set { if (_on == value) return; _on = value; Invalidate(); var h = CheckedChanged; if (h != null) h(this, EventArgs.Empty); }
        }

        public Toggle(string text, int width)
        {
            Text = text; Font = Ui.Body.Value; Cursor = Cursors.Hand; TabStop = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            int textW = width - Ui.S(56);
            var sz = TextRenderer.MeasureText(text, Font, new Size(textW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Size = new Size(width, Math.Max(Ui.S(28), sz.Height + Ui.S(6)));
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Ui.S(40), h = Ui.S(22), y = Ui.S(3);
            var r = new RectangleF(1, y, w, h);
            using (var p = Ui.Round(r, h / 2)) using (var b = new SolidBrush(_on ? Ui.Accent : Ui.Border)) g.FillPath(b, p);
            float k = h - Ui.S(6);
            float kx = _on ? r.Right - k - Ui.S(3) : r.X + Ui.S(3);
            using (var b = new SolidBrush(_on ? Color.Black : Ui.Fg)) g.FillEllipse(b, kx, y + Ui.S(3), k, k);
            var tr = new Rectangle(Ui.S(52), 0, Width - Ui.S(52), Height);
            TextRenderer.DrawText(g, Text, Font, tr, Ui.Fg, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Top);
        }
    }

    /// <summary>Vertical stacking helper with DPI-scaled spacing.</summary>
    internal class Stack
    {
        public readonly Control Host;
        public int Y, X, W;
        public Stack(Control host, int x, int w, int y = 0) { Host = host; X = x; W = w; Y = y; }
        public T Add<T>(T c, int gapAfter = 8) where T : Control
        {
            c.Location = new Point(X, Y); Host.Controls.Add(c);
            Y += c.Height + Ui.S(gapAfter);
            return c;
        }
        public void Gap(int px) { Y += Ui.S(px); }
    }
}
