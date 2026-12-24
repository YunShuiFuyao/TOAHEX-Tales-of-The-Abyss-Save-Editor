using System;
using System.Windows.Forms;

namespace TOAHEX
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 设计令牌缩放需在创建任何界面控件之前确定（字体大小按 Scale 生成）
            Ui.InitDpi();

            // 语言词典：Dictory/ 下的 zh-CN.txt / ja-JP.txt / en-US.txt
            Lang.Load();
            Lang.LoadPreference();

            // 诊断：设 TOAHEX_CRASH_LOG=文件 时把未处理异常写入文件（排查界面改造问题用）
            string crashLog = Environment.GetEnvironmentVariable("TOAHEX_CRASH_LOG");
            if (!string.IsNullOrEmpty(crashLog))
            {
                Application.ThreadException += (s, e) => { try { System.IO.File.AppendAllText(crashLog, "[ThreadException] " + e.Exception + "\r\n"); } catch { } };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => { try { System.IO.File.AppendAllText(crashLog, "[Unhandled] " + e.ExceptionObject + "\r\n"); } catch { } };
            }
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(crashLog))
                {
                    try { System.IO.File.AppendAllText(crashLog, "[Main] " + ex + "\r\n"); } catch { }
                }
                throw;
            }
        }
    }
}
