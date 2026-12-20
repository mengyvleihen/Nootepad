using System;
using System.IO;
using System.Windows.Forms;

namespace Nootepad
{
    internal static class Diag
    {
        private static readonly System.Diagnostics.Stopwatch Sw = System.Diagnostics.Stopwatch.StartNew();
        private static readonly string File = Environment.GetEnvironmentVariable("SC_DIAG");
        public static bool Enabled { get { return !string.IsNullOrEmpty(File); } }
        public static void Log(string msg)
        {
            if (string.IsNullOrEmpty(File)) return;
            try { System.IO.File.AppendAllText(File, Sw.ElapsedMilliseconds + "ms " + msg + "\r\n"); } catch { }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Diag.Log("Main start");
            if (args != null && args.Length >= 2 && args[0] == "--selftest")
            {
                Environment.ExitCode = SelfTests.Run(args[1]);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => ShowFatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                if (ex != null) ShowFatal(ex);
            };
            Diag.Log("MainForm ctor begin");
            try
            {
                Application.Run(new MainForm(args));
            }
            catch (Exception ex)
            {
                ShowFatal(ex);
            }
        }

        private static void ShowFatal(Exception ex)
        {
            try
            {
                string log = Environment.GetEnvironmentVariable("SC_CRASH_LOG");
                if (!string.IsNullOrEmpty(log) && ex != null) File.AppendAllText(log, ex.ToString() + "\n----\n");
            }
            catch { }
            try
            {
                string msg = "程序遇到一个意外错误：\n\n" + (ex == null ? "未知错误" : ex.Message) +
                             "\n\n如果问题持续出现，请尝试重启程序；您的文件不会被自动修改。";
                MessageBox.Show(msg, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }
}
