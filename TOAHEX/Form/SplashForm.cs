using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 启动闪屏（仿 PKHeX）：左侧应用图标 + 右侧「TOAHEX / 正在启动…」。
    /// 无边框、居中、不进任务栏；主窗口完成构建与首帧绘制后由 Program 立即关闭，
    /// 只在启动耗时期间展示（最短约 450ms），不额外拖慢启动。
    /// </summary>
    internal sealed class SplashForm : Form
    {
        private readonly Bitmap _icon;
        private readonly Font _titleFont, _statusFont, _subFont;
        private readonly string _status;

        public SplashForm()
        {
            switch (LanguageConfig.Current)
            {
                case Language.EN: _status = "Starting up…"; break;
                case Language.JP: _status = "起動中…"; break;
                default: _status = "正在启动…"; break;
            }
            _titleFont = Ui.Font(23f, true, true);
            _statusFont = Ui.Font(13f, false);
            _subFont = Ui.Font(9.5f, false, true);

            int w = Ui.S(360), h = Ui.S(128);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.White;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(w, h);
            var wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + (wa.Width - w) / 2, wa.Y + (wa.Height - h) / 2);
            Text = "TOAHEX";

            try
            {
                var appIcon = MainForm.GetAppIcon();
                if (appIcon != null)
                {
                    int isz = Ui.S(60);
                    using (var sized = new Icon(appIcon, new Size(isz, isz)))
                        _icon = sized.ToBitmap();
                }
            }
            catch { }

            try
            {
                using (var path = Ui.Round(new RectangleF(0, 0, w, h), Ui.SF(8)))
                    Region = new Region(path);
            }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            using (var pen = new Pen(Ui.InputBorder, Math.Max(1f, Ui.SF(1))))
            using (var path = Ui.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Ui.SF(8)))
                g.DrawPath(pen, path);

            int padX = Ui.S(24);
            int iconSize = Ui.S(60);
            if (_icon != null)
            {
                int ix = padX;
                int iy = (Height - iconSize) / 2;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(_icon, new Rectangle(ix, iy, iconSize, iconSize));
            }

            int tx = padX + iconSize + Ui.S(18);
            int trw = Math.Max(10, Width - tx - Ui.S(18));
            int ty = Ui.S(31);
            Ui.DrawText(g, "TOAHEX", _titleFont, Ui.Ink, new RectangleF(tx, ty, trw, Ui.S(32)), Ui.LeftMid);
            Ui.DrawText(g, _status, _statusFont, Ui.Accent, new RectangleF(tx, ty + Ui.S(32), trw, Ui.S(22)), Ui.LeftMid);
            Ui.DrawText(g, "Tales of the Abyss Save Editor", _subFont, Ui.Faint, new RectangleF(tx, ty + Ui.S(54), trw, Ui.S(14)), Ui.LeftMid);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { if (_icon != null) _icon.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
