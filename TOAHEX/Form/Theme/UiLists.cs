using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>自绘 CheckedListBox：圆角勾选框 + 行悬停。保留 GetItemChecked / ItemCheck 逻辑。</summary>
    public class UiCheckList : CheckedListBox
    {
        private int _hover = -1;

        /// <summary>行图标（按项索引，空位/越界不画）。需在列表项重建后重新赋值。</summary>
        public Image[] ItemIcons;

        public UiCheckList()
        {
            // 双缓冲 + 仅重绘受影响的行：鼠标上下移动时整表重绘会导致所有名称闪烁。
            // ⚠ 不能加 UserPaint：CheckedListBox 靠 OnDrawItem（WM_DRAWITEM）画每一行，
            //   一旦 UserPaint=true 原生绘制被接管而我们没有 OnPaint，整个列表会空白。
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.ResizeRedraw, true);
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Color.White;
            ForeColor = Ui.Ink;
            Font = Ui.Font(12.5f);
            ItemHeight = Ui.S(30);
            IntegralHeight = false;
        }

        /// <summary>只重绘单行；越界索引直接忽略，避免整表 Invalidate 引发闪烁。</summary>
        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= Items.Count || !IsHandleCreated) return;
            try
            {
                Rectangle r = GetItemRectangle(idx);
                if (r.Width > 0 && r.Height > 0) Invalidate(r);
            }
            catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = IndexFromPoint(e.Location);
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

        protected override void OnItemCheck(ItemCheckEventArgs ice)
        {
            base.OnItemCheck(ice);
            InvalidateRow(ice.Index);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var b = e.Bounds;
            using (var bb = new SolidBrush(BackColor)) g.FillRectangle(bb, b);
            bool hover = e.Index == _hover;
            bool check = GetItemChecked(e.Index);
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
            string text = Convert.ToString(Items[e.Index]) ?? "";
            Color tc = !en ? Ui.DisabledText : (check ? Ui.Ink : Ui.Hex("#2A3831"));
            float tx = br.Right + Ui.SF(8);
            Image icon = null;
            if (ItemIcons != null && e.Index < ItemIcons.Length) icon = ItemIcons[e.Index];
            if (icon != null)
            {
                float isz = Ui.SF(22);
                var ir = new RectangleF(tx, b.Y + (b.Height - isz) / 2f, isz, isz);
                var oldMode = g.InterpolationMode;
                var oldOffset = g.PixelOffsetMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(icon, ir);
                g.InterpolationMode = oldMode;
                g.PixelOffsetMode = oldOffset;
                tx = ir.Right + Ui.SF(6);
            }
            var tr = new RectangleF(tx, b.Y, b.Right - tx - Ui.SF(2), b.Height);
            Ui.DrawTextEllipsis(g, text, Font, tc, tr, Ui.LeftMid);
        }
    }

    /// <summary>DataGridView 主题化：无系统边框、表头/行/选中/下拉箭头全部自绘（保留原有数据绑定与编辑逻辑）。</summary>
    internal static class UiGridSkin
    {
        public static void Apply(DataGridView dgv)
        {
            if (dgv == null) return;
            dgv.SuspendLayout();
            dgv.EnableHeadersVisualStyles = false;
            dgv.BorderStyle = BorderStyle.None;
            dgv.BackgroundColor = Color.White;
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
                if (a >= 0 && a < dgv.RowCount) dgv.InvalidateRow(a);
                if (b >= 0 && b < dgv.RowCount) dgv.InvalidateRow(b);
            }
            catch { }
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
            using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.CellBounds);
            Ui.HLine(g, e.CellBounds.Left + Ui.SF(2), e.CellBounds.Right - Ui.SF(2), e.CellBounds.Bottom - 1, Ui.Hex("#F3EFE6"));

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
