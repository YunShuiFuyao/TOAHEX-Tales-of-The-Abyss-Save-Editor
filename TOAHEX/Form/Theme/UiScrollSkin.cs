using System;
using System.Drawing;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>统一滚动条皮肤：所有可滚动控件（Panel/ListBox/DataGridView）都盖住原生滚动条，
    /// 用与 UiCheckList 相同的细圆角滑块（轨道 #F3EFE6、滑块 #C9D3CC、拖动 #9FB5A8，无箭头）。</summary>
    public static class UiScrollSkin
    {
        public static readonly Color TrackColor = Ui.Hex("#F7F4EE");   // 近白细滚道，避免与页面米灰边距混淆
        public static readonly Color ThumbColor = Ui.Hex("#C9D3CC");
        public static readonly Color ThumbActiveColor = Ui.Hex("#9FB5A8");

        private const string OverlayName = "uiScrollSkinOverlay";

        public static void Apply(Control target)
        {
            if (target == null) return;
            if (target.Parent == null)
            {
                // 构建期 Apply 可能早于 Controls.Add：等挂上父容器后再补装
                EventHandler onParent = null;
                onParent = (s, e) =>
                {
                    if (target.Parent == null) return;
                    target.ParentChanged -= onParent;
                    Apply(target);
                };
                target.ParentChanged += onParent;
                return;
            }
            foreach (Control c in target.Parent.Controls)
                if (c.Name == OverlayName && ReferenceEquals(c.Tag, target)) return;

            var ov = new UiScrollOverlay { Target = target, Name = OverlayName, Tag = target, BackColor = Color.White };
            target.Parent.Controls.Add(ov);
            ov.BringToFront();
            target.LocationChanged += (s, e) => ov.Sync();
            target.SizeChanged += (s, e) => ov.Sync();
            target.VisibleChanged += (s, e) => ov.Sync();   // 构建期页面不可见，切页后才显示
            target.EnabledChanged += (s, e) => ov.Invalidate();
            target.Layout += (s, e) => ov.SyncVisibility();   // AutoScrollMinSize 变化不会触发 SizeChanged
            target.MouseWheel += (s, e) => { try { ov.BeginInvoke(new Action(ov.Invalidate)); } catch { } };
            target.KeyDown += (s, e) => { try { ov.BeginInvoke(new Action(ov.Invalidate)); } catch { } };
            var sc = target as ScrollableControl;
            if (sc != null) sc.Scroll += (s, e) => ov.SyncVisibility();
            var lb = target as ListBox;
            if (lb != null) lb.DrawItem += (s, e) => ov.SyncVisibility();
            var dgv = target as DataGridView;
            if (dgv != null)
            {
                dgv.Scroll += (s, e) => ov.SyncVisibility();
                dgv.RowsAdded += (s, e) => ov.SyncVisibility();
                dgv.RowsRemoved += (s, e) => ov.SyncVisibility();
            }
            ov.Sync();
        }

        private sealed class UiScrollOverlay : Control
        {
            public Control Target;
            private bool _drag;
            private int _grabDy;
            private int _lastPos = -1;

            public UiScrollOverlay()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Color.White;
                TabStop = false;
            }

            public void Sync()
            {
                if (Target == null || Target.Parent == null || Target.Parent != Parent)
                {
                    Visible = false;
                    return;
                }
                int barW = SystemInformation.VerticalScrollBarWidth;
                SetBounds(Target.Right - barW, Target.Top, barW, Target.Height);
                BringToFront();
                SyncVisibility();
            }

            private struct ScrollState
            {
                public int Pos, Max, View, Content;
            }

            private ScrollState State()
            {
                var st = new ScrollState();
                if (Target is DataGridView dgv)
                {
                    int rows = dgv.RowCount;
                    int view = Math.Max(1, dgv.DisplayedRowCount(false));
                    st.View = view;
                    st.Content = rows;
                    st.Max = Math.Max(0, rows - view);
                    st.Pos = Math.Max(0, Math.Min(st.Max, dgv.FirstDisplayedScrollingRowIndex));
                }
                else if (Target is ListBox lb)
                {
                    int itemH = Math.Max(1, lb.ItemHeight);
                    st.Content = lb.Items.Count;
                    st.View = Math.Max(1, lb.ClientSize.Height / itemH);
                    st.Max = Math.Max(0, st.Content - st.View);
                    st.Pos = Math.Max(0, Math.Min(st.Max, lb.TopIndex));
                }
                else if (Target is ScrollableControl sc)
                {
                    int view = sc.ClientSize.Height;
                    int content = sc.DisplayRectangle.Height;
                    st.View = Math.Max(1, view);
                    st.Content = Math.Max(1, content);
                    st.Max = Math.Max(0, content - view);
                    st.Pos = Math.Max(0, Math.Min(st.Max, -sc.AutoScrollPosition.Y));
                }
                return st;
            }

            /// <summary>统一切换可见性：仅在状态真正变化时改 Visible，避免隐藏/显示触发宿主重绘死循环。</summary>
            public void SyncVisibility()
            {
                if (Target == null || Target.Parent == null || Target.Parent != Parent)
                {
                    if (Visible) Visible = false;
                    return;
                }
                bool show = Target.Visible && State().Max > 0;
                if (show != Visible)
                {
                    Visible = show;
                    _lastPos = -1;
                    if (show) Invalidate();
                    return;
                }
                if (!show) return;
                // 仅在滚动位置真正变化时重绘滑块；DrawItem 每次都 Invalidate 会与 WS_EX_TRANSPARENT 形成重绘死循环
                int pos = State().Pos;
                if (pos != _lastPos) { _lastPos = pos; Invalidate(); }
            }

            private Rectangle TrackRect()
            {
                // 细滚道（4px），靠近右边缘，视觉不占内容区
                int w = Ui.S(4);
                return new Rectangle(Width - w - Ui.S(2), Ui.S(3), w, Math.Max(1, Height - Ui.S(6)));
            }

            private Rectangle ThumbRect(ScrollState st)
            {
                var tr = TrackRect();
                if (st.Max <= 0) return Rectangle.Empty;
                int th = Math.Max(Ui.S(24), (int)Math.Round(tr.Height * (double)st.View / Math.Max(1, st.Content)));
                if (th > tr.Height) th = tr.Height;
                int ty = tr.Y + (int)Math.Round((tr.Height - th) * (st.Pos / (double)st.Max));
                return new Rectangle(tr.X, ty, tr.Width, th);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                // 清屏色必须与控件内容底色一致：DataGridView 用 BackgroundColor（其 BackColor 会继承父容器 Paper 色），
                // 否则背包页会在白卡上画出一条米色竖槽，与其他页面滚动条不一致。
                Color clearColor = Color.White;
                if (Target is DataGridView dgvClear) clearColor = dgvClear.BackgroundColor;
                else if (Target != null && Target.BackColor != Color.Empty) clearColor = Target.BackColor;
                g.Clear(clearColor);
                var st = State();
                if (st.Max <= 0 || !Target.Visible) return;
                _lastPos = st.Pos;   // 可见性只在 SyncVisibility 中切换，避免 OnPaint 内反复隐藏触发重绘循环
                var tr = TrackRect();
                Ui.FillRound(g, tr, Ui.SF(3), TrackColor);
                var th = ThumbRect(st);
                if (!th.IsEmpty) Ui.FillRound(g, th, Ui.SF(3), _drag ? ThumbActiveColor : ThumbColor);
            }

            private void SetScroll(int newPos)
            {
                var st = State();
                newPos = Math.Max(0, Math.Min(st.Max, newPos));
                if (Target is DataGridView dgv)
                {
                    if (newPos != dgv.FirstDisplayedScrollingRowIndex) dgv.FirstDisplayedScrollingRowIndex = newPos;
                }
                else if (Target is ListBox lb)
                {
                    if (newPos != lb.TopIndex) lb.TopIndex = newPos;
                }
                else if (Target is ScrollableControl sc)
                {
                    var cur = sc.AutoScrollPosition;
                    sc.AutoScrollPosition = new Point(cur.X, -newPos);
                }
                Invalidate();
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                var st = State();
                int step = (Target is DataGridView || Target is ListBox) ? 3 : Ui.S(36);
                SetScroll(st.Pos - Math.Sign(e.Delta) * step);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                var st = State();
                var tr = TrackRect();
                var th = ThumbRect(st);
                if (th.IsEmpty) return;
                // 交互热区放宽到右侧 12px（视觉滚道仍只有 4px），避免拖动/点击难以命中
                int hitX = Width - Ui.S(12);
                if (e.X >= hitX && e.Y >= th.Y - Ui.S(4) && e.Y <= th.Bottom + Ui.S(4))
                {
                    _drag = true;
                    _grabDy = e.Y - th.Y;
                    Capture = true;
                    Invalidate();
                }
                else if (e.X >= hitX)
                {
                    double ratio = Math.Max(0.0, Math.Min(1.0, (e.Y - tr.Y - th.Height / 2.0) / Math.Max(1, tr.Height - th.Height)));
                    SetScroll((int)Math.Round(st.Max * ratio));
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                if (!_drag) return;
                var st = State();
                var tr = TrackRect();
                var th = ThumbRect(st);
                // 注意必须转 double：整数相除会把 0.x 截断成 0，表现为"滑块完全拖不动"（滚道点击因分子含 x.0 不受影响）
                double ratio = Math.Max(0.0, Math.Min(1.0, (e.Y - tr.Y - _grabDy) / (double)Math.Max(1, tr.Height - th.Height)));
                SetScroll((int)Math.Round(st.Max * ratio));
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (_drag) { _drag = false; Capture = false; Invalidate(); }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (!_drag) Invalidate();
            }
        }
    }
}
