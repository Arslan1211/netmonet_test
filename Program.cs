using System;
using System.Threading;
using System.Windows.Forms;

namespace NetmonetInstaller
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(
                    "Необработанная ошибка интерфейса:\n" + e.Exception.Message,
                    "NetmonetInstaller — Ошибка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                MessageBox.Show(
                    "Критическая ошибка:\n" + (ex != null ? ex.Message : Convert.ToString(e.ExceptionObject)),
                    "NetmonetInstaller — Ошибка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            Application.Run(new MainForm());
        }
    }
}
