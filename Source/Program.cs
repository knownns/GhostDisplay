using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace GhostDisplay
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "GhostDisplayTuner_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Ghost Display artıq işləyir (saatın yanındakı ikona baxın).", "Ghost Display",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                bool startHidden = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
                var form = new MainForm(startHidden);
                if (args.Any(a => a.Equals("--calib", StringComparison.OrdinalIgnoreCase)))
                    form.Shown += (o, e) => form.BeginInvoke(new Action(form.OpenCalibration));
                Application.Run(form);
            }
        }
    }
}
