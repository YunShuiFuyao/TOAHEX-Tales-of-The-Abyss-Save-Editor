using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 小窗口分页/分区切换条：文件卡片或列表内容超出可视区时，用它按页切换而不是只靠滚动条。
    /// 左侧箭头 = 上一页，右侧箭头 = 下一页，中间显示「当前页/总页数 + 页名」。
    /// </summary>
    public class UiPager : Control
    {
        public string[] Labels;
        public int PageCount = 1;
        private int _pageIndex;
        private int _hover; // 0 none, 1 left, 2 right
        public event EventHandler PageChanged;

        public UiPager()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Paper;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        public int PageIndex
        {
            get { return _pageIndex; }
            set
            {
                int v = Math.Max(0, Math.Min(Math.Max(0, PageCount - 1), value));
                if (_pageIndex == v) return;
                _pageIndex = v;
                Invalidate();
            }
        }

        public void Configure(string[] labels, int pageCount, int pageIndex)
        {
            Labels = labels;
            PageCount = Math.Max(1, pageCount);
            _pageIndex = Math.Max(0, Math.Min(PageCount - 1, pageIndex));
            Invalidate();
        }

        private RectangleF LeftRect { get { return new RectangleF(Ui.SF(2), 0, Ui.SF(34), Height); } }
        private RectangleF RightRect { get { return new RectangleF(Width - Ui.SF(36), 0, Ui.SF(34), Height); } }

        private string CenterText()
        {
            string lab = (Labels != null && _pageIndex < Labels.Length) ? (Labels[_pageIndex] ?? "") : "";
            string pos = (_pageIndex + 1) + "/" + PageCount;
            return string.IsNullOrEmpty(lab) ? pos : pos + "  " + lab;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var track = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Ui.FillRound(g, track, Ui.SF(10), Ui.Hex("#F4F1E8"));
            Ui.DrawRound(g, track, Ui.SF(10), Ui.Hex("#E6E0D2"), 1f);
            bool canL = _pageIndex > 0;
            bool canR = _pageIndex < PageCount - 1;
            Color cL = canL ? (_hover == 1 ? Ui.Accent : Ui.Ink2) : Ui.Hex("#C3C9C3");
            Color cR = canR ? (_hover == 2 ? Ui.Accent : Ui.Ink2) : Ui.Hex("#C3C9C3");
            DrawChevron(g, LeftRect, true, cL);
            DrawChevron(g, RightRect, false, cR);
            var tr = new RectangleF(Ui.SF(38), 0, Math.Max(10, Width - Ui.SF(76)), Height);
            Ui.DrawText(g, CenterText(), Ui.Font(12f, true), Ui.Ink, tr, Ui.CenterMid);
        }

        private static void DrawChevron(Graphics g, RectangleF r, bool left, Color c)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, s = Ui.SF(5);
            using (var pen = new Pen(c, Math.Max(1.6f, Ui.SF(1.8f))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (left)
                    g.DrawLines(pen, new[] { new PointF(cx + s * 0.5f, cy - s), new PointF(cx - s * 0.5f, cy), new PointF(cx + s * 0.5f, cy + s) });
                else
                    g.DrawLines(pen, new[] { new PointF(cx - s * 0.5f, cy - s), new PointF(cx + s * 0.5f, cy), new PointF(cx - s * 0.5f, cy + s) });
            }
        }

        private int Hit(Point p)
        {
            if (LeftRect.Contains(p)) return 1;
            if (RightRect.Contains(p)) return 2;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(e.Location);
            if (h != _hover) { _hover = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != 0) { _hover = 0; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int h = Hit(e.Location);
            int next = _pageIndex;
            if (h == 1) next--;
            else if (h == 2) next++;
            else return;
            if (next < 0 || next >= PageCount || next == _pageIndex) return;
            _pageIndex = next;
            Invalidate();
            var ev = PageChanged;
            if (ev != null) { try { ev(this, EventArgs.Empty); } catch { } }
        }
    }
}
