using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HadoPrint
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            AutoUpdater.EnableTls12();
            AutoUpdater.CleanupTempArtifacts();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool startTray = false;
            string initialFile = null;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "/tray", StringComparison.OrdinalIgnoreCase))
                    {
                        startTray = true;
                    }
                    else if (!a.StartsWith("-") && File.Exists(a))
                    {
                        initialFile = Path.GetFullPath(a);
                    }
                }
            }

            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Đã xảy ra lỗi: " + e.Exception.Message, "Hado Print", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            ConfigStore store = new ConfigStore();
            AppConfig config = store.LoadConfig();
            if (startTray) config.StartMinimized = true;

            MainForm form = new MainForm(store, config, initialFile);
            Application.Run(form);
        }
    }
}
