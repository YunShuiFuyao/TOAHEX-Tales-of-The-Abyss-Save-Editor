using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>自绘勾选列表：完全自绘 + 双缓冲，避免原生 CheckedListBox 悬停重绘闪烁。保留 Items/GetItemChecked/SetItemChecked/ItemCheck 接口。</summary>
    public class UiCheckList : Control
    {
        public sealed class ItemCollection
        {
            private readonly UiCheckList _owner;
            private readonly List<string> _items = new List<string>();
            internal ItemCollection(UiCheckList owner) { _owner = owner; }
            public int Count { get { return _items.Count; } }
            public string this[int index]
            {
                get { return _items[index]; }
                set { if (index >= 0 && index < _items.Count) { _items[index] = value ?? ""; _owner.Invalidate(); } }
            }
            public void Clear()
            {
                _items.Clear();
                _owner._checked.Clear();
                _owner._selectedIndex = -1;
                _owner._hover = -1;
                _owner._scroll = 0;
                _owner.Invalidate();
            }
            public int Add(string text) { return Add((object)text, false); }
            public int Add(object item) { return Add(item, false); }
            public int Add(object item, bool isChecked)
            {
                _items.Add(Convert.ToString(item) ?? "");
                _owner._checked.Add(isChecked);
                _owner.ClampScroll();
                _owner.Invalidate();
                return _items.Count - 1;
            }
            internal string Get(int index) { return index >= 0 && index < _items.Count ? _items[index] : null; }
        }

        private readonly List<bool> _checked = new List<bool>();
        private readonly ItemCollection _items;
        private Image[] _itemIcons;
        private Image[] _scaledIcons;
        private Image[] _scaledSrc;
        private int _scaledPx = -1;
        private int _hover = -1, _selectedIndex = -1, _scroll;
        private bool _dragThumb;
        private int _dragGrabDy;

        public bool CheckOnClick { get; set; } = true;
        public ItemCollection Items { get { return _items; } }

        /// <summary>行图标（按项索引，空位/越界不画）。需在列表项重建后重新赋值。</summary>
        public Image[] ItemIcons
        {
            get { return _itemIcons; }
            set { _itemIcons = value; _scaledIcons = null; _scaledSrc = null; _scaledPx = -1; Invalidate(); }
        }

        public event ItemCheckEventHandler ItemCheck;
        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int idx = (value < 0 || value >= _items.Count) ? -1 : value;
                if (idx == _selectedIndex) return;
                _selectedIndex = idx;
                if (idx >= 0) EnsureVisible(idx);
                Invalidate();
                var h = SelectedIndexChanged;
                if (h != null) { try { h(this, EventArgs.Empty); } catch { } }
            }
        }

        private int RowHeight { get { return Math.Max(Ui.S(24), Ui.S(30)); } }
        private int ContentHeight { get { return _items.Count * RowHeight; } }
        private int ViewHeight { get { return Math.Max(0, ClientSize.Height); } }
        private int MaxScroll { get { return Math.Max(0, ContentHeight - ViewHeight); } }
        private int ScrollBarReserve { get { return MaxScroll > 0 ? Ui.S(12) : 0; } }

        public UiCheckList()
        {
            _items = new ItemCollection(this);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Color.White;
            ForeColor = Ui.Ink;
            TabStop = true;
        }

        public void SetItemChecked(int index, bool value)
        {
            if (index < 0 || index >= _checked.Count) return;
            bool cur = _checked[index];
            if (cur == value) return;
            CheckState oldState = cur ? CheckState.Checked : CheckState.Unchecked;
            CheckState newState = value ? CheckState.Checked : CheckState.Unchecked;
            var h = ItemCheck;
            if (h != null) { try { h(this, new ItemCheckEventArgs(index, newState, oldState)); } catch { } }
            _checked[index] = value;
            InvalidateRow(index);
        }

        public bool GetItemChecked(int index)
        {
            return index >= 0 && index < _checked.Count && _checked[index];
        }

        private void ClampScroll()
        {
            int max = MaxScroll;
            if (_scroll < 0) _scroll = 0;
            if (_scroll > max) _scroll = max;
        }

        private void EnsureVisible(int idx)
        {
            int rowH = RowHeight;
            int top = idx * rowH, bottom = top + rowH;
            if (top < _scroll) _scroll = top;
            else if (bottom > _scroll + ViewHeight) _scroll = bottom - ViewHeight;
            ClampScroll();
        }

        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= _items.Count || !IsHandleCreated) return;
            int rowH = RowHeight;
            var r = new Rectangle(0, idx * rowH - _scroll, ClientSize.Width, rowH);
            if (r.Width <= 0 || r.Height <= 0) return;
            if (r.IntersectsWith(ClientRectangle)) Invalidate(r);
        }

        private int IndexAt(Point p)
        {
            if (p.Y < 0 || p.Y >= ClientSize.Height) return -1;
            if (p.X >= ClientSize.Width - ScrollBarReserve && MaxScroll > 0) return -1;
            int idx = (p.Y + _scroll) / RowHeight;
            return (idx >= 0 && idx < _items.Count) ? idx : -1;
        }

        private void ToggleRow(int idx)
        {
            if (idx < 0 || idx >= _items.Count) return;
            SetItemChecked(idx, !GetItemChecked(idx));
        }

        // ---------- 滚轮 / 滚动条 ----------
        private Rectangle TrackRect()
        {
            int w = Ui.S(6);
            return new Rectangle(ClientSize.Width - w - Ui.S(3), Ui.S(3), w, Math.Max(1, ClientSize.Height - Ui.S(6)));
        }

        private Rectangle ThumbRect()
        {
            var tr = TrackRect();
            int max = MaxScroll;
            if (max <= 0) return Rectangle.Empty;
            int content = Math.Max(1, ContentHeight);
            int th = Math.Max(Ui.S(24), (int)Math.Round(tr.Height * (double)ViewHeight / content));
            if (th > tr.Height) th = tr.Height;
            int ty = tr.Y + (int)Math.Round((tr.Height - th) * (_scroll / (double)max));
            return new Rectangle(tr.X, ty, tr.Width, th);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (MaxScroll <= 0) return;
            int step = RowHeight * 3;
            _scroll -= Math.Sign(e.Delta) * step;
            ClampScroll();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragThumb)
            {
                var tr = TrackRect();
                var th = ThumbRect();
                int span = Math.Max(1, tr.Height - th.Height);
                int max = MaxScroll;
                int y = e.Y - tr.Y - _dragGrabDy;
                double ratio = Math.Max(0.0, Math.Min(1.0, y / (double)span));
                _scroll = (int)Math.Round(max * ratio);
                ClampScroll();
                Invalidate();
                return;
            }
            int idx = IndexAt(e.Location);
            if (idx != _hover)
            {
                int old = _hover;
                _hover = idx;
                InvalidateRow(old);
                InvalidateRow(idx);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { int old = _hover; _hover = -1; InvalidateRow(old); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            try { Focus(); } catch { }
            if (MaxScroll > 0 && e.X >= ClientSize.Width - ScrollBarReserve - Ui.S(3))
            {
                var tr = TrackRect();
                var th = ThumbRect();
                if (!th.IsEmpty)
                {
                    if (th.Contains(e.Location)) _dragGrabDy = e.Y - th.Y;
                    else
                    {
                        int max = MaxScroll;
                        double ratio = Math.Max(0.0, Math.Min(1.0, (e.Y - tr.Y - th.Height / 2.0) / Math.Max(1, tr.Height - th.Height)));
                        _scroll = (int)Math.Round(max * ratio);
                        ClampScroll();
                        _dragGrabDy = th.Height / 2;
                        Invalidate();
                    }
                    _dragThumb = true;
                }
                return;
            }
            int idx = IndexAt(e.Location);
            if (idx >= 0)
            {
                SelectedIndex = idx;
                if (CheckOnClick) ToggleRow(idx);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragThumb = false;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_items.Count == 0) return;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                int cur = _selectedIndex;
                int next = e.KeyCode == Keys.Down ? Math.Min(_items.Count - 1, cur + 1) : Math.Max(0, cur - 1);
                if (cur < 0) next = 0;
                SelectedIndex = next;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space && _selectedIndex >= 0)
            {
                ToggleRow(_selectedIndex);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.PageDown || e.KeyCode == Keys.PageUp)
            {
                int rows = Math.Max(1, ViewHeight / RowHeight - 1);
                int next = _selectedIndex + (e.KeyCode == Keys.PageDown ? rows : -rows);
                if (next < 0) next = 0;
                if (next >= _items.Count) next = _items.Count - 1;
                SelectedIndex = next;
                e.Handled = true;
            }
        }

        private void PrepareIcons(int px)
        {
            if (_scaledIcons != null && _scaledPx == px && ReferenceEquals(_scaledSrc, _itemIcons)) return;
            _scaledSrc = _itemIcons;
            _scaledPx = px;
            int n = _itemIcons != null ? _itemIcons.Length : 0;
            _scaledIcons = new Image[n];
            for (int i = 0; i < n; i++)
            {
                var src = _itemIcons[i];
                if (src == null) continue;
                try
                {
                    var bmp = new Bitmap(px, px);
                    using (var g2 = Graphics.FromImage(bmp))
                    {
                        g2.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g2.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g2.DrawImage(src, 0, 0, px, px);
                    }
                    _scaledIcons[i] = bmp;
                }
                catch { }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int rowH = RowHeight;
            int reserve = ScrollBarReserve;
            int contentW = Math.Max(1, ClientSize.Width - reserve);
            using (var bb = new SolidBrush(BackColor)) g.FillRectangle(bb, ClientRectangle);

            int first = Math.Max(0, _scroll / rowH);
            int last = Math.Min(_items.Count - 1, (_scroll + ClientSize.Height) / rowH + 1);
            float iconPx = Ui.SF(22);
            int iconPxInt = Math.Max(1, (int)Math.Round(iconPx));
            PrepareIcons(iconPxInt);
            var textFont = Ui.Font(12.5f);
            for (int i = first; i <= last; i++)
            {
                int y = i * rowH - _scroll;
                var b = new Rectangle(0, y, contentW, rowH);
                bool hover = (i == _hover);
                bool check = GetItemChecked(i);
                bool en = Enabled;
                var rowR = new RectangleF(b.X, b.Y, b.Width, b.Height);
                if (hover) Ui.FillRound(g, RectangleF.Inflate(rowR, -Ui.SF(2), -Ui.SF(1)), Ui.SF(7), Ui.Hex("#F3F9F5"));

                float box = Ui.SF(16);
                var br = new RectangleF(b.X + Ui.SF(4), b.Y + (b.Height - box) / 2f, box, box);
                if (check)
                {
                    Ui.FillRound(g, br, Ui.SF(5), en ? Ui.SwitchOn : Ui.Hex("#B5C3BA"));
                    UiIcon.Draw(g, "check", new RectangleF(br.X + box * 0.22f, br.Y + box * 0.24f, box * 0.56f, box * 0.5f), Color.White, 2.6f);
                }
                else
                {
                    Ui.FillRound(g, br, Ui.SF(5), Color.White);
                    Ui.DrawRound(g, br, Ui.SF(5), hover ? Ui.Hex("#B9C9BF") : Ui.Hex("#D5DBD5"), 1.2f);
                }
                string text = _items.Get(i) ?? "";
                Color tc = !en ? Ui.DisabledText : (check ? Ui.Ink : Ui.Hex("#2A3831"));
                float tx = br.Right + Ui.SF(8);
                if (_scaledIcons != null && i < _scaledIcons.Length && _scaledIcons[i] != null)
                {
                    var ir = new RectangleF(tx, b.Y + (b.Height - iconPx) / 2f, iconPx, iconPx);
                    g.DrawImage(_scaledIcons[i], ir);
                    tx = ir.Right + Ui.SF(6);
                }
                var tr = new RectangleF(tx, b.Y, Math.Max(Ui.SF(10), b.Right - tx - Ui.SF(2)), b.Height);
                Ui.DrawTextEllipsis(g, text, textFont, tc, tr, Ui.LeftMid);
            }

            if (reserve > 0)
            {
                var track = TrackRect();
                Ui.FillRound(g, track, Ui.SF(3), UiScrollSkin.TrackColor);
                var thumb = ThumbRect();
                if (!thumb.IsEmpty) Ui.FillRound(g, thumb, Ui.SF(3), _dragThumb ? UiScrollSkin.ThumbActiveColor : UiScrollSkin.ThumbColor);
            }
        }
    }

    /// <summary>双缓冲 DataGridView：消除自绘行在悬停/缩放时的残影与闪烁。</summary>
    public class UiDataGridView : DataGridView
    {
        public UiDataGridView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            try { Invalidate(); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            // 背景统一由双缓冲 OnPaint/PaintBackground 覆盖，屏蔽原生擦背景避免闪白与残影
            if (m.Msg == 0x0014) { m.Result = (IntPtr)1; return; }
            base.WndProc(ref m);
        }
    }

    /// <summary>DataGridView 主题化：无系统边框、表头/行/选中/下拉箭头全部自绘（保留原有数据绑定与编辑逻辑）。</summary>
    internal static class UiGridSkin
    {
        private static readonly ConditionalWeakTable<DataGridView, object> _extraHooked = new ConditionalWeakTable<DataGridView, object>();

        public static void Apply(DataGridView dgv)
        {
            if (dgv == null) return;
            dgv.SuspendLayout();
            dgv.EnableHeadersVisualStyles = false;
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Color.White;
            dgv.BackColor = Color.White;   // 显式白色：否则会继承 UiCard 的 Paper 底色，滚动条覆盖层清屏后成一条米色竖槽
            dgv.GridColor = Ui.Hex("#F3EFE6");
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.None;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.MultiSelect = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.ShowCellToolTips = true;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = Ui.S(38);
            dgv.RowTemplate.Height = Ui.S(34);
            dgv.Font = Ui.Font(12f);
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Ui.Label;
            dgv.ColumnHeadersDefaultCellStyle.Font = Ui.Font(11f, true);
            dgv.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(Ui.S(6), 0, 0, 0);
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.White;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = Ui.Label;
            dgv.DefaultCellStyle.BackColor = Color.White;
            dgv.DefaultCellStyle.ForeColor = Ui.Ink;
            dgv.DefaultCellStyle.SelectionBackColor = Ui.Hex("#EEF5F1");
            dgv.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            dgv.DefaultCellStyle.Padding = new Padding(Ui.S(8), 0, Ui.S(4), 0);
            dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.White;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = Ui.Hex("#EEF5F1");
            dgv.CellPainting -= GridCellPainting;
            dgv.CellPainting += GridCellPainting;
            dgv.CellMouseEnter -= GridCellMouseEnter;
            dgv.CellMouseEnter += GridCellMouseEnter;
            dgv.CellMouseLeave -= GridCellMouseLeave;
            dgv.CellMouseLeave += GridCellMouseLeave;
            // 让 DataGridView 走双缓冲（非 UiDataGridView 实例也尽量开启），消除自绘行的残影/闪烁
            try
            {
                var dbProp = typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (dbProp != null) dbProp.SetValue(dgv, true, null);
            }
            catch { }
            if (!_extraHooked.TryGetValue(dgv, out _))
            {
                _extraHooked.Add(dgv, new object());
                dgv.Resize += (s, e) => { try { dgv.Invalidate(); } catch { } };
                dgv.Scroll += (s, e) => { try { dgv.Invalidate(); } catch { } };
                dgv.MouseLeave += (s, e) =>
                {
                    try
                    {
                        if (dgv.Tag is int && (int)dgv.Tag >= 0)
                        {
                            int old = (int)dgv.Tag;
                            dgv.Tag = -1;
                            InvalidateRows(dgv, old, -1);
                        }
                    }
                    catch { }
                };
            }
            dgv.ResumeLayout();
        }

        private static void GridCellMouseEnter(object sender, DataGridViewCellEventArgs e)
        {
            var dgv = (DataGridView)sender;
            if (e.RowIndex < 0) return;
            int old = dgv.Tag is int ? (int)dgv.Tag : -1;
            if (old == e.RowIndex) return;
            dgv.Tag = e.RowIndex;
            InvalidateRows(dgv, old, e.RowIndex);
        }

        private static void GridCellMouseLeave(object sender, DataGridViewCellEventArgs e)
        {
            var dgv = (DataGridView)sender;
            int old = dgv.Tag is int ? (int)dgv.Tag : -1;
            if (old >= 0) { dgv.Tag = -1; InvalidateRows(dgv, old, -1); }
        }

        private static void InvalidateRows(DataGridView dgv, int a, int b)
        {
            try
            {
                // 重绘整行并在上下各扩 2px，连同行间分隔带一起覆盖，避免悬停切换时留下浅色字纹残影
                foreach (int idx in new[] { a, b })
                {
                    if (idx < 0 || idx >= dgv.RowCount) continue;
                    var r = dgv.GetRowDisplayRectangle(idx, false);
                    if (r.Width <= 0 || r.Height <= 0) { dgv.InvalidateRow(idx); continue; }
                    var inv = new Rectangle(r.X, r.Y - 2, r.Width, r.Height + 4);
                    dgv.Invalidate(inv);
                }
            }
            catch
            {
                try
                {
                    if (a >= 0 && a < dgv.RowCount) dgv.InvalidateRow(a);
                    if (b >= 0 && b < dgv.RowCount) dgv.InvalidateRow(b);
                }
                catch { }
            }
        }

        private static void GridCellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            var dgv = (DataGridView)sender;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 表头
            if (e.RowIndex == -1)
            {
                // 高 DPI 下原生表头文字会比 e.CellBounds 略高，若只填 e.CellBounds，
                // 上方会残留一条被裁切的 ClearType 文字（用户反馈的「下半错位淡字」）。
                // 向上/左右多擦几像素，盖住原生残影，再画我们的自绘表头。
                var erase = new RectangleF(e.CellBounds.X - Ui.SF(4), e.CellBounds.Y - Ui.SF(6),
                                           e.CellBounds.Width + Ui.SF(8), e.CellBounds.Height + Ui.SF(6));
                using (var b = new SolidBrush(Color.White)) g.FillRectangle(b, Rectangle.Round(erase));
                string txt = Convert.ToString(e.FormattedValue) ?? "";
                var tr = new RectangleF(e.CellBounds.X + Ui.SF(8), e.CellBounds.Y, e.CellBounds.Width - Ui.SF(12), e.CellBounds.Height - 1);
                Ui.DrawTextEllipsis(g, txt, Ui.Font(11f, true), Ui.Label, tr, Ui.LeftMid);
                Ui.HLine(g, e.CellBounds.Left, e.CellBounds.Right, e.CellBounds.Bottom - 1, Ui.Line);
                e.Handled = true;
                return;
            }
            if (e.ColumnIndex < 0 || e.ColumnIndex >= dgv.ColumnCount) return;
            // 正在编辑的单元格交给系统绘制（编辑框保持可用）
            if (dgv.IsCurrentCellInEditMode && e.RowIndex == dgv.CurrentCell.RowIndex && e.ColumnIndex == dgv.CurrentCell.ColumnIndex)
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.ContentForeground | DataGridViewPaintParts.Focus);
                e.Handled = true;
                return;
            }

            DataGridViewCell cell = dgv.Rows[e.RowIndex].Cells[e.ColumnIndex];
            bool selectedRow = dgv.Rows[e.RowIndex].Selected;
            int hoverRow = dgv.Tag is int ? (int)dgv.Tag : -1;
            Color bg = selectedRow ? Ui.Hex("#EEF5F1") : (e.RowIndex == hoverRow ? Ui.Hex("#FAF8F1") : Color.White);
            // 横向多盖 1px，覆盖列缝隙；上/下各多盖 1px，清掉高 DPI 下残留在行边界的原生 ClearType 字纹
            var fillR = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width + 1, e.CellBounds.Height);
            using (var b = new SolidBrush(bg)) g.FillRectangle(b, fillR);
            Ui.HLine(g, e.CellBounds.Left + Ui.SF(2), e.CellBounds.Right - Ui.SF(2), e.CellBounds.Bottom - 1, Ui.Hex("#F3EFE6"));

            // 图片列（道具/装备图标）：按单元格可用尺寸等比缩放居中绘制
            if (cell is DataGridViewImageCell || cell.OwningColumn is DataGridViewImageColumn)
            {
                var img = cell.Value as Image;
                if (img != null)
                {
                    int pad = Math.Max(1, Ui.S(4));
                    int availW = e.CellBounds.Width - pad * 2;
                    int availH = e.CellBounds.Height - pad * 2;
                    if (availW > 0 && availH > 0)
                    {
                        float scale = Math.Min((float)availW / img.Width, (float)availH / img.Height);
                        int dw = Math.Max(1, (int)Math.Round(img.Width * scale));
                        int dh = Math.Max(1, (int)Math.Round(img.Height * scale));
                        int dx = e.CellBounds.X + (e.CellBounds.Width - dw) / 2;
                        int dy = e.CellBounds.Y + (e.CellBounds.Height - dh) / 2;
                        var oldInterp = g.InterpolationMode;
                        var oldOffset = g.PixelOffsetMode;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(img, new Rectangle(dx, dy, dw, dh));
                        g.InterpolationMode = oldInterp;
                        g.PixelOffsetMode = oldOffset;
                    }
                }
                e.Handled = true;
                return;
            }

            string text = Convert.ToString(e.FormattedValue) ?? "";
            bool isCombo = cell is DataGridViewComboBoxCell || cell.OwningColumn is DataGridViewComboBoxColumn;
            float rightReserve = isCombo ? Ui.SF(22) : Ui.SF(2);
            var tr2 = new RectangleF(e.CellBounds.X + Ui.SF(8), e.CellBounds.Y, e.CellBounds.Width - Ui.SF(10) - rightReserve, e.CellBounds.Height - 1);
            TextFormatFlags flags = Ui.LeftMid;
            var align = cell.Style.Alignment;
            if (align == DataGridViewContentAlignment.MiddleRight || align == DataGridViewContentAlignment.TopRight || align == DataGridViewContentAlignment.BottomRight) flags = Ui.RightMid;
            else if (align == DataGridViewContentAlignment.MiddleCenter || align == DataGridViewContentAlignment.TopCenter || align == DataGridViewContentAlignment.BottomCenter) flags = Ui.CenterMid;
            Color fg = cell.Style.ForeColor.IsEmpty || cell.Style.ForeColor == Color.Empty ? Ui.Ink : cell.Style.ForeColor;
            if (dgv.Rows[e.RowIndex].DefaultCellStyle.ForeColor != Color.Empty && cell.Style.ForeColor.IsEmpty)
                fg = dgv.Rows[e.RowIndex].DefaultCellStyle.ForeColor;
            if (!dgv.Enabled) fg = Ui.DisabledText;
            Ui.DrawTextEllipsis(g, text, Ui.Font(12f), fg, tr2, flags);
            if (isCombo)
            {
                float cs = Ui.SF(11);
                UiIcon.Draw(g, "chev", new RectangleF(e.CellBounds.Right - Ui.SF(18), e.CellBounds.Y + (e.CellBounds.Height - cs) / 2f, cs, cs), Ui.Hex("#8A9791"), 2.2f);
            }
            if (dgv.Focused && dgv.CurrentCell != null && dgv.CurrentCell.RowIndex == e.RowIndex && dgv.CurrentCell.ColumnIndex == e.ColumnIndex && !selectedRow)
                Ui.DrawRound(g, new RectangleF(e.CellBounds.X + 1.5f, e.CellBounds.Y + 1.5f, e.CellBounds.Width - 3f, e.CellBounds.Height - 4f), Ui.SF(5), Ui.Accent, 1.4f);
            e.Handled = true;
        }
    }
}
