using System;
using System.Diagnostics;
using System.Threading;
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
            UiSettings.Load();

            // 诊断：设 TOAHEX_CRASH_LOG=文件 时把未处理异常写入文件（排查界面改造问题用）
            string crashLog = Environment.GetEnvironmentVariable("TOAHEX_CRASH_LOG");
            if (!string.IsNullOrEmpty(crashLog))
            {
                Application.ThreadException += (s, e) => { try { System.IO.File.AppendAllText(crashLog, "[ThreadException] " + e.Exception + "\r\n"); } catch { } };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => { try { System.IO.File.AppendAllText(crashLog, "[Unhandled] " + e.ExceptionObject + "\r\n"); } catch { } };
            }
            SplashForm splash = null;
            MainForm main = null;
            try
            {
                // 启动闪屏：先显示「图标 + TOAHEX / 正在启动…」，再在它后面完成主窗体构建，
                // 避免主窗口默认白底在布局/首帧绘制前抢先露出一瞬。
                try
                {
                    splash = new SplashForm();
                    splash.Show();
                    splash.Refresh();
                    Application.DoEvents();
                }
                catch { splash = null; }

                var splashClock = Stopwatch.StartNew();
                main = new MainForm();

                if (splash != null)
                {
                    // 闪屏最短展示约 450ms（主窗体构建本身已占用大部分时间，通常无需额外等待）
                    while (splashClock.ElapsedMilliseconds < 450)
                    {
                        Application.DoEvents();
                        Thread.Sleep(10);
                    }
                    // 主窗体先以透明态显示并完成首帧绘制，再切回不透明并关闭闪屏，避免切换时闪白/露空
                    try
                    {
                        main.Opacity = 0;
                        main.Show();
                        main.Refresh();
                        Application.DoEvents();
                        main.Opacity = 1;
                        main.Activate();
                        Application.DoEvents();
                    }
                    catch
                    {
                        try { main.Opacity = 1; } catch { }
                    }
                    try { splash.Close(); splash.Dispose(); } catch { }
                    splash = null;
                }

                Application.Run(main);
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(crashLog))
                {
                    try { System.IO.File.AppendAllText(crashLog, "[Main] " + ex + "\r\n"); } catch { }
                }
                throw;
            }
            finally
            {
                if (splash != null)
                {
                    try { splash.Close(); splash.Dispose(); } catch { }
                }
            }
        }
    }
}
