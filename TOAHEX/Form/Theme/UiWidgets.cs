using System;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>圆角提示条（信息图标 + 自动换行文本）。</summary>
    public class UiNote : Control
    {
        public Color BoxBack = Ui.Hex("#F8F6F0");
        public Color BoxText = Ui.Hex("#74817B");
        public bool UseDashed;
        public Color DashedColor = Ui.Hex("#DCD5C5");

        public UiNote()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Font = Ui.Font(11f);
            ForeColor = BoxText;
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        /// <summary>
        /// 按给定宽度计算完整显示 <see cref="Text"/> 所需的最小高度。
        /// 与 OnPaint 使用相同的字号/内边距/折行标志，供布局按当前语言文字动态分配高度，避免长提示被裁掉最后一行。
        /// </summary>
        public int PreferredHeight(int width)
        {
            if (UseDashed || width <= 4) return 0;
            string t = Text ?? "";
            int tightH = NoteContentHeight(t, width, true);
            if (tightH < Ui.S(46)) return tightH;
            return Math.Max(Ui.S(46), NoteContentHeight(t, width, false));
        }

        private int NoteContentHeight(string text, int width, bool tight)
        {
            float top = tight ? Ui.SF(6) : Ui.SF(8);
            float ix = tight ? Ui.SF(10) : Ui.SF(12);
            var nf = tight ? Ui.Font(10f) : (Font ?? Ui.Font(11f));
            // 与 OnPaint 的 tr（x=ix+20, width=Width-ix-24）取整后同一宽度量折行高度
            int tw = Math.Max(20, (int)Math.Round(width - ix - Ui.SF(24)));
            int th = string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, nf, new Size(tw, int.MaxValue),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Height;
            // +2px 余量：覆盖取整与字形下伸部差异，避免最后一行贴边被裁
            return (int)Math.Ceiling(top + th + Ui.SF(4)) + 2;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            if (UseDashed)
            {
                using (var pen = new Pen(DashedColor, 1.5f) { DashPattern = new float[] { 2.4f, 2.2f } })
                    g.DrawPath(pen, Ui.Round(r, Ui.SF(12)));
                return;
            }
            Ui.FillRound(g, new RectangleF(0, 0, Width, Height), Ui.SF(10), BoxBack);
            bool tight = Height < Ui.S(46);
            float top = tight ? Ui.SF(6) : Ui.SF(8);
            float ix = tight ? Ui.SF(10) : Ui.SF(12);
            UiIcon.Draw(g, "info", new RectangleF(ix, top + Ui.SF(1), Ui.SF(13), Ui.SF(13)), Ui.Hex("#97A39B"), 1.8f);
            var tr = new RectangleF(ix + Ui.SF(20), top, Width - ix - Ui.SF(24), Height - top - Ui.SF(4));
            var nf = tight ? Ui.Font(10f) : Font;
            TextRenderer.DrawText(g, Text ?? "", nf, Rectangle.Round(tr), ForeColor,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>队伍汇总虚线格（「队伍 6 / 6」）。</summary>
    public class UiRosterInfoTile : Control
    {
        public string Title = "队伍 6 / 6";
        public string Sub = "在队 6 人 · 未入队 1 人";

        public UiRosterInfoTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void SetText(string title, string sub) { Title = title ?? ""; Sub = sub ?? ""; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.75f, 0.75f, Width - 1.5f, Height - 4f);
            using (var path = Ui.Round(r, Ui.SF(12)))
            using (var pen = new Pen(Ui.Hex("#DCD5C5"), 1.5f) { DashPattern = new float[] { 2.6f, 2.2f } })
                g.DrawPath(pen, path);
            var tf = Ui.Font(12.5f, true);
            var sf = Ui.Font(10.5f, false);
            float h = Ui.SF(16) + Ui.SF(6) + Ui.SF(13);
            float y0 = (r.Height - h) / 2f;
            Ui.DrawTextEllipsis(g, Title, tf, Ui.Hex("#33423B"), new RectangleF(Ui.SF(12), y0, Width - Ui.SF(22), Ui.SF(16)), Ui.LeftMid);
            Ui.DrawTextEllipsis(g, Sub, sf, Ui.Faint2, new RectangleF(Ui.SF(12), y0 + Ui.SF(22), Width - Ui.SF(22), Ui.SF(14)), Ui.LeftMid);
        }
    }

    /// <summary>可编辑数值磁贴（全局页「可编辑数据」）：纯绘制数值 + 铅笔提示，双击由页面共享的
    /// 单一编辑器修改；或承载 UiSelect（难度）。不再内嵌原生 NumericUpDown，
    /// 避免高 DPI 下白/灰底色不统一、原生控件边角伪影和鼠标跨条目移动时的悬停闪烁。</summary>
    public class UiValueTile : Control
    {
        public string Caption = "";
        public UiNumberBox Number;   // 仅作数据模型（隐藏、不入控件树），值变化时驱动本磁贴重绘
        public UiSelect SelectCtl;
        public bool DrawPencil = true;
        public bool Editing;
        /// <summary>双击数值区域请求开始编辑（由页面统一处理，全局共用一个编辑器）。</summary>
        public event EventHandler EditRequested;

        public UiValueTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void AttachNumber(UiNumberBox num)
        {
            Number = num;
            // 数字框只当数据模型：不进可见控件树，彻底避免原生绘制的底色/伪影问题
            num.Visible = false;
            num.TabStop = false;
            num.ValueChanged += (s, e) => { if (!Editing) Invalidate(); };
        }

        public void AttachSelect(UiSelect sel)
        {
            SelectCtl = sel;
            DrawPencil = false;
            sel.DrawFrame = false;
            sel.BackColor = Ui.Card2;
            sel.FontPx = 15.5f;
            sel.BoldFont = true;
            Controls.Add(sel);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            if (Number != null && SelectCtl == null && EditRequested != null)
                EditRequested(this, EventArgs.Empty);
        }

        public string DisplayText
        {
            get
            {
                if (Number == null) return "";
                try { return Number.Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture); }
                catch { return ""; }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            bool en = Enabled && (Number == null || Number.Enabled);
            bool focused = Editing || (SelectCtl != null && SelectCtl.Focused);
            // 静止态统一底色，不做悬停换色 → 相邻条目间移动不闪烁、无白/灰不一致
            Ui.FillRound(g, r, Ui.SF(12), Editing ? Color.White : Ui.Card2);
            Ui.DrawRound(g, r, Ui.SF(12), focused ? Ui.Hex("#1B352C") : Ui.Line3, focused ? 1.5f : 1f);
            Ui.DrawTextEllipsis(g, Caption, Ui.Font(11f, true), Ui.Faint,
                new RectangleF(Ui.SF(12), Ui.SF(11), Width - Ui.SF(24), Ui.SF(15)), Ui.LeftMid);
            if (Number != null && !Editing)
            {
                Ui.DrawTextEllipsis(g, DisplayText, Ui.Font(20f, true, true), en ? Ui.Ink : Ui.DisabledText,
                    new RectangleF(Ui.SF(12), Ui.SF(32), Width - Ui.SF(44), Math.Max(Ui.SF(20), Height - Ui.SF(36))), Ui.LeftMid);
            }
            if (DrawPencil && SelectCtl == null)
                UiIcon.Draw(g, "pencil", new RectangleF(Width - Ui.SF(27), Height - Ui.SF(41), Ui.SF(14), Ui.SF(17)), Ui.Hex("#A0ABA4"), 2f);
        }
    }

    /// <summary>标题 + 细线 + 右侧说明（卡片区块标题行）；用普通 Label 拼装，这里仅提供计算辅助。</summary>
    internal static class UiMetrics
    {
        public static int TitleRowHeight { get { return Ui.S(18); } }
    }

    /// <summary>星级评分（矢量星星，横向排列）：替代 ⭐ emoji 文本（会渲染成碎片并换行堆叠）。</summary>
    public class UiStarRating : Control
    {
        private int _count;
        public int Count
        {
            get { return _count; }
            set
            {
                int v = Math.Max(0, Math.Min(Max, value));
                if (_count == v) return;
                _count = v;
                Invalidate();
            }
        }
        public int Max = 3;
        public Color StarColor = Ui.Gold;
        public Color EmptyColor = Ui.Hex("#E4DED0");

        public UiStarRating()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int n = Math.Max(1, Max);
            float size = Math.Min(Height - Ui.SF(4), Width / (float)n - Ui.SF(2));
            if (size <= 0) return;
            float gap = (Width - size * n) / (n + 1);
            for (int i = 0; i < n; i++)
            {
                var r = new RectangleF(gap + i * (size + gap), (Height - size) / 2f, size, size);
                UiIcon.DrawFilled(g, "star", r, i < _count ? StarColor : EmptyColor);
            }
        }
    }

    /// <summary>拖动存档文件到窗口时的全屏放置遮罩：深松绿渐变底 + 四周圆角虚线框 + 中央拖入图标与提示。</summary>
    public class UiDropOverlay : Control
    {
        public string Title = "";
        public string Sub = "";
        public string FileName = "";

        // 模糊后的背景（1/4 分辨率，绘制时双线性放大铺满）
        private Bitmap _backdrop;

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        public UiDropOverlay()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Pine950;
        }

        public void SetTexts(string title, string sub, string fileName)
        {
            Title = title ?? ""; Sub = sub ?? ""; FileName = fileName ?? "";
            Invalidate();
        }

        /// <summary>抓取窗体客户区并做高斯近似模糊（缩小 + 3 次盒式模糊），作为半透明毛玻璃底。
        /// 只在遮罩隐藏时调用。</summary>
        public void CaptureBackdrop(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                int w = form.ClientSize.Width, h = form.ClientSize.Height;
                if (w < 8 || h < 8) return;
                using (var shot = CaptureClient(form, w, h))
                {
                    if (shot == null) return;
                    var blurred = BlurDownscaled(shot, 4, 4, 3);
                    if (blurred == null) return;
                    if (_backdrop != null) { try { _backdrop.Dispose(); } catch { } }
                    _backdrop = blurred;
                }
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _backdrop != null) { try { _backdrop.Dispose(); } catch { } _backdrop = null; }
            base.Dispose(disposing);
        }

        private static bool IsMostlyBlank(Bitmap bmp)
        {
            try
            {
                int dark = 0, total = 0;
                for (int y = 3; y < bmp.Height; y += 11)
                {
                    for (int x = 3; x < bmp.Width; x += 11)
                    {
                        Color c = bmp.GetPixel(x, y);
                        total++;
                        if (c.R + c.G + c.B < 27) dark++;
                    }
                }
                return total == 0 || dark > total * 0.92;
            }
            catch { return true; }
        }

        /// <summary>抓取窗体客户区像素：优先 PrintWindow(整窗) 裁客户区，失败退回 DrawToBitmap。</summary>
        private static Bitmap CaptureClient(Form form, int w, int h)
        {
            try
            {
                Size ws = form.Size;
                if (ws.Width >= w && ws.Height >= h)
                {
                    using (var full = new Bitmap(ws.Width, ws.Height, PixelFormat.Format32bppArgb))
                    {
                        bool ok;
                        using (var g = Graphics.FromImage(full))
                        {
                            IntPtr hdc = g.GetHdc();
                            try { ok = PrintWindow(form.Handle, hdc, 2); }
                            finally { g.ReleaseHdc(hdc); }
                        }
                        if (ok && !IsMostlyBlank(full))
                        {
                            Point co = form.PointToScreen(Point.Empty);
                            int ox = co.X - form.Left, oy = co.Y - form.Top;
                            if (ox < 0 || oy < 0 || ox + w > ws.Width || oy + h > ws.Height) { ox = 0; oy = 0; }
                            var client = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                            using (var g = Graphics.FromImage(client))
                                g.DrawImage(full, new Rectangle(0, 0, w, h), new Rectangle(ox, oy, w, h), GraphicsUnit.Pixel);
                            return client;
                        }
                    }
                }
            }
            catch { }
            try
            {
                var client = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                form.DrawToBitmap(client, new Rectangle(0, 0, w, h));
                if (!IsMostlyBlank(client)) return client;
                client.Dispose();
            }
            catch { }
            return null;
        }

        /// <summary>缩小 factor 倍后做 passes 次盒式模糊（近似高斯），返回不透明位图。</summary>
        private static Bitmap BlurDownscaled(Bitmap src, int factor, int radius, int passes)
        {
            int sw = src.Width, sh = src.Height;
            int w = Math.Max(4, sw / factor), h = Math.Max(4, sh / factor);
            using (var small = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(small))
                {
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(src, new Rectangle(0, 0, w, h), new Rectangle(0, 0, sw, sh), GraphicsUnit.Pixel);
                }
                var rect = new Rectangle(0, 0, w, h);
                var data = small.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                int[] px = new int[w * h];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                small.UnlockBits(data);
                // 强制不透明（PrintWindow 的 alpha 可能为 0）
                for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000);
                for (int p = 0; p < passes; p++) BoxBlur(px, w, h, radius);
                var outp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var od = outp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(px, 0, od.Scan0, px.Length);
                outp.UnlockBits(od);
                return outp;
            }
        }

        private static void BoxBlur(int[] px, int w, int h, int r)
        {
            int[] tmp = new int[px.Length];
            int cnt = r * 2 + 1;
            // 横向
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                int a = 0, rr = 0, gg = 0, bb = 0;
                for (int x = -r; x <= r; x++)
                {
                    int c = px[row + Clamp(x, 0, w - 1)];
                    a += (c >> 24) & 0xFF; rr += (c >> 16) & 0xFF; gg += (c >> 8) & 0xFF; bb += c & 0xFF;
                }
                for (int x = 0; x < w; x++)
                {
                    tmp[row + x] = ((a / cnt) << 24) | ((rr / cnt) << 16) | ((gg / cnt) << 8) | (bb / cnt);
                    int co = px[row + Clamp(x - r, 0, w - 1)];
                    int ci = px[row + Clamp(x + r + 1, 0, w - 1)];
                    a += ((ci >> 24) & 0xFF) - ((co >> 24) & 0xFF);
                    rr += ((ci >> 16) & 0xFF) - ((co >> 16) & 0xFF);
                    gg += ((ci >> 8) & 0xFF) - ((co >> 8) & 0xFF);
                    bb += (ci & 0xFF) - (co & 0xFF);
                }
            }
            // 纵向
            for (int x = 0; x < w; x++)
            {
                int a = 0, rr = 0, gg = 0, bb = 0;
                for (int y = -r; y <= r; y++)
                {
                    int c = tmp[Clamp(y, 0, h - 1) * w + x];
                    a += (c >> 24) & 0xFF; rr += (c >> 16) & 0xFF; gg += (c >> 8) & 0xFF; bb += c & 0xFF;
                }
                for (int y = 0; y < h; y++)
                {
                    px[y * w + x] = ((a / cnt) << 24) | ((rr / cnt) << 16) | ((gg / cnt) << 8) | (bb / cnt);
                    int co = tmp[Clamp(y - r, 0, h - 1) * w + x];
                    int ci = tmp[Clamp(y + r + 1, 0, h - 1) * w + x];
                    a += ((ci >> 24) & 0xFF) - ((co >> 24) & 0xFF);
                    rr += ((ci >> 16) & 0xFF) - ((co >> 16) & 0xFF);
                    gg += ((ci >> 8) & 0xFF) - ((co >> 8) & 0xFF);
                    bb += (ci & 0xFF) - (co & 0xFF);
                }
            }
        }

        private static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            if (_backdrop != null)
            {
                // 半透明毛玻璃：底层界面高斯模糊 + 一层半透明深松绿玻璃罩
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int over = Ui.S(2);
                g.DrawImage(_backdrop, new Rectangle(-over, -over, Width + over * 2, Height + over * 2));
                Ui.FillRect(g, new RectangleF(0, 0, Width, Height), Color.FromArgb(136, 10, 28, 23));
            }
            else
            {
                // 兜底（抓取失败时）：原深松绿渐变底
                using (var bg = new LinearGradientBrush(new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                           Ui.Hex("#0A1D18"), Ui.Hex("#14382C"), 125f))
                    g.FillRectangle(bg, ClientRectangle);
            }

            // 四周圆角虚线框
            float m = Ui.SF(26);
            var box = new RectangleF(m, m, Width - m * 2, Height - m * 2);
            if (box.Width > 0 && box.Height > 0)
            {
                using (var path = Ui.Round(box, Ui.SF(22)))
                using (var pen = new Pen(Color.FromArgb(232, Ui.Mint.R, Ui.Mint.G, Ui.Mint.B), Ui.SF(2.4f)))
                {
                    pen.DashPattern = new float[] { 4.2f, 3.2f };
                    pen.DashCap = DashCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }
                // 内层柔光描边
                using (var path = Ui.Round(RectangleF.Inflate(box, -Ui.SF(7), -Ui.SF(7)), Ui.SF(17)))
                using (var pen = new Pen(Color.FromArgb(36, 255, 255, 255), Ui.SF(1.2f)))
                    g.DrawPath(pen, path);
            }

            float cx = Width / 2f, cy = Height / 2f;
            float badgeR = Ui.SF(58);
            float badgeCy = cy - Ui.SF(86);
            var badge = new RectangleF(cx - badgeR, badgeCy - badgeR, badgeR * 2, badgeR * 2);
            // 外圈虚线环
            using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), Ui.SF(1.8f)))
            {
                pen.DashPattern = new float[] { 2.6f, 3.6f };
                pen.DashCap = DashCap.Round;
                g.DrawEllipse(pen, RectangleF.Inflate(badge, Ui.SF(15), Ui.SF(15)));
            }
            // 圆形徽标 + 拖入图标
            Ui.FillEllipse(g, badge, Ui.Mint);
            using (var ring = new Pen(Ui.Alpha(Color.White, 110), Ui.SF(2f)))
                g.DrawEllipse(ring, RectangleF.Inflate(badge, -Ui.SF(5), -Ui.SF(5)));
            float isz = badgeR * 1.02f;
            UiIcon.Draw(g, "drop", new RectangleF(cx - isz / 2f, badgeCy - isz / 2f, isz, isz), Ui.Pine800, 2.2f);

            // 主标题 / 副标题
            var tf = Ui.Font(22f, true);
            Ui.DrawText(g, Title, tf, Ui.Hex("#FFFFFF"), new RectangleF(0, cy + Ui.SF(2), Width, Ui.SF(34)), Ui.CenterMid);
            var sf = Ui.Font(12.5f, false);
            Ui.DrawText(g, Sub, sf, Ui.Hex("#DCEBE3"), new RectangleF(0, cy + Ui.SF(42), Width, Ui.SF(22)), Ui.CenterMid);

            // 文件名 chip
            if (!string.IsNullOrEmpty(FileName))
            {
                var ff = Ui.Font(13f, true);
                float tw = Ui.TextWidth(FileName, ff) + Ui.SF(36);
                float maxW = Math.Max(Ui.SF(120), Width - m * 2 - Ui.SF(40));
                if (tw > maxW) tw = maxW;
                var chip = new RectangleF(cx - tw / 2f, cy + Ui.SF(82), tw, Ui.SF(32));
                Ui.FillRound(g, chip, Ui.SF(16), Color.FromArgb(64, 255, 255, 255));
                using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), Ui.SF(1.2f)))
                    g.DrawPath(pen, Ui.Round(RectangleF.Inflate(chip, -0.6f, -0.6f), Ui.SF(16)));
                Ui.DrawTextEllipsis(g, FileName, ff, Color.White,
                    new RectangleF(chip.X + Ui.SF(16), chip.Y, chip.Width - Ui.SF(32), chip.Height), Ui.CenterMid);
            }
        }
    }
}
