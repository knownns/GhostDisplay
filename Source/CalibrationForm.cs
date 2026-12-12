using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GhostDisplay
{
    /// <summary>Full-screen test patterns with live keyboard adjustment.</summary>
    internal class CalibrationForm : Form
    {
        private readonly MainForm _main;
        private int _page;

        private static readonly string[] Titles =
        {
            "1/6  QARA SƏVİYYƏSİ",
            "2/6  AĞ SƏVİYYƏSİ",
            "3/6  BOZ BALANSI (rəng çaları)",
            "4/6  GAMMA (orta tonlar)",
            "5/6  RƏNG CANLILIĞI",
            "6/6  TAM QARA (IPS parıltısı)"
        };

        private static readonly string[] Tips =
        {
            "0 və 1 görünməməli, 2-dən başlayaraq kvadratlar seçilməlidir. Heç biri görünmürsə: S (qaranı azalt). Hamısı görünürsə: W (qaranı artır).",
            "250-254 kvadratları bir-birindən zorla da olsa seçilməlidir. Birləşirsə: Kontrastı azaldın.",
            "Bütün zolaq təmiz boz olmalıdır — qəhvəyi/çəhrayı çalar varsa A (soyuq), mavi/göy varsa D (isti).",
            "Uzaqdan baxın (gözləri qıyın): ortadakı boz kvadratlar ətrafdakı xətlərlə EYNİ parlaqlıqda görünməlidir.",
            "Rənglər parlaq, amma 'yanmış' olmamalıdır. Dəri rəngi təbii qalmalıdır. Z / X ilə canlılığı dəyişin.",
            "Qaranlıq otaqda baxın: künclərdəki zəif işıq IPS ekranın təbii xüsusiyyətidir. Parlaqlığı azaltmaq onu azaldır."
        };

        public CalibrationForm(MainForm main)
        {
            _main = main;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = Screen.FromControl(main).Bounds;
            BackColor = Color.Black;
            DoubleBuffered = true;
            KeyPreview = true;
            Cursor = Cursors.Default;
            TopMost = true;
            ShowInTaskbar = false;
            MouseClick += (o, e) => { _page = (_page + (e.Button == MouseButtons.Right ? Titles.Length - 1 : 1)) % Titles.Length; Invalidate(); };
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Escape: Close(); return;
                case Keys.Right: case Keys.Space: case Keys.PageDown: _page = (_page + 1) % Titles.Length; break;
                case Keys.Left: case Keys.PageUp: _page = (_page + Titles.Length - 1) % Titles.Length; break;
                case Keys.W: _main.Nudge(0, 2, 0); break;
                case Keys.S: _main.Nudge(0, -2, 0); break;
                case Keys.A: _main.Nudge(0, 0, -1); break;
                case Keys.D: _main.Nudge(0, 0, 1); break;
                case Keys.Z: _main.Nudge(-1, 0, 0); break;
                case Keys.X: _main.Nudge(1, 0, 0); break;
                default: base.OnKeyDown(e); return;
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            g.Clear(Color.Black);
            var area = new Rectangle(r.X + 60, r.Y + 110, r.Width - 120, r.Height - 270);

            switch (_page)
            {
                case 0: Steps(g, area, 0, 1, 18, true); break;
                case 1: Steps(g, area, 237, 1, 18, false); break;
                case 2: Gray(g, area); break;
                case 3: GammaTest(g, area); break;
                case 4: ColorBars(g, area); break;
                case 5: break;
            }
            Overlay(g, r);
        }

        private static void Steps(Graphics g, Rectangle a, int start, int step, int count, bool darkLabels)
        {
            int cols = 6, rows = (count + cols - 1) / cols;
            int w = a.Width / cols, h = Math.Min(a.Height / rows, 220);
            using (var f = new Font("Segoe UI", 14f))
                for (int i = 0; i < count; i++)
                {
                    int v = Math.Min(255, start + i * step);
                    var cell = new Rectangle(a.X + (i % cols) * w + 8, a.Y + (i / cols) * h + 8, w - 16, h - 16);
                    using (var b = new SolidBrush(Color.FromArgb(v, v, v))) g.FillRectangle(b, cell);
                    using (var tb = new SolidBrush(darkLabels ? Color.FromArgb(90, 90, 90) : Color.FromArgb(60, 60, 60)))
                        g.DrawString(v.ToString(), f, tb, cell.X + 8, cell.Y + 6);
                }
        }

        private static void Gray(Graphics g, Rectangle a)
        {
            var top = new Rectangle(a.X, a.Y, a.Width, a.Height / 2 - 10);
            using (var lg = new LinearGradientBrush(top, Color.Black, Color.White, LinearGradientMode.Horizontal)) g.FillRectangle(lg, top);
            int steps = 32, w = a.Width / steps;
            for (int i = 0; i < steps; i++)
            {
                int v = i * 255 / (steps - 1);
                using (var b = new SolidBrush(Color.FromArgb(v, v, v)))
                    g.FillRectangle(b, a.X + i * w, a.Y + a.Height / 2 + 10, w, a.Height / 2 - 10);
            }
        }

        private static void GammaTest(Graphics g, Rectangle a)
        {
            // Alternating 0/255 lines average to 50 % luminance; a solid patch of 186 matches it at gamma 2.2.
            int[] patches = { 160, 173, 186, 199, 212 };
            int w = a.Width / patches.Length;
            using (var f = new Font("Segoe UI", 13f))
                for (int i = 0; i < patches.Length; i++)
                {
                    var cell = new Rectangle(a.X + i * w + 10, a.Y, w - 20, a.Height);
                    for (int y = cell.Top; y < cell.Bottom; y++)
                        using (var p = new Pen((y & 1) == 0 ? Color.White : Color.Black)) g.DrawLine(p, cell.Left, y, cell.Right, y);
                    var inner = new Rectangle(cell.X + cell.Width / 4, cell.Y + cell.Height / 4, cell.Width / 2, cell.Height / 2);
                    int v = patches[i];
                    using (var b = new SolidBrush(Color.FromArgb(v, v, v))) g.FillRectangle(b, inner);
                    string label = v == 186 ? "2.2 (ideal)" : v < 186 ? "qaranlıq" : "açıq";
                    g.DrawString(label, f, Brushes.Gray, cell.X, cell.Bottom + 6);
                }
        }

        private static void ColorBars(Graphics g, Rectangle a)
        {
            Color[] cols = { Color.Red, Color.FromArgb(0, 255, 0), Color.Blue, Color.Cyan, Color.Magenta, Color.Yellow };
            int h = a.Height / (cols.Length + 1);
            for (int i = 0; i < cols.Length; i++)
            {
                var band = new Rectangle(a.X, a.Y + i * h, a.Width, h - 6);
                using (var lg = new LinearGradientBrush(band, Color.Black, cols[i], LinearGradientMode.Horizontal)) g.FillRectangle(lg, band);
            }
            // skin tones
            Color[] skin = { Color.FromArgb(255, 224, 189), Color.FromArgb(234, 192, 134), Color.FromArgb(198, 134, 66), Color.FromArgb(141, 85, 36) };
            int sw = a.Width / skin.Length;
            for (int i = 0; i < skin.Length; i++)
                using (var b = new SolidBrush(skin[i])) g.FillRectangle(b, a.X + i * sw, a.Y + cols.Length * h, sw - 6, h - 6);
        }

        private void Overlay(Graphics g, Rectangle r)
        {
            using (var tf = new Font("Segoe UI Semibold", 16f))
            using (var sf = new Font("Segoe UI", 11f))
            using (var accent = new SolidBrush(MainForm.Accent))
            using (var muted = new SolidBrush(Color.FromArgb(150, 150, 160)))
            {
                g.DrawString(Titles[_page], tf, accent, 60, 30);
                g.DrawString(Tips[_page], sf, Brushes.Gainsboro, new RectangleF(60, 64, r.Width - 120, 44));
                g.DrawString(_main.Summary(), sf, accent, 60, r.Bottom - 100);
                g.DrawString("W/S qara dərinliyi   A/D temperatur   Z/X canlılıq   ←/→ növbəti test   Esc çıxış",
                    sf, muted, 60, r.Bottom - 70);
            }
        }
    }
}
