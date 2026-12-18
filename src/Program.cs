using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace FPingerSharp
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                string result;
                try
                {
                    result = SelfTest.Run(AppDomain.CurrentDomain.BaseDirectory);
                    Environment.ExitCode = 0;
                }
                catch (Exception ex)
                {
                    result = "SELFTEST FAILED\r\n" + ex;
                    Environment.ExitCode = 1;
                }
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest-result.txt"), result, Encoding.UTF8); } catch { }
                return;
            }

            bool uiSmoke = args.Length > 0 && string.Equals(args[0], "--ui-smoke", StringComparison.OrdinalIgnoreCase);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.txt"), e.Exception.ToString(), Encoding.UTF8); } catch { }
                if (!uiSmoke) MessageBox.Show("程序发生未处理错误：\r\n" + e.Exception.Message, "FPingerSharp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            string initialMap = args.Length > 0 && !uiSmoke ? args[0] : null;
            if (!string.IsNullOrWhiteSpace(initialMap) && !Path.HasExtension(initialMap) && File.Exists(initialMap + ".map")) initialMap += ".map";
            try
            {
                MainForm form = new MainForm(initialMap);
                if (uiSmoke)
                {
                    System.Windows.Forms.Timer closer = new System.Windows.Forms.Timer();
                    closer.Interval = 6000;
                    closer.Tick += delegate
                    {
                        closer.Stop();
                        try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui-smoke-result.txt"), "UI SMOKE OK" + Environment.NewLine, Encoding.UTF8); } catch { }
                        form.Close();
                    };
                    closer.Start();
                }
                Application.Run(form);
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup-error.txt"), ex.ToString(), Encoding.UTF8); } catch { }
                Environment.ExitCode = 1;
                if (!uiSmoke) MessageBox.Show("程序启动失败：\r\n" + ex.Message, "FPingerSharp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
