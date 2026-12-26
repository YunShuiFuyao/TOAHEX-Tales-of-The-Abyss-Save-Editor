using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>顶栏（62px）：渐变底 + 左上角品牌 Logo 图片 + 存档徽标；导航与按钮作为子控件。</summary>
    public class UiTopBar : Panel
    {
        /// <summary>左上角品牌 Logo（透明底 PNG，由 MainForm 从嵌入资源加载）。</summary>
        public Image BrandLogo;
        public string ChipText = "";
        public int ChipState = 0; // 0 未载入 1 正常 2 未保存
        public Rectangle ChipRect = Rectangle.Empty;
        public bool CompactMode;   // 窄窗口：隐藏品牌 Logo，给导航/操作让出宽度
        public const float LogoHeight = 48f;

        public UiTopBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.TopMid;
        }

        public void SetChip(string text, int state)
        {
            ChipText = text ?? ""; ChipState = state; Invalidate();
        }

        /// <summary>在顶栏坐标系下的指定矩形内绘制与顶栏完全连续的渐变（子控件在自身 OnPaint 中调用，不改变变换）。</summary>
        public void PaintGradientRect(Graphics g, Rectangle targetInBar)
        {
            if (targetInBar.Width <= 0 || targetInBar.Height <= 0) return;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Ui.TopStart, Ui.TopEnd, 0f))
            {
                var blend = new ColorBlend(3);
                blend.Colors = new[] { Ui.TopStart, Ui.TopMid, Ui.TopEnd };
                blend.Positions = new[] { 0f, 0.46f, 1f };
                b.InterpolationColors = blend;
                g.FillRectangle(b, targetInBar);
            }
        }

        /// <summary>子控件（按钮/导航条）在自身 OnPaint 中补画顶栏渐变：刷子矩形用「负的子控件偏移」换算到子控件坐标，
        /// 保证与顶栏本体渐变逐像素对齐（子控件 Graphics 的原点是自身左上角）。</summary>
        public void PaintGradientForChild(Graphics g, Rectangle childRect, int childLeft, int childTop)
        {
            if (childRect.Width <= 0 || childRect.Height <= 0) return;
            var barRect = new Rectangle(-childLeft, -childTop, Math.Max(1, Width), Math.Max(1, Height));
            using (var b = new LinearGradientBrush(barRect, Ui.TopStart, Ui.TopEnd, 0f))
            {
                var blend = new ColorBlend(3);
                blend.Colors = new[] { Ui.TopStart, Ui.TopMid, Ui.TopEnd };
                blend.Positions = new[] { 0f, 0.46f, 1f };
                b.InterpolationColors = blend;
                g.FillRectangle(b, childRect);
            }
        }

        /// <summary>Logo 在顶栏中占据的宽度（用于导航起始位置计算）。</summary>
        public int LogoDisplayWidth
        {
            get
            {
                float h = Ui.SF(LogoHeight);
                if (BrandLogo != null && BrandLogo.Height > 0)
                    return (int)Math.Ceiling(h * BrandLogo.Width / BrandLogo.Height);
                return Ui.S(48);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PaintGradientRect(g, new Rectangle(0, 0, Width, Height));
            Ui.HLine(g, 0, Width, 0.5f, Color.FromArgb(14, 255, 255, 255));
            Ui.HLine(g, 0, Width, Height - 1, Color.FromArgb(140, 5, 15, 11));

            // 左上角 Logo（只显示图片，不配文字）。高度按 48px 设计，宽随比例；窄窗口隐藏以腾出导航与按钮空间。
            float lh = Ui.SF(LogoHeight), lw;
            if (!CompactMode)
            {
                if (BrandLogo != null && BrandLogo.Width > 0 && BrandLogo.Height > 0)
                {
                    lw = lh * BrandLogo.Width / BrandLogo.Height;
                    float maxW = Ui.SF(150f);
                    if (lw > maxW) { lw = maxW; lh = lw * BrandLogo.Height / BrandLogo.Width; }
                    var lr = new RectangleF(Ui.SF(14f), (Height - lh) / 2f, lw, lh);
                    var oldMode = g.InterpolationMode; var oldPix = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(BrandLogo, lr);
                    g.InterpolationMode = oldMode; g.PixelOffsetMode = oldPix;
                }
                else
                {
                    DrawEmblem(g, new RectangleF(Ui.SF(14), (Height - Ui.SF(40)) / 2f, Ui.SF(40), Ui.SF(40)));
                }
            }

            // 存档徽标
            if (!string.IsNullOrEmpty(ChipText) && ChipRect.Width > 0)
            {
                var r = new RectangleF(ChipRect.X, ChipRect.Y, ChipRect.Width, ChipRect.Height);
                Ui.FillRound(g, r, r.Height / 2f, Color.FromArgb(20, 255, 255, 255));
                Ui.DrawRound(g, r, r.Height / 2f, Color.FromArgb(26, 255, 255, 255), 1f);
                Color dot = ChipState == 1 ? Ui.LoadDot : ChipState == 2 ? Ui.LoadDotDirty : Ui.LoadDotNone;
                float d = Ui.SF(7);
                Ui.FillEllipse(g, new RectangleF(r.X + Ui.SF(12), r.Y + (r.Height - d) / 2f, d, d), dot);
                if (ChipState == 1) Ui.FillEllipse(g, new RectangleF(r.X + Ui.SF(9), r.Y + (r.Height - Ui.SF(13)) / 2f, Ui.SF(13), Ui.SF(13)), Color.FromArgb(28, 79, 214, 155));
                Ui.DrawTextEllipsis(g, ChipText, Ui.Font(11.5f, true), Ui.LoadChipText, new RectangleF(r.X + Ui.SF(26), r.Y, r.Width - Ui.SF(36), r.Height), Ui.LeftMid);
            }
        }

        public static void DrawEmblem(Graphics g, RectangleF rect)
        {
            var st = g.Save();
            g.TranslateTransform(rect.X, rect.Y);
            g.ScaleTransform(rect.Width / 44f, rect.Height / 44f);

            // 圆底渐变
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(1.7f, 1.7f, 40.6f, 40.6f);
                using (var b = new LinearGradientBrush(new PointF(6, 6), new PointF(38, 38), Ui.Hex("#2C8067"), Ui.Hex("#0B2820")))
                {
                    var blend = new ColorBlend(3);
                    blend.Colors = new[] { Ui.Hex("#2C8067"), Ui.Hex("#17493A"), Ui.Hex("#0B2820") };
                    blend.Positions = new[] { 0f, 0.52f, 1f };
                    b.InterpolationColors = blend;
                    g.FillPath(b, gp);
                }
                using (var pen = new Pen(Ui.Hex("#F2ECDD"), 1.8f)) g.DrawPath(pen, gp);
            }
            // 四芒星（第七音素）
            using (var star = new GraphicsPath())
            {
                star.StartFigure();
                star.AddBezier(22f, 7.6f, 22.7f, 12.5f, 24.6f, 14.6f, 29.2f, 15.8f);
                star.AddBezier(29.2f, 15.8f, 24.6f, 17f, 22.7f, 19.1f, 22f, 24f);
                star.AddBezier(22f, 24f, 21.3f, 19.1f, 19.4f, 17f, 14.8f, 15.8f);
                star.AddBezier(14.8f, 15.8f, 19.4f, 14.6f, 21.3f, 12.5f, 22f, 7.6f);
                star.CloseFigure();
                using (var b = new LinearGradientBrush(new PointF(22, 7), new PointF(22, 24), Ui.Hex("#F8DD95"), Ui.Hex("#DFA93F")))
                    g.FillPath(b, star);
            }
            using (var b = new SolidBrush(Ui.Hex("#EFCE7C")))
            {
                g.FillEllipse(b, 32.6f - 1.05f, 11.6f - 1.05f, 2.1f, 2.1f);
                g.FillEllipse(b, 11.6f - 0.85f, 12.4f - 0.85f, 1.7f, 1.7f);
            }
            // 三道音谱波纹
            DrawRoundStroke(g, 12.2f, 28.9f, 16.6f, 25.4f, 22f, 26.1f, 27.4f, 25.4f, 31.8f, 28.9f, Ui.Hex("#F4F0E3"), 2f, 1f);
            using (var pen = new Pen(Ui.Hex("#A6DAC5"), 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, 14.5f, 32.6f, 17.9f, 30.1f, 26.1f, 30.1f, 29.5f, 32.6f);
            using (var pen = new Pen(Ui.Hex("#69BCA1"), 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, 17.3f, 36f, 19.5f, 34.5f, 24.5f, 34.5f, 26.7f, 36f);
            g.Restore(st);
        }

        private static void DrawRoundStroke(Graphics g, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4, Color c, float w, float split)
        {
            // 近似 mock 中 "M x0 y0 C x1 y1, x2 y2, x3 y3" 的对称弧（x1..x3 为控制点，x2/y2 无需使用）
            using (var pen = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, x0, y0, x1, y1, x3 - (x2 - x0) * 0f - (x3 - x1), y1, x4, y4);
        }
    }

    /// <summary>顶栏药丸导航：绑定 TabControl（读 TabPage.Tag 作短标签），双向同步。</summary>
    public class UiNavStrip : Control
    {
        private TabControl _tab;
        private readonly List<RectangleF> _pills = new List<RectangleF>();
        private readonly List<TabPage> _pages = new List<TabPage>();
        private int _hover = -1;
        public int PillPad = 15;
        /// <summary>窄窗口模式：不画全部药丸，改为「‹ 当前页 n/N ›」单页翻页导航，点击左右箭头切换页签。</summary>
        public bool CompactMode;
        /// <summary>页签增删时触发（TOASYS 载入/切回主档会换页签），宿主据此重算导航条宽度与顶栏布局。</summary>
        public event EventHandler PagesChanged;
        /// <summary>用户点击导航药丸、即将切换页签前触发（宿主可在切换前抓取旧页面画面用于过渡动画）。</summary>
        public event EventHandler PageSelecting;

        public void SetPillPad(int pad)
        {
            if (PillPad == pad) return;
            PillPad = pad;
            Invalidate();
        }

        public UiNavStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.TopMid;
            Cursor = Cursors.Hand;
        }

        public void Bind(TabControl tab)
        {
            if (_tab != null)
            {
                _tab.SelectedIndexChanged -= OnTabChanged;
                _tab.ControlAdded -= OnPagesChanged;
                _tab.ControlRemoved -= OnPagesChanged;
                _tab.EnabledChanged -= OnTabChanged;
            }
            _tab = tab;
            if (_tab != null)
            {
                _tab.SelectedIndexChanged += OnTabChanged;
                _tab.ControlAdded += OnPagesChanged;
                _tab.ControlRemoved += OnPagesChanged;
                _tab.EnabledChanged += OnTabChanged;
            }
            RefreshView();
        }

        private void OnTabChanged(object sender, EventArgs e) { if (IsHandleCreated) BeginInvokeSafe(RefreshView); }
        private void OnPagesChanged(object sender, ControlEventArgs e) { if (IsHandleCreated) BeginInvokeSafe(RefreshView); }

        private void BeginInvokeSafe(Action a)
        {
            try { BeginInvoke((Action)(() =>
            {
                a();
                if (Parent != null) Parent.PerformLayout();
                // 通知宿主重排顶栏：页签增删会改变导航条总宽，必须重算 LayoutTopBar()
                PagesChanged?.Invoke(this, EventArgs.Empty);
            })); }
            catch { PagesChanged?.Invoke(this, EventArgs.Empty); }
        }

        public void RefreshView()
        {
            Rebuild();
            Invalidate();
        }

        private string LabelOf(TabPage p)
        {
            if (p.Tag is string && !string.IsNullOrEmpty((string)p.Tag)) return (string)p.Tag;
            return p.Text ?? "";
        }

        /// <summary>药丸宽度：取粗/常规两种字重的较大测量值并留 5px 余量，避免文字贴边或溢出。</summary>
        private int PillWidth(string text)
        {
            int wb = Ui.TextWidth(text ?? "", Ui.Font(13f, true));
            int wr = Ui.TextWidth(text ?? "", Ui.Font(13f, false));
            return Math.Max(wb, wr) + Ui.S(PillPad * 2) + Ui.S(5);
        }

        public int PreferredWidth
        {
            get
            {
                Ensure();
                int x = Ui.S(3);
                for (int i = 0; i < _pages.Count; i++)
                {
                    int w = PillWidth(LabelOf(_pages[i]));
                    x += w + Ui.S(2);
                }
                return x + Ui.S(2);
            }
        }

        private void Ensure()
        {
            _pages.Clear();
            if (_tab != null)
                foreach (TabPage p in _tab.TabPages) _pages.Add(p);
        }

        private void Rebuild()
        {
            Ensure();
            _pills.Clear();
            if (CompactMode) return;
            float x = Ui.S(3);
            var font = Ui.Font(13f, true);
            for (int i = 0; i < _pages.Count; i++)
            {
                float w = PillWidth(LabelOf(_pages[i]));
                _pills.Add(new RectangleF(x, Ui.S(3), w, Height - Ui.S(6)));
                x += w + Ui.S(2);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rebuild(); // 每次绘制按当前 PillPad/页签重建药丸矩形（布局改宽度/间距后不再用到旧矩形）
            // 与父顶栏一致的背景
            var bar = Parent as UiTopBar;
            if (bar != null) bar.PaintGradientForChild(g, new Rectangle(0, 0, Width, Height), Left, Top);
            else g.Clear(Ui.TopMid);
            // 槽
            Ui.FillRound(g, new RectangleF(0, 0, Width, Height), Ui.SF(11), Color.FromArgb(135, 4, 14, 10));
            Ui.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Ui.SF(11), Color.FromArgb(20, 0, 0, 0), 1f);

            bool en = Enabled;
            var font = Ui.Font(13f, true);
            int sel = _tab != null ? _tab.SelectedIndex : -1;
            if (CompactMode)
            {
                // 单页翻页导航：左箭头 | 当前页名 n/N | 右箭头
                float aw = Ui.SF(28), cy = Height / 2f, s = Ui.SF(4.5f);
                int cnt = _pages.Count;
                string lab = (sel >= 0 && sel < cnt) ? LabelOf(_pages[sel]) : "";
                string txt = cnt > 0 ? lab + "  " + (sel + 1) + "/" + cnt : "";
                Ui.DrawText(g, txt, font, en ? Ui.NavActiveText : Ui.Hex("#B9C8BE"),
                    new RectangleF(aw, 0, Math.Max(10, Width - aw * 2), Height), Ui.CenterMid);
                Color ca = Color.FromArgb(210, 238, 244, 240);
                Color cl = (sel > 0 && en) ? ca : Color.FromArgb(80, 238, 244, 240);
                Color cr = (sel >= 0 && sel < cnt - 1 && en) ? ca : Color.FromArgb(80, 238, 244, 240);
                using (var p = new Pen(cl, Math.Max(1.7f, Ui.SF(2f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { new PointF(aw * 0.55f + s * 0.5f, cy - s), new PointF(aw * 0.55f - s * 0.5f, cy), new PointF(aw * 0.55f + s * 0.5f, cy + s) });
                using (var p = new Pen(cr, Math.Max(1.7f, Ui.SF(2f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { new PointF(Width - aw * 0.55f - s * 0.5f, cy - s), new PointF(Width - aw * 0.55f + s * 0.5f, cy), new PointF(Width - aw * 0.55f - s * 0.5f, cy + s) });
                return;
            }
            for (int i = 0; i < _pages.Count && i < _pills.Count; i++)
            {
                var r = _pills[i];
                bool active = i == sel;
                if (active)
                {
                    var pr = RectangleF.Inflate(r, 0, -1);
                    using (var p = Ui.Round(pr, Ui.SF(8)))
                    using (var b = new SolidBrush(en ? Ui.Accent : Ui.Blend(Ui.TopMid, Ui.Accent, 0.45f)))
                        g.FillPath(b, p);
                    if (en) Ui.DrawRound(g, new RectangleF(pr.X, pr.Y, pr.Width, pr.Height - 0.5f), Ui.SF(8), Color.FromArgb(40, 255, 255, 255), 1f);
                    Ui.DrawText(g, LabelOf(_pages[i]), font, en ? Ui.NavActiveText : Ui.Hex("#B9C8BE"), r, Ui.CenterMid);
                }
                else
                {
                    if (i == _hover && en) Ui.FillRound(g, RectangleF.Inflate(r, 0, -1), Ui.SF(8), Color.FromArgb(22, 255, 255, 255));
                    Ui.DrawText(g, LabelOf(_pages[i]), Ui.Font(13f, false), en ? Ui.NavInactive : Ui.Hex("#6E8076"), r, Ui.CenterMid);
                }
            }
        }

        private int HitTest(Point p)
        {
            if (CompactMode)
            {
                if (p.X <= Ui.S(30)) return -2; // 上一页
                if (p.X >= Width - Ui.S(30)) return -3; // 下一页
                return -1;
            }
            for (int i = 0; i < _pills.Count && i < _pages.Count; i++)
                if (_pills[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || _tab == null) return;
            int h = HitTest(e.Location);
            if (CompactMode)
            {
                if (h == -2 || h == -3)
                {
                    int n = _tab.TabPages.Count;
                    int next = _tab.SelectedIndex + (h == -2 ? -1 : 1);
                    if (next >= 0 && next < n && next != _tab.SelectedIndex)
                    {
                        var ps0 = PageSelecting;
                        if (ps0 != null) { try { ps0(this, EventArgs.Empty); } catch { } }
                        _tab.SelectedIndex = next;
                    }
                }
                return;
            }
            if (h >= 0 && h < _tab.TabPages.Count && _tab.SelectedIndex != h)
            {
                var ps = PageSelecting;
                if (ps != null) { try { ps(this, EventArgs.Empty); } catch { } }
                _tab.SelectedIndex = h;
            }
        }
    }

    /// <summary>下划线标签条：绑定 TabControl（读 page.Text）或手动标签模式。</summary>
    public class UiTabStrip : Control
    {
        private TabControl _tab;
        private readonly List<string> _manual = new List<string>();
        private readonly List<RectangleF> _rects = new List<RectangleF>();
        private int _hover = -1;
        private int _manualSel;
        public int Gap = 24;
        public int PadLeft = 18;
        public bool ManualMode;
        public event EventHandler SelectedIndexChanged;

        public UiTabStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }

        public void Bind(TabControl tab)
        {
            ManualMode = false;
            if (_tab != null) { _tab.SelectedIndexChanged -= OnChanged; }
            _tab = tab;
            if (_tab != null) _tab.SelectedIndexChanged += OnChanged;
            RefreshView();
        }

        public void SetManual(params string[] labels)
        {
            ManualMode = true;
            _manual.Clear();
            if (labels != null) _manual.AddRange(labels);
            _hover = -1;
            Invalidate();
        }

        public void SetManualText(int i, string text)
        {
            if (i >= 0 && i < _manual.Count) { _manual[i] = text; Invalidate(); }
        }

        public int SelectedIndex
        {
            get { return ManualMode ? _manualSel : (_tab != null ? _tab.SelectedIndex : -1); }
            set
            {
                if (ManualMode)
                {
                    if (_manualSel == value) return;
                    _manualSel = value;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
                else if (_tab != null && _tab.SelectedIndex != value)
                {
                    _tab.SelectedIndex = value;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }

        private void OnChanged(object sender, EventArgs e) { Invalidate(); }
        public void RefreshView() { Invalidate(); }

        private int Count { get { return ManualMode ? _manual.Count : (_tab != null ? _tab.TabPages.Count : 0); } }

        private string LabelOf(int i)
        {
            if (ManualMode) return _manual[i];
            var page = _tab.TabPages[i];
            if (page.Tag is string && !string.IsNullOrEmpty((string)page.Tag)) return (string)page.Tag;
            return page.Text ?? "";
        }

        private void LayoutTabs()
        {
            _rects.Clear();
            float x = Ui.SF(PadLeft);
            var font = Ui.Font(13f, true);
            for (int i = 0; i < Count; i++)
            {
                float w = TextRenderer.MeasureText(LabelOf(i), font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                _rects.Add(new RectangleF(x, 0, w + Ui.SF(2), Height));
                x += w + Ui.SF(Gap);
            }
        }

        public int PreferredTextRight
        {
            get { LayoutTabs(); return _rects.Count > 0 ? (int)(_rects[_rects.Count - 1].Right) : 0; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            LayoutTabs();
            int sel = SelectedIndex;
            bool en = Enabled;
            // 底部细线
            Ui.HLine(g, 0, Width, Height - 0.5f, Ui.Line2);
            for (int i = 0; i < _rects.Count; i++)
            {
                var r = _rects[i];
                bool active = i == sel;
                Color c = active ? Ui.Ink : (i == _hover && en ? Ui.Hex("#3A4356") : Ui.Hex("#88948E"));
                var font = active ? Ui.Font(13f, true) : Ui.Font(13f, false);
                Ui.DrawText(g, LabelOf(i), font, en ? c : Ui.DisabledText, r, Ui.LeftMid);
                if (active)
                {
                    float bw = Ui.SF(28);
                    float bx = r.X + (r.Width - bw) / 2f;
                    Ui.FillRound(g, new RectangleF(bx, Height - Ui.SF(3), bw, Ui.SF(3)), Ui.SF(1.5f), Ui.Primary);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            LayoutTabs();
            int h = -1;
            for (int i = 0; i < _rects.Count; i++) if (_rects[i].Contains(e.Location)) h = i;
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled) return;
            LayoutTabs();
            for (int i = 0; i < _rects.Count; i++)
            {
                if (_rects[i].Contains(e.Location))
                {
                    if (SelectedIndex != i) SelectedIndex = i;
                    break;
                }
            }
        }
    }

    /// <summary>底部状态条（34px）。</summary>
    public class UiStatusBar : Control
    {
        public string Platform = "";
        public string Title = "";
        public string PathText = "";
        public string Message = "";
        public readonly List<KeyValuePair<string, string>> Meta = new List<KeyValuePair<string, string>>();
        public string OkText = "";
        public bool Ok = true;
        public bool HasOk;
        /// <summary>校验状态：0=通过，1=失败，2=待保存。</summary>
        public int OkState = 0;

        public UiStatusBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.StatusBg;
        }

        public void SetStatus(string platform, string title, string path, IEnumerable<KeyValuePair<string, string>> meta, bool hasOk, bool ok, string okText)
        {
            Platform = platform ?? ""; Title = title ?? ""; PathText = path ?? "";
            Meta.Clear();
            if (meta != null) Meta.AddRange(meta);
            HasOk = hasOk; Ok = ok; OkText = okText ?? "";
            if (hasOk) OkState = ok ? 0 : 1;
            Message = "";
            Invalidate();
        }

        public void SetMessage(string msg)
        {
            Message = msg ?? "";
            Invalidate();
        }

        public void ClearAll()
        {
            Platform = ""; Title = ""; PathText = ""; Meta.Clear(); HasOk = false; OkText = ""; Message = "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Ui.HLine(g, 0, Width, 0.5f, Ui.StatusLine);
            float x = Ui.SF(16);
            float cy = Height / 2f;
            var fSmall = Ui.Font(11.5f, false);
            var fBold = Ui.Font(11.5f, true);
            if (!string.IsNullOrEmpty(Platform))
            {
                var pf = Ui.Font(10f, true, true);
                float w = Ui.TextWidth(Platform, pf) + Ui.SF(14);
                var pr = new RectangleF(x, cy - Ui.SF(9.5f), w, Ui.SF(19));
                Ui.FillRound(g, pr, Ui.SF(5), Ui.PlatChipBg);
                Ui.DrawText(g, Platform, pf, Ui.PlatChipFg, new RectangleF(pr.X, pr.Y - Ui.SF(0.5f), pr.Width, pr.Height), Ui.CenterMid);
                x += w + Ui.SF(10);
            }
            if (!string.IsNullOrEmpty(Title))
            {
                Ui.DrawText(g, Title, fBold, Ui.StatusStrong, new RectangleF(x, 0, Ui.TextWidth(Title, fBold) + 4, Height), Ui.LeftMid);
                x += Ui.TextWidth(Title, fBold) + Ui.SF(10);
            }
            if (!string.IsNullOrEmpty(Title) || !string.IsNullOrEmpty(Platform))
            {
                Ui.VLine(g, x, cy - Ui.SF(6), cy + Ui.SF(6), Ui.Hex("#CBC7BC"));
                x += Ui.SF(10);
            }

            // 右侧
            float rightX = Width - Ui.SF(16);
            if (HasOk)
            {
                float okW = Ui.TextWidth(OkText, fBold) + Ui.SF(18);
                var okR = new RectangleF(rightX - okW, 0, okW, Height);
                Color oc = OkState == 1 ? Ui.Danger : (OkState == 2 ? Ui.Pending : Ui.Valid);
                string oicon = OkState == 1 ? "cross" : (OkState == 2 ? "step" : "check");
                UiIcon.Draw(g, oicon, new RectangleF(okR.X, cy - Ui.SF(6.5f), Ui.SF(13), Ui.SF(13)), oc, 2.6f);
                Ui.DrawText(g, OkText, fBold, oc, new RectangleF(okR.X + Ui.SF(18), 0, okW - Ui.SF(18), Height), Ui.LeftMid);
                rightX -= okW + Ui.SF(14);
            }
            for (int i = Meta.Count - 1; i >= 0; i--)
            {
                string k = Meta[i].Key, v = Meta[i].Value;
                float vw = Ui.TextWidth(v, fBold);
                float kw = Ui.TextWidth(k, fSmall);
                float total = (string.IsNullOrEmpty(k) ? 0 : kw + Ui.SF(5)) + vw;
                float sx = rightX - total;
                if (!string.IsNullOrEmpty(k))
                    Ui.DrawText(g, k, fSmall, Ui.StatusText, new RectangleF(sx, 0, kw + 4, Height), Ui.LeftMid);
                Ui.DrawText(g, v, fBold, Ui.StatusStrong, new RectangleF(sx + (string.IsNullOrEmpty(k) ? 0 : kw + Ui.SF(5)), 0, vw + 4, Height), Ui.LeftMid);
                rightX = sx - Ui.SF(14);
            }

            // 路径 / 消息
            string path = !string.IsNullOrEmpty(Message) ? Message : PathText;
            if (!string.IsNullOrEmpty(path))
            {
                float avail = rightX - x - Ui.SF(8);
                if (avail > Ui.SF(30))
                    Ui.DrawTextEllipsis(g, path, string.IsNullOrEmpty(Message) ? fSmall : Ui.Font(11.5f, true), string.IsNullOrEmpty(Message) ? Ui.StatusText : Ui.Ink, new RectangleF(x, 0, avail, Height), Ui.LeftMid);
            }
        }
    }

    /// <summary>左卡抬头（88px）：渐变底 + 波纹装饰 + 圆头像 + 姓名 + chip 行 + 校验徽标。</summary>
    public class UiCharHeader : Control
    {
        public Image Portrait;
        public string NameText = "";
        public string ValidText = "校验通过";
        public bool ShowValid = true;
        /// <summary>校验状态：0=通过，1=失败，2=待保存（缓冲已改，保存时会重算）。</summary>
        public int ValidState = 0;
        public struct ChipInfo { public string Text; public Color Bg; public Color Fg; }
        public readonly List<ChipInfo> Chips = new List<ChipInfo>();
        public int Radius = 14;
        /// <summary>右下角留给外部按钮的宽度（chip 行据此截断，避免与按钮重叠）。</summary>
        public float ChipsRightPad = 0;

        public UiCharHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Paper;
        }

        public void SetData(Image portrait, string name, string validText, bool showValid, params ChipInfo[] chips)
        {
            Portrait = portrait; NameText = name ?? ""; ValidText = validText ?? ""; ShowValid = showValid;
            Chips.Clear();
            if (chips != null) Chips.AddRange(chips);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Paper);
            var full = new RectangleF(0, 0, Width, Height + 20);
            using (var p = Ui.Round(full, Ui.SF(Radius)))
            {
                var st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                using (var b = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Ui.Hex("#FCF7E9"), Color.White, 90f))
                {
                    var blend = new ColorBlend(3);
                    blend.Colors = new[] { Ui.Hex("#FCF7E9"), Ui.Hex("#FDFAF2"), Color.White };
                    blend.Positions = new[] { 0f, 0.62f, 1f };
                    b.InterpolationColors = blend;
                    g.FillRectangle(b, 0, 0, Width, Height);
                }
                DrawWaves(g);
                g.Restore(st);
            }
            Ui.HLine(g, 0.5f, Width - 1f, Height - 0.5f, Ui.Hex("#F1EDE2"));

            // 头像（62px，外加白环与深绿描边）
            float ax = Ui.SF(16), ay = Ui.SF(14), asz = Ui.SF(62);
            Ui.FillEllipse(g, new RectangleF(ax - Ui.SF(4.6f), ay - Ui.SF(4.6f), asz + Ui.SF(9.2f), asz + Ui.SF(9.2f)), Color.FromArgb(235, 255, 255, 255));
            Ui.DrawAvatar(g, new RectangleF(ax, ay, asz, asz), Portrait, Ui.Pine800, 4.2f * Ui.Scale);

            // 校验徽标
            float nameRight = Width - Ui.SF(16);
            if (ShowValid)
            {
                var vf = Ui.Font(11.5f, true);
                float vw = Ui.TextWidth(ValidText, vf) + Ui.SF(16) + Ui.SF(12) + Ui.SF(4) + 2;
                float vh = Ui.SF(23);
                var vr = new RectangleF(Width - Ui.SF(16) - vw, Ui.SF(15), vw, vh);
                Ui.FillRound(g, RectangleF.Inflate(vr, Ui.SF(2.4f), Ui.SF(2.4f)), Ui.SF(9), Color.FromArgb(165, 255, 255, 255));
                Color vfg = ValidState == 1 ? Ui.DangerText : (ValidState == 2 ? Ui.Pending : Ui.Valid);
                Color vbg = ValidState == 1 ? Ui.DangerSoft : (ValidState == 2 ? Ui.PendingSoft : Ui.ValidSoft);
                string vicon = ValidState == 1 ? "cross" : (ValidState == 2 ? "step" : "check");
                Ui.FillRound(g, vr, Ui.SF(7), vbg);
                UiIcon.Draw(g, vicon, new RectangleF(vr.X + Ui.SF(8), vr.Y + (vh - Ui.SF(12)) / 2f, Ui.SF(12), Ui.SF(12)), vfg, 2.8f);
                Ui.DrawText(g, ValidText, vf, vfg, new RectangleF(vr.X + Ui.SF(24), vr.Y - Ui.SF(0.5f), vw - Ui.SF(24), vh), Ui.LeftMid);
                nameRight = vr.X - Ui.SF(8);
            }

            // 姓名
            float nx = Ui.SF(90);
            Ui.DrawTextEllipsis(g, NameText, Ui.Font(20f, true), Ui.Ink, new RectangleF(nx, Ui.SF(15), Math.Max(Ui.SF(10), nameRight - nx), Ui.SF(26)), Ui.LeftMid);

            // chips
            float cx = nx;
            float chipY = Ui.SF(50);
            var cf = Ui.Font(11f, true);
            float chipLimit = Width - Ui.SF(16) - ChipsRightPad;
            foreach (var c in Chips)
            {
                float avail = chipLimit - cx;
                if (avail < Ui.SF(24)) break;
                float w = Math.Max(Ui.SF(21), Ui.TextWidth(c.Text ?? "", cf) + Ui.SF(16));
                bool clipped = w > avail;
                if (clipped) w = avail;
                var r = new RectangleF(cx, chipY, w, Ui.SF(21));
                Ui.FillRound(g, r, Ui.SF(6), c.Bg);
                Ui.DrawTextEllipsis(g, c.Text ?? "", cf, c.Fg, new RectangleF(r.X, r.Y - Ui.SF(0.5f), r.Width, r.Height), Ui.CenterMid);
                cx += w + Ui.SF(6);
            }
        }

        private void DrawWaves(Graphics g)
        {
            // 位置与路径同 render.html 的 .head-wave（right:-24 top:-14, 206×104, opacity .7）
            var st = g.Save();
            g.TranslateTransform(Width - Ui.SF(206) + Ui.SF(24), -Ui.SF(14));
            g.ScaleTransform(Ui.Scale, Ui.Scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int a = 178;
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.2f, 118, 100, 126, 72, 158, 62, 184, 74);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.2f, 184, 74, 202, 82, 214, 66, 204, 50);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.2f, 204, 50, 194, 36, 170, 42, 170, 58);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.2f, 170, 58, 170, 70, 188, 74, 194, 62);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#7FC3AC")), 1.8f, 96, 106, 102, 82, 124, 70, 148, 72);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.0f, 150, 20, 160, 32, 180, 22, 185, 10);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.0f, 185, 10, 188, 2, 178, -2, 172, 5);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#3E9F86")), 2.0f, 172, 5, 168, 11, 173, 19, 181, 15);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#A9D8C3")), 1.6f, 208, 32, 194, 34, 183, 44, 185, 58);
            DrawBezier(g, Color.FromArgb(a, Ui.Hex("#C9E7D8")), 1.6f, 62, 106, 80, 90, 104, 90, 118, 102);
            DrawBezier(g, Color.FromArgb(142, Ui.Hex("#7FC3AC")), 1.5f, 136, 32, 142, 26, 150, 26, 156, 30);
            g.Restore(st);
        }

        private static void DrawBezier(Graphics g, Color c, float w, float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            using (var pen = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawBezier(pen, x1, y1, x2, y2, x3, y3, x4, y4);
        }
    }

    /// <summary>角色卡（队伍成员栅格，60px 高）。</summary>
    public class UiCharacterCard : Control
    {
        public Image Portrait;
        public string NameText = "";
        public int Level;
        public string ChipText = "";
        public Color ChipBg = Ui.MintChip;
        public Color ChipFg = Ui.MintChipText;
        public bool Selected;
        private bool _hover;

        public UiCharacterCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }

        public void SetData(Image portrait, string name, int level, string chip, Color chipBg, Color chipFg, bool selected)
        {
            Portrait = portrait; NameText = name ?? ""; Level = level; ChipText = chip ?? "";
            ChipBg = chipBg; ChipFg = chipFg; Selected = selected;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 3f);
            float rad = Ui.SF(12);
            if (Selected)
            {
                Ui.FillRound(g, new RectangleF(0.5f, 2f, Width - 1f, Height - 3f), rad, Color.FromArgb(26, 14, 34, 26));
                var rr = new RectangleF(1f, 0.5f, Width - 2f, Height - 4.5f);
                Ui.FillRound(g, rr, rad, Color.White);
                Ui.DrawRound(g, rr, rad, Ui.Pine800, Ui.SF(1.8f));
                Ui.DrawAvatar(g, new RectangleF(Ui.SF(10), (rr.Height - Ui.SF(38)) / 2f, Ui.SF(38), Ui.SF(38)), Portrait, Ui.Pine800, 2f * Ui.Scale);
                DrawTexts(g, rr, Ui.SF(57));
            }
            else
            {
                Ui.FillRound(g, r, rad, _hover ? Color.White : Ui.Card2);
                Ui.DrawRound(g, r, rad, _hover ? Ui.Hex("#D9D2C2") : Ui.Hex("#ECE7DB"), 1f);
                Ui.DrawAvatar(g, new RectangleF(Ui.SF(10), (r.Height - Ui.SF(38)) / 2f, Ui.SF(38), Ui.SF(38)), Portrait, Ui.Hex("#D9D5C4"), 2f * Ui.Scale);
                DrawTexts(g, r, Ui.SF(58));
            }
        }

        private void DrawTexts(Graphics g, RectangleF r, float tx)
        {
            var nameFont = Ui.Font(13f, true);
            var lvFont = Ui.Font(10.5f, false, true);
            var lvNum = Ui.Font(11.5f, true, true);
            string num = Level.ToString();
            float numW = Ui.TextWidth(num, lvNum);
            float lvW = Ui.TextWidth("Lv", lvFont);
            float rightX = r.Right - Ui.SF(10);
            float needName = Ui.TextWidth(NameText, nameFont);
            bool withLv = rightX - numW - lvW - Ui.SF(8) - tx >= needName;
            Ui.DrawText(g, num, lvNum, Ui.Ink, new RectangleF(rightX - numW, r.Y + Ui.SF(10), numW + 2, Ui.SF(15)), Ui.LeftMid);
            if (withLv)
                Ui.DrawText(g, "Lv", lvFont, Ui.Hex("#8A968F"), new RectangleF(rightX - numW - lvW - Ui.SF(2), r.Y + Ui.SF(10), lvW + 2, Ui.SF(15)), Ui.LeftMid);
            float nameW = rightX - numW - (withLv ? lvW + Ui.SF(2) : 0f) - Ui.SF(withLv ? 8 : 6) - tx;
            Ui.DrawTextEllipsis(g, NameText, nameFont, Ui.Ink, new RectangleF(tx, r.Y + Ui.SF(9), Math.Max(Ui.SF(8), nameW), Ui.SF(18)), Ui.LeftMid);
            if (!string.IsNullOrEmpty(ChipText))
            {
                var cf = Ui.Font(10.5f, true);
                float w = Math.Max(Ui.SF(19), Ui.TextWidth(ChipText, cf) + Ui.SF(14));
                var cr = new RectangleF(tx, r.Y + Ui.SF(32), w, Ui.SF(19));
                Ui.FillRound(g, cr, Ui.SF(6), ChipBg);
                Ui.DrawText(g, ChipText, cf, ChipFg, new RectangleF(cr.X, cr.Y - Ui.SF(0.5f), cr.Width, cr.Height), Ui.CenterMid);
            }
        }
    }

    /// <summary>左卡「实际能力」整块：标题+图例、八项合计大数字、2×4 能力条。</summary>
    public class UiAbilityPanel : Control
    {
        public string Title = "实际能力";
        public string TotalLabel = "八项合计";
        public string[] Legend = { "生存", "物理", "谱术", "机动" };
        public readonly long[] Values = new long[8];
        private static readonly string[] NamesZh = { "HP", "TP", "物攻", "物防", "谱攻", "谱防", "敏捷", "幸运" };
        public string[] Names = (string[])NamesZh.Clone();
        private static readonly string[] Captions = { "HIT POINTS", "TECH POINTS", "P.ATK", "P.DEF", "F.ATK", "F.DEF", "AGILITY", "LUCK" };
        private static readonly double[] Caps = { 9999, 999, 9999, 9999, 9999, 9999, 9999, 120 };
        private static readonly Color[] CatColors = { Ui.PineData, Ui.PineData, Ui.Blue, Ui.Blue, Ui.Gold, Ui.Gold, Ui.Leaf, Ui.Leaf };

        public UiAbilityPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void SetValues(long hp, long tp, long patk, long pdef, long fatk, long fdef, long agi, long luck)
        {
            Values[0] = hp; Values[1] = tp; Values[2] = patk; Values[3] = pdef;
            Values[4] = fatk; Values[5] = fdef; Values[6] = agi; Values[7] = luck;
            Invalidate();
        }

        public void SetLocalized(string title, string totalLabel, string[] names, string[] legend)
        {
            Title = title; TotalLabel = totalLabel;
            if (names != null && names.Length == 8) Names = names;
            if (legend != null && legend.Length == 4) Legend = legend;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float W = Width;
            // 标题 + 细线 + 图例
            var tf = Ui.Font(15f, true);
            Ui.DrawText(g, Title, tf, Ui.Ink, new RectangleF(0, 0, Ui.TextWidth(Title, tf) + 4, Ui.SF(18)), Ui.LeftMid);
            float lx = Ui.SF(18) + Ui.TextWidth(Title, tf);
            var lf = Ui.Font(10.5f, true);
            float[] legendW = new float[4];
            float totalLegend = 0;
            for (int i = 0; i < 4; i++)
            {
                legendW[i] = Ui.SF(7) + Ui.SF(4) + Ui.TextWidth(Legend[i], lf);
                totalLegend += legendW[i] + (i > 0 ? Ui.SF(9) : 0);
            }
            float legendLeft = W - totalLegend;
            Ui.HLine(g, lx + Ui.SF(8), legendLeft - Ui.SF(10), Ui.SF(8.5f), Ui.Hex("#EFEBE1"));
            float cx = legendLeft;
            Color[] dotColors = { Ui.PineData, Ui.Blue, Ui.Gold, Ui.Leaf };
            for (int i = 0; i < 4; i++)
            {
                Ui.FillRound(g, new RectangleF(cx, Ui.SF(5.5f), Ui.SF(7), Ui.SF(7)), Ui.SF(2.5f), dotColors[i]);
                Ui.DrawText(g, Legend[i], lf, Ui.Hex("#74817A"), new RectangleF(cx + Ui.SF(11), 0, legendW[i], Ui.SF(18)), Ui.LeftMid);
                cx += legendW[i] + Ui.SF(9);
            }

            // 八项合计
            float sumY = Ui.SF(28);
            long total = 0;
            for (int i = 0; i < 8; i++) total += Values[i];
            string totalText = total.ToString();
            var sumFont = Ui.Font(32f, true, true);
            Ui.DrawText(g, totalText, sumFont, Ui.Ink, new RectangleF(0, sumY, W, Ui.SF(36)), Ui.LeftMid);
            float sumW = Ui.TextWidth(totalText, sumFont);
            var labFont = Ui.Font(12f, true);
            Ui.DrawText(g, TotalLabel, labFont, Ui.Hex("#88948E"), new RectangleF(sumW + Ui.SF(9), sumY - Ui.SF(1), W - sumW - Ui.SF(9), Ui.SF(34)), Ui.LeftMid);

            // 2×4 能力格（高度不足时自动收紧行距/行高）
            float gridTop = sumY + Ui.SF(32) + Ui.SF(11);
            float colW = (W - Ui.SF(18)) / 2f;
            float cellH = Ui.SF(49), rowGap = Ui.SF(7);
            float availH = Height - gridTop - Ui.SF(2);
            if (gridTop + 4f * cellH + 3f * rowGap > availH)
            {
                rowGap = Ui.SF(3);
                cellH = Math.Max(Ui.SF(36), (availH - 3f * rowGap) / 4f);
            }
            var nameFont = Ui.Font(12f, true);
            var valFont = Ui.Font(21f, true, true);
            var capFont = Ui.Font(9.5f, true, true);
            float nameCol = Ui.SF(38);
            for (int i = 0; i < 8; i++)
            {
                float nw = Ui.TextWidth(Names[i], nameFont) + Ui.SF(6);
                if (nw > nameCol) nameCol = nw;
            }
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                float x = col * (colW + Ui.SF(18));
                float y = gridTop + row * (cellH + rowGap);
                double ratio = Math.Max(0.0, Math.Min(1.0, Values[i] / Caps[i]));
                Ui.DrawText(g, Names[i], nameFont, Ui.Hex("#64716A"), new RectangleF(x, y + Ui.SF(5), nameCol - Ui.SF(2), Ui.SF(16)), Ui.LeftMid);
                float bx = x + nameCol + Ui.SF(2);
                float bw = colW - nameCol - Ui.SF(2);
                Ui.DrawText(g, Values[i].ToString(), valFont, Ui.Ink, new RectangleF(bx, y - Ui.SF(2), bw, Ui.SF(24)), Ui.LeftMid);
                var bar = new RectangleF(bx, y + Ui.SF(26), bw, Ui.SF(7));
                Ui.FillRound(g, bar, Ui.SF(4), Ui.Hex("#EFEBE1"));
                float fillW = (float)(bw * ratio);
                if (fillW > 0.5f)
                {
                    if (fillW < Ui.SF(5)) fillW = Ui.SF(5);
                    Ui.FillRound(g, new RectangleF(bx, y + Ui.SF(26), fillW, Ui.SF(7)), Ui.SF(4), CatColors[i]);
                }
                Ui.DrawText(g, Captions[i], capFont, Ui.Hex("#A3ADA8"), new RectangleF(bx, y + Ui.SF(36), bw, Ui.SF(12)), Ui.LeftMid);
            }
        }
    }

    /// <summary>仿游戏「响律符」界面的六维能力雷达：嵌入游戏纹章圆盘底图 + 半透明绿色多边形 + 深灰中心六边形。</summary>
    public class UiRadarChart : Control
    {
        public readonly long[] Values = new long[6];
        public string[] Names = { "物攻", "物防", "谱攻", "谱防", "敏捷", "成长" };
        public int RingIndex = 2;
        private static readonly string[] RingRes =
        {
            "TOAHEX.Icon.radar_ring_0.png", "TOAHEX.Icon.radar_ring_1.png",
            "TOAHEX.Icon.radar_ring_2.png", "TOAHEX.Icon.radar_ring_3.png"
        };
        private static readonly Image[] RingCache = new Image[4];
        private static bool _ringTried;
        // 轴上方向：顶部开始顺时针 6 轴
        private static readonly double[] AxisDeg = { -90, -30, 30, 90, 150, 210 };
        public Color FillColor = Color.FromArgb(224, 78, 129, 33);
        public Color EdgeColor = Color.FromArgb(120, 42, 78, 16);
        public Color HubColor = Color.FromArgb(255, 70, 70, 74);
        public Color NameColor = Ui.Hex("#4A4335");
        public Color ValueColor = Ui.Hex("#3D7A24");
        /// <summary>响律符(C·コア)成长雷达模式：数值为每级成长(+0..+4)，半径=(v+1)*0.2，只读，标签显示 +v。</summary>
        public bool CoreGrowthMode;
        public bool CoreNoCore;
        /// <summary>拖动顶点修改数值时触发：轴序号 0-5（物攻/物防/谱攻/谱防/敏捷/成长）与新值。</summary>
        public event Action<int, long> ValueChanging;
        public event Action DragCompleted;

        private bool _editable;
        public bool Editable
        {
            get { return _editable; }
            set
            {
                if (_editable == value) return;
                _editable = value;
                if (!value && _dragging) { _dragging = false; Capture = false; }
                Invalidate();
            }
        }
        private bool _dragging;
        private int _dragAxis = -1;
        private double _capCombat = 2500.0, _capGrowth = 200.0;
        private float _gcx, _gcy, _gRingR, _gPolyMax;
        private const double CombatCapMin = 2500.0, GrowthCapMin = 200.0;

        public UiRadarChart()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void SetData(string[] names, long[] values, int ringIndex)
        {
            CoreGrowthMode = false;
            CoreNoCore = false;
            if (names != null && names.Length == 6) Names = (string[])names.Clone();
            if (values != null)
                for (int i = 0; i < 6 && i < values.Length; i++) Values[i] = values[i];
            RingIndex = ((ringIndex % 4) + 4) % 4;
            if (!_dragging)
            {
                double maxCombat = 1;
                for (int i = 0; i < 5; i++) if (Values[i] > maxCombat) maxCombat = Values[i];
                _capCombat = Math.Max(CombatCapMin, maxCombat * 1.08);
                double growthVal = Math.Max(0, Values[5]);
                _capGrowth = Math.Max(GrowthCapMin, growthVal * 1.35);
            }
            Invalidate();
        }

        /// <summary>
        /// 响律符成长雷达（对齐游戏 sub_3D0F98）：六轴按 [物攻,物防,谱攻,谱防,敏捷,成长] 传入 0..4 的每级成长值，
        /// 半径比例 = (v+1)*0.2（v=0 也有 0.2 底），标签显示 "+v"，无核心时显示 "--" 且不绘制可编辑手柄。
        /// </summary>
        public void SetCoreGrowthData(string[] names, long[] growth, int ringIndex, bool noCore)
        {
            if (names != null && names.Length == 6) Names = (string[])names.Clone();
            if (growth != null)
                for (int i = 0; i < 6 && i < growth.Length; i++) Values[i] = growth[i];
            RingIndex = ((ringIndex % 4) + 4) % 4;
            CoreGrowthMode = true;
            CoreNoCore = noCore;
            _dragging = false;
            Editable = false;
            Invalidate();
        }

        private void ComputeGeometry(out float cx, out float cy, out float ringR, out float polyMax)
        {
            float sidePad = Math.Min(Ui.SF(92), Width * 0.25f);
            float tbPad = Ui.SF(44);
            float ringSize = Math.Min(Width - sidePad * 2, Height - tbPad * 2);
            ringSize = Math.Max(Ui.SF(64), Math.Min(ringSize, Math.Min(Width, Height) - Ui.SF(4)));
            cx = Width / 2f;
            cy = Height / 2f;
            ringR = ringSize / 2f;
            polyMax = ringR * 0.80f;
        }

        private static double Normalize180(double a)
        {
            while (a > 180) a -= 360;
            while (a < -180) a += 360;
            return a;
        }

        /// <summary>命中圆盘内的最近轴；不在环内返回 -1。</summary>
        private int HitAxis(Point p, out double ringFrac)
        {
            float cx, cy, ringR, polyMax;
            ComputeGeometry(out cx, out cy, out ringR, out polyMax);
            ringFrac = 0;
            double dx = p.X - cx, dy = p.Y - cy;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > ringR * 1.02 || dist < Ui.SF(7)) return -1;
            double ang = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            int best = 0;
            double bestDiff = 999;
            for (int i = 0; i < 6; i++)
            {
                double d = Math.Abs(Normalize180(ang - AxisDeg[i]));
                if (d < bestDiff) { bestDiff = d; best = i; }
            }
            ringFrac = dist / Math.Max(1, ringR);
            return best;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Editable || CoreGrowthMode || e.Button != MouseButtons.Left) return;
            double frac;
            int axis = HitAxis(e.Location, out frac);
            if (axis < 0) return;
            _dragging = true;
            _dragAxis = axis;
            Capture = true;
            UpdateDrag(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                UpdateDrag(e.Location);
                return;
            }
            if (Editable)
            {
                double frac;
                Cursor = HitAxis(e.Location, out frac) >= 0 ? Cursors.Hand : Cursors.Default;
            }
            else Cursor = Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging) return;
            _dragging = false;
            _dragAxis = -1;
            Capture = false;
            Invalidate();
            var h = DragCompleted;
            if (h != null) h();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && _dragging)
            {
                _dragging = false;
                _dragAxis = -1;
                Invalidate();
                var h = DragCompleted;
                if (h != null) h();
            }
        }

        private void UpdateDrag(Point p)
        {
            if (_dragAxis < 0 || _gPolyMax <= 0) return;
            double ang = AxisDeg[_dragAxis] * Math.PI / 180.0;
            double ux = Math.Cos(ang), uy = Math.Sin(ang);
            double proj = (p.X - _gcx) * ux + (p.Y - _gcy) * uy;
            double ratio = Math.Max(0.0, Math.Min(1.0, proj / _gPolyMax));
            double cap = _dragAxis < 5 ? _capCombat : _capGrowth;
            long val = (long)Math.Round(ratio * cap);
            if (Values[_dragAxis] == val) return;
            Values[_dragAxis] = val;
            Invalidate();
            var h = ValueChanging;
            if (h != null) h(_dragAxis, val);
        }

        private static Image EnsureRing(int idx)
        {
            if (idx < 0 || idx > 3) idx = 2;
            if (RingCache[idx] != null) return RingCache[idx];
            if (!_ringTried)
            {
                _ringTried = true;
                for (int k = 0; k < 4; k++)
                {
                    try
                    {
                        using (var s = System.Reflection.Assembly.GetExecutingAssembly()
                                   .GetManifestResourceStream(RingRes[k]))
                        {
                            if (s != null)
                            {
                                using (var tmp = Image.FromStream(s))
                                    RingCache[k] = new Bitmap(tmp);
                                continue;
                            }
                        }
                    }
                    catch { }
                    try
                    {
                        string p = System.IO.Path.Combine(Application.StartupPath, "Icon", "radar_ring_" + k + ".png");
                        if (System.IO.File.Exists(p))
                        {
                            using (var tmp = Image.FromFile(p))
                                RingCache[k] = new Bitmap(tmp);
                        }
                    }
                    catch { }
                }
            }
            return RingCache[idx];
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);
            if (Width < 80 || Height < 80) return;

            // 四周留出轴名/数值标签空间（左右比上下更宽，容纳英文长名）
            float cx, cy, ringR, polyMax;
            ComputeGeometry(out cx, out cy, out ringR, out polyMax);
            _gcx = cx; _gcy = cy; _gRingR = ringR; _gPolyMax = polyMax;
            float ringSize = ringR * 2f;

            // 底图：游戏纹章圆盘
            Image ring = EnsureRing(RingIndex);
            if (ring != null)
            {
                g.DrawImage(ring, new RectangleF(cx - ringR, cy - ringR, ringSize, ringSize));
            }
            else
            {
                using (var b = new SolidBrush(Ui.Hex("#D7CFBB")))
                    g.FillEllipse(b, cx - ringR, cy - ringR, ringSize, ringSize);
                using (var p = new Pen(Ui.Hex("#9C9077"), Math.Max(1f, Ui.SF(2))))
                    g.DrawEllipse(p, cx - ringR, cy - ringR, ringSize, ringSize);
            }

            // 六轴比例：五项战斗能力共用动态上限（至少 2500），成长单独按成长上限缩放（拖拽时锁定当前上限）
            double growthVal = Math.Max(0, Values[5]);
            var pts = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double ratio;
                if (CoreGrowthMode)
                    ratio = Math.Min(1.0, Math.Max(0.0, (Values[i] + 1) * 0.2)); // 游戏公式 (value+1)*0.2
                else
                    ratio = i < 5
                        ? Math.Min(1.0, Math.Max(0.0, Values[i] / _capCombat))
                        : Math.Min(1.0, Math.Max(0.0, growthVal / _capGrowth));
                double ang = AxisDeg[i] * Math.PI / 180.0;
                float rr = Math.Max(Ui.SF(2.5f), (float)(polyMax * ratio));
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * rr, cy + (float)Math.Sin(ang) * rr);
            }
            using (var fill = new SolidBrush(FillColor))
                g.FillPolygon(fill, pts);
            using (var pen = new Pen(EdgeColor, Math.Max(1f, Ui.SF(1.2f))))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPolygon(pen, pts);
            }

            // 中心深灰六边形（与游戏一致，半径约环半径的 15.5%）
            float hubR = ringR * 0.155f;
            var hub = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double ang = AxisDeg[i] * Math.PI / 180.0;
                hub[i] = new PointF(cx + (float)Math.Cos(ang) * hubR, cy + (float)Math.Sin(ang) * hubR);
            }
            using (var hb = new SolidBrush(HubColor)) g.FillPolygon(hb, hub);

            // 拖拽手柄：六个顶点的小圆点（响律符成长雷达只读，不画手柄）
            if (Editable && !CoreGrowthMode)
            {
                for (int i = 0; i < 6; i++)
                {
                    bool active = _dragging && _dragAxis == i;
                    float hr = active ? Ui.SF(4.6f) : Ui.SF(3.1f);
                    var rect = new RectangleF(pts[i].X - hr, pts[i].Y - hr, hr * 2, hr * 2);
                    using (var fb = new SolidBrush(active ? FillColor : Color.FromArgb(245, 255, 255, 255)))
                        g.FillEllipse(fb, rect);
                    using (var hp = new Pen(active ? Color.FromArgb(255, 42, 78, 16) : Color.FromArgb(220, 61, 122, 36), Math.Max(1f, Ui.SF(1.7f))))
                        g.DrawEllipse(hp, rect);
                }
            }

            // 轴名 + 数值
            var nameFont = Ui.Font(11.5f, true);
            var valFont = Ui.Font(11f, true);
            float lineH = Ui.SF(16);
            for (int i = 0; i < 6; i++)
            {
                string nm = Names != null && i < Names.Length && Names[i] != null ? Names[i] : "";
                string val = CoreGrowthMode ? (CoreNoCore ? "--" : "+" + Values[i]) : Values[i].ToString();
                DrawAxisLabel(g, i, cx, cy, ringR, nm, val, nameFont, valFont, lineH);
            }
        }

        private void DrawAxisLabel(Graphics g, int i, float cx, float cy, float ringR,
            string name, string val, Font nf, Font vf, float lineH)
        {
            if (i == 0)
            {
                float w = Math.Max(Ui.TextWidth(name, nf), Ui.TextWidth(val, vf)) + Ui.SF(10);
                float x = cx - w / 2f;
                Ui.DrawTextEllipsis(g, name, nf, NameColor, new RectangleF(x, cy - ringR - lineH * 2 - Ui.SF(2), w, lineH), Ui.CenterMid);
                Ui.DrawTextEllipsis(g, val, vf, ValueColor, new RectangleF(x, cy - ringR - lineH - Ui.SF(1), w, lineH), Ui.CenterMid);
            }
            else if (i == 3)
            {
                float w = Math.Max(Ui.TextWidth(name, nf), Ui.TextWidth(val, vf)) + Ui.SF(10);
                float x = cx - w / 2f;
                Ui.DrawTextEllipsis(g, name, nf, NameColor, new RectangleF(x, cy + ringR + Ui.SF(2), w, lineH), Ui.CenterMid);
                Ui.DrawTextEllipsis(g, val, vf, ValueColor, new RectangleF(x, cy + ringR + Ui.SF(2) + lineH, w, lineH), Ui.CenterMid);
            }
            else if (i == 1 || i == 2)
            {
                float y = cy + (i == 1 ? -1f : 1f) * ringR * 0.47f - lineH;
                float x = cx + ringR * 0.86f + Ui.SF(4);
                float w = Math.Max(Ui.SF(30), Width - x - Ui.SF(2));
                Ui.DrawTextEllipsis(g, name, nf, NameColor, new RectangleF(x, y, w, lineH), Ui.LeftMid);
                Ui.DrawTextEllipsis(g, val, vf, ValueColor, new RectangleF(x, y + lineH, w, lineH), Ui.LeftMid);
            }
            else
            {
                float y = cy + (i == 5 ? -1f : 1f) * ringR * 0.47f - lineH;
                float right = cx - ringR * 0.86f - Ui.SF(4);
                float x = Math.Max(Ui.SF(2), right - Ui.SF(140));
                float w = Math.Max(Ui.SF(30), right - x);
                Ui.DrawTextEllipsis(g, name, nf, NameColor, new RectangleF(x, y, w, lineH), Ui.RightMid);
                Ui.DrawTextEllipsis(g, val, vf, ValueColor, new RectangleF(x, y + lineH, w, lineH), Ui.RightMid);
            }
        }
    }

    /// <summary>雷达页左侧信息列：标题、当前响律符、六项能力数值（基础 + 加成）。</summary>
    public class UiRadarInfoPanel : Control
    {
        public string Title = "能力雷达";
        public string CoreCaption = "当前响律符";
        public string CoreName = "-";
        public string Footer = "";
        public string[] Names = new string[6];
        public readonly long[] BaseValues = new long[6];
        public readonly long[] BonusValues = new long[6];
        public bool HasSave;
        /// <summary>当前响律符名称行可点击更换（显示为可悬停的圆角按钮）。</summary>
        public bool CoreEditable;
        public event Action CoreClicked;
        private RectangleF _coreRect;
        private bool _coreHover;

        public UiRadarInfoPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hit = CoreEditable && _coreRect.Contains(e.Location);
            if (hit != _coreHover) { _coreHover = hit; Invalidate(); }
            Cursor = hit ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_coreHover) { _coreHover = false; Invalidate(); }
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && CoreEditable && _coreRect.Contains(e.Location))
            {
                var h = CoreClicked;
                if (h != null) h();
            }
        }

        public void SetData(string title, string coreCaption, string coreName,
            string[] names, long[] bases, long[] bonuses, bool hasSave, string footer)
        {
            Title = title ?? "";
            CoreCaption = coreCaption ?? "";
            CoreName = string.IsNullOrEmpty(coreName) ? "-" : coreName;
            if (names != null && names.Length == 6) Names = (string[])names.Clone();
            if (bases != null)
                for (int i = 0; i < 6 && i < bases.Length; i++) BaseValues[i] = bases[i];
            if (bonuses != null)
                for (int i = 0; i < 6 && i < bonuses.Length; i++) BonusValues[i] = bonuses[i];
            HasSave = hasSave;
            Footer = footer ?? "";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float W = Width;
            float H = Height;
            if (W < 60 || H < 60) return;
            float innerR = W - Ui.SF(3);   // 右内边距，防止右对齐文字末位被控件边缘裁掉

            // 高度自适应：矮窗口下压缩标题/响律符区/行距/字号，保证 6 行 + 底部提示都不重叠
            bool compact = H < Ui.SF(292);
            float titleH = compact ? Ui.SF(18) : Ui.SF(20);
            Ui.DrawText(g, Title, Ui.Font(compact ? 13.5f : 15f, true), Ui.Ink, new RectangleF(0, 0, W, titleH), Ui.LeftMid);
            float line1 = compact ? Ui.SF(22) : Ui.SF(29);
            Ui.HLine(g, 0, W, line1, Ui.Hex("#EFEBE1"));

            float capY = compact ? Ui.SF(28) : Ui.SF(40);
            Ui.DrawText(g, CoreCaption, Ui.Font(compact ? 9.5f : 10.5f, true), Ui.Faint,
                new RectangleF(0, capY, W, Ui.SF(13)), Ui.LeftMid);
            float nameY = compact ? Ui.SF(41) : Ui.SF(56);
            float nameH = compact ? Ui.SF(19) : Ui.SF(22);
            if (CoreEditable)
            {
                var pill = new RectangleF(0, nameY, W - Ui.SF(2), nameH);
                Ui.FillRound(g, pill, Ui.SF(7), _coreHover ? Ui.Hex("#E6F1EC") : Ui.Hex("#F3F7F5"));
                Ui.DrawRound(g, pill, Ui.SF(7), _coreHover ? Ui.Hex("#7FA796") : Ui.Hex("#D8E2DC"), 1f);
                _coreRect = new RectangleF(0, nameY - Ui.SF(2), W, nameH + Ui.SF(4));
                Ui.DrawTextEllipsis(g, CoreName, Ui.Font(compact ? 13.5f : 15f, true), Ui.Ink,
                    new RectangleF(Ui.SF(9), nameY, W - Ui.SF(30), nameH), Ui.LeftMid);
                Ui.DrawText(g, "\u203A", Ui.Font(compact ? 14f : 16f, true), CoreEditable && _coreHover ? Ui.Hex("#1B6A51") : Ui.Faint,
                    new RectangleF(W - Ui.SF(24), nameY, Ui.SF(16), nameH), Ui.CenterMid);
            }
            else
            {
                _coreRect = RectangleF.Empty;
                Ui.DrawTextEllipsis(g, CoreName, Ui.Font(compact ? 13.5f : 15f, true), Ui.Ink,
                    new RectangleF(0, nameY, W, nameH), Ui.LeftMid);
            }
            float line2 = compact ? Ui.SF(64) : Ui.SF(92);
            Ui.HLine(g, 0, W, line2, Ui.Hex("#EFEBE1"));

            float top = line2 + Ui.SF(6);
            float footerH = compact ? Ui.SF(20) : Ui.SF(26);
            bool showFooter = !string.IsNullOrEmpty(Footer) && H >= top + 6 * Ui.SF(18) + footerH + Ui.SF(4);
            float avail = Math.Max(Ui.SF(100), H - top - (showFooter ? footerH + Ui.SF(2) : Ui.SF(2)));
            float rowH = Math.Max(Ui.SF(17), Math.Min(Ui.SF(36), avail / 6f));
            float fs = rowH < Ui.SF(21) ? 11f : (compact ? 11.8f : 12.5f);
            if (rowH < Ui.SF(19)) fs = 10.2f;
            var lf = Ui.Font(fs, true);
            var bf = Ui.Font(fs + 0.5f, true, true);
            var pf = Ui.Font(fs, true, true);
            for (int i = 0; i < 6; i++)
            {
                float ry = top + i * rowH;
                string nm = Names != null && i < Names.Length && Names[i] != null ? Names[i] : "";
                Ui.DrawTextEllipsis(g, nm, lf, Ui.Hex("#4C5B53"), new RectangleF(0, ry, W * 0.46f, rowH), Ui.LeftMid);
                if (i == 5)
                {
                    string gv = HasSave ? BaseValues[5].ToString() : "-";
                    float gw = Ui.TextWidth(gv, bf) + Ui.SF(8);
                    Ui.DrawText(g, gv, bf, HasSave ? Ui.Ink : Ui.Faint, new RectangleF(innerR - gw, ry, gw, rowH), Ui.RightMid);
                    continue;
                }
                if (!HasSave)
                {
                    float dw = Ui.TextWidth("-", bf) + Ui.SF(8);
                    Ui.DrawText(g, "-", bf, Ui.Faint, new RectangleF(innerR - dw, ry, dw, rowH), Ui.RightMid);
                    continue;
                }
                string bs = BaseValues[i].ToString();
                string ps = BonusValues[i] > 0 ? "+ " + BonusValues[i] : "";
                float right = innerR;
                if (!string.IsNullOrEmpty(ps))
                {
                    float pw = Ui.TextWidth(ps, pf) + Ui.SF(8);
                    Ui.DrawText(g, ps, pf, Ui.Hex("#3D7A24"), new RectangleF(right - pw, ry, pw, rowH), Ui.RightMid);
                    right -= pw + Ui.SF(1);
                }
                float bw = Ui.TextWidth(bs, bf) + Ui.SF(8);
                Ui.DrawText(g, bs, bf, Ui.Ink, new RectangleF(right - bw, ry, bw, rowH), Ui.RightMid);
            }
            if (showFooter)
                Ui.DrawTextEllipsis(g, Footer, Ui.Font(compact ? 10f : 11f, false), Ui.Hex("#8A9690"),
                    new RectangleF(0, H - footerH, W, footerH), Ui.LeftMid);
        }
    }

    /// <summary>装备行（64px）：图标底 + 槽位/英文小标 + 装备名；右侧「更改」按钮另放。</summary>
    public class UiEquipRowView : Control
    {
        public string SlotText = "";
        public string SlotEn = "";
        public string ItemName = "-";
        public string IconName = "sword";
        public Color IconBack = Ui.Hex("#FBEAE3");
        public Color IconFore = Ui.Hex("#C0562F");
        public bool DrawBottomLine = true;

        public UiEquipRowView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        public void SetContent(string slotText, string slotEn, string itemName)
        {
            SlotText = slotText ?? ""; SlotEn = slotEn ?? ""; ItemName = string.IsNullOrEmpty(itemName) ? "-" : itemName;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float tile = Math.Min(Ui.SF(38), Math.Max(Ui.SF(16), Height - Ui.SF(4)));
            var ir = new RectangleF(Ui.SF(8), (Height - tile) / 2f, tile, tile);
            Ui.FillRound(g, ir, Ui.SF(11), IconBack);
            UiIcon.Draw(g, IconName, new RectangleF(ir.X + tile * 0.24f, ir.Y + tile * 0.24f, tile * 0.52f, tile * 0.52f), IconFore, 1.8f);

            float tx = Ui.SF(58);
            var sf = Ui.Font(10.5f, true);
            // 行高会随窗口高度缩放（最小窗口时约 44px）：两行文字按可用高度整体垂直居中并自动缩小字号，
            // 避免物品名下半被行底裁掉。
            float slotH = Math.Max(Ui.SF(14), sf.GetHeight(g));
            float gap = Ui.SF(2);
            float[] nameSizes = { 14.5f, 14f, 13.5f, 13f, 12.5f, 12f, 11.5f };
            Font nf = Ui.Font(nameSizes[nameSizes.Length - 1], true);
            float nameH = nf.GetHeight(g);
            foreach (float sz in nameSizes)
            {
                var f = Ui.Font(sz, true);
                float fh = f.GetHeight(g);
                if (slotH + gap + fh <= Height - Ui.SF(2)) { nf = f; nameH = fh; break; }
            }
            if (slotH + gap + nameH > Height - Ui.SF(2))
            {
                // 极窄行：进一步压缩行距，仍保证文字完整落在控件内
                float avail = Math.Max(Ui.SF(14), Height - Ui.SF(2));
                float k = avail / Math.Max(1f, slotH + gap + nameH);
                slotH *= k; gap *= k; nameH *= k;
            }
            float top = Math.Max(Ui.SF(1), (Height - (slotH + gap + nameH)) / 2f);
            float slotFontH = Math.Max(slotH, Ui.SF(14));
            var slotRect = new RectangleF(tx, top + (slotH - slotFontH) / 2f, Math.Max(Ui.SF(10), Width - tx - Ui.SF(4)), slotFontH);
            Ui.DrawText(g, SlotText ?? "", sf, Ui.Hex("#8F9C96"), slotRect, Ui.LeftMid);
            float sw = Ui.TextWidth(SlotText ?? "", sf);
            if (!string.IsNullOrEmpty(SlotEn))
            {
                float enX = tx + sw + Ui.SF(6);
                var enRect = new RectangleF(enX, top + (slotH - slotFontH) / 2f, Math.Max(Ui.SF(10), Width - enX - Ui.SF(4)), slotFontH);
                Ui.DrawTextEllipsis(g, SlotEn, Ui.Font(9f, true, true), Ui.Hex("#B0BBB5"), enRect, Ui.LeftMid);
            }
            var nameRect = new RectangleF(tx, top + slotH + gap, Math.Max(Ui.SF(10), Width - tx - Ui.SF(2)), Math.Max(nameH, nf.GetHeight(g)));
            Ui.DrawTextEllipsis(g, ItemName ?? "-", nf, Ui.Ink, nameRect, Ui.LeftMid);
            if (DrawBottomLine) Ui.HLine(g, 0, Width, Height - 0.5f, Ui.RowLine);
        }
    }

    /// <summary>顶栏下拉菜单皮肤（白底 + 圆角感 + 绿色勾选/悬停）。</summary>
    internal class UiMenuRenderer : ToolStripProfessionalRenderer
    {
        public UiMenuRenderer() : base(new UiMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Color.White)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Ui.DrawRound(e.Graphics, new RectangleF(0.5f, 0.5f, e.ToolStrip.Width - 1f, e.ToolStrip.Height - 1f), Ui.SF(6), Ui.Line, 1f);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            var r = new RectangleF(3, 0, item.Width - 6, item.Height);
            if (item.Selected || item.Pressed)
            {
                Ui.FillRound(e.Graphics, r, Ui.SF(5), Ui.Hex("#EDF5F0"));
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ui.Ink : Ui.DisabledText;
            if (e.Item is ToolStripMenuItem mi && !(e.Item is ToolStripSeparator))
            {
                // 菜单项字号统一 12.5px
                e.TextFont = Ui.Font(12.5f, false, false);
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Ui.HLine(e.Graphics, 8, e.Item.Width - 8, e.Item.Height / 2f, Ui.Line2);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            UiIcon.Draw(g, "check", new RectangleF(e.ImageRectangle.X + 1, e.ImageRectangle.Y + 1, 12, 12), Ui.Accent, 2.6f);
        }
    }

    internal class UiMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.White; } }
        public override Color ImageMarginGradientBegin { get { return Color.White; } }
        public override Color ImageMarginGradientMiddle { get { return Color.White; } }
        public override Color ImageMarginGradientEnd { get { return Color.White; } }
        public override Color MenuBorder { get { return Ui.Line; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Ui.Hex("#EDF5F0"); } }
        public override Color MenuItemSelectedGradientBegin { get { return Ui.Hex("#EDF5F0"); } }
        public override Color MenuItemSelectedGradientEnd { get { return Ui.Hex("#EDF5F0"); } }
        public override Color SeparatorDark { get { return Ui.Line2; } }
        public override Color SeparatorLight { get { return Ui.Line2; } }
        public override Color CheckBackground { get { return Color.Transparent; } }
        public override Color CheckSelectedBackground { get { return Color.Transparent; } }
        public override Color CheckPressedBackground { get { return Color.Transparent; } }
    }
}
