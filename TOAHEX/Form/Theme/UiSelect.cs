using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>主题下拉框：视觉自绘，数据仍绑定在隐藏的原生 ComboBox（逻辑零改动）。</summary>
    public class UiSelect : Control
    {
        private ComboBox _source;
        private bool _hover;
        public string IconName;
        public bool DrawFrame = true;
        public int Radius = 8;
        public bool DrawChevron = true;
        public Color FrameFill = Color.White;
        public string Placeholder = "";
        /// <summary>自定义条目绘制：(g, 行矩形, 索引, 文本, hover, selected)。为 null 时用默认文本样式。</summary>
        public Action<Graphics, RectangleF, int, string, bool, bool> ItemPainter;
        /// <summary>自定义关闭态绘制：(g, 控件矩形)。为 null 时画默认「文本 + 箭头」。</summary>
        public Action<Graphics, RectangleF> ClosedPainter;
        /// <summary>自定义文字（关闭态默认绘制用），为 null 时取 source 选中项。</summary>
        public Func<string> TextProvider;

        public UiSelect()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.White;
            TabStop = true;
        }

        public ComboBox Source { get { return _source; } }

        public void Bind(ComboBox source)
        {
            if (_source != null) _source.SelectedIndexChanged -= SourceChanged;
            _source = source;
            if (_source != null) _source.SelectedIndexChanged += SourceChanged;
            Invalidate();
        }

        private void SourceChanged(object sender, EventArgs e) { Invalidate(); }

        public void RefreshView() { Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { Focus(); OpenPopup(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_source == null || !CanInteract()) return;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                int n = _source.Items.Count;
                if (n > 0)
                {
                    int i = _source.SelectedIndex + (e.KeyCode == Keys.Down ? 1 : -1);
                    if (i < 0) i = 0;
                    if (i >= n) i = n - 1;
                    _source.SelectedIndex = i;
                }
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.Alt && e.KeyCode == Keys.Down))
            {
                OpenPopup();
                e.Handled = true;
            }
        }

        private bool CanInteract()
        {
            return Enabled && _source != null && _source.Items.Count > 0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var rect = new RectangleF(0, 0, Width, Height);
            if (ClosedPainter != null)
            {
                ClosedPainter(g, rect);
                if (Focused && ShowFocusCues) DrawFocus(g, rect);
                return;
            }
            bool en = Enabled;
            if (DrawFrame)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
                float rad = Ui.SF(Radius);
                Ui.FillRound(g, r, rad, en ? FrameFill : Ui.InputDisabledBg);
                Color bd = (_hover && en) ? Ui.Hex("#CFC8B8") : Ui.InputBorder;
                Ui.DrawRound(g, r, rad, bd, 1f);
            }
            string text = null;
            if (TextProvider != null) text = TextProvider();
            if (text == null && _source != null && _source.SelectedIndex >= 0 && _source.SelectedIndex < _source.Items.Count)
                text = Convert.ToString(_source.Items[_source.SelectedIndex]);
            if (string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(Placeholder)) text = Placeholder;

            float x = Ui.SF(DrawFrame ? 11 : 2);
            float right = Width - Ui.SF(DrawFrame ? 11 : 2);
            if (!string.IsNullOrEmpty(IconName))
            {
                float isz = Ui.SF(13);
                UiIcon.Draw(g, IconName, new RectangleF(x, (Height - isz) / 2f, isz, isz), en ? Ui.Ink2 : Ui.Faint, 1.8f);
                x += isz + Ui.SF(6);
            }
            bool needChev = DrawChevron != false && ChevronVisible;
            if (needChev) right -= Ui.SF(17);
            Color tc = en ? Ui.Ink : Ui.DisabledText;
            bool latin = Ui.LooksLatin(text ?? "");
            float fpx = LatinFontSize > 0 && latin ? LatinFontSize : FontPx;
            Ui.DrawTextEllipsis(g, text ?? "", Ui.Font(fpx, BoldFont, latin), tc, new RectangleF(x, 0, Math.Max(0, right - x), Height), Ui.LeftMid);
            if (needChev)
            {
                float csz = Ui.SF(12);
                UiIcon.Draw(g, "chev", new RectangleF(Width - Ui.SF(DrawFrame ? 11 : 2) - csz, (Height - csz) / 2f, csz, csz), en ? Ui.Hex("#8A9791") : Ui.Faint, 2.2f);
            }
            if (Focused && ShowFocusCues) DrawFocus(g, rect);
        }

        public bool ChevronVisible { get; set; } = true;
        public float FontPx = 12.5f;
        public float LatinFontSize;
        public bool BoldFont = true;

        private void DrawFocus(Graphics g, RectangleF rect)
        {
            var r = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            Ui.DrawRound(g, r, Ui.SF(Math.Max(4, Radius - 1)), Ui.Accent, 2f);
        }

        public void OpenPopup()
        {
            if (!CanInteract()) return;
            var items = new List<string>();
            foreach (object o in _source.Items) items.Add(Convert.ToString(o));
            if (items.Count == 0) return;
            var popup = new UiPopupForm(items.ToArray(), _source.SelectedIndex, ItemPainter, index =>
            {
                if (_source != null && index >= 0 && index < _source.Items.Count)
                {
                    if (_source.SelectedIndex != index) _source.SelectedIndex = index;
                    else Invalidate();
                }
            });
            popup.Width = ComputePopupWidth(items);
            popup.ShowPopup(this);
        }

        private int ComputePopupWidth(List<string> items)
        {
            int w = Width;
            Font f = Ui.Font(12.5f, false);
            foreach (var s in items)
            {
                int tw = Ui.TextWidth(s ?? "", f) + Ui.S(56);
                if (tw > w) w = tw;
            }
            if (ItemPainter != null && w < Ui.S(220)) w = Ui.S(220);
            return Math.Min(w, Ui.S(520));
        }
    }

    /// <summary>UiSelect 的下拉浮层（无边框 + 圆角区域 + 自绘行）。</summary>
    internal class UiPopupForm : Form
    {
        private readonly string[] _items;
        private readonly Action<Graphics, RectangleF, int, string, bool, bool> _painter;
        private readonly Action<int> _onPick;
        private readonly int _rowH, _pad;
        private int _selected, _hover = -1, _top;
        private int _visibleRows;

        public UiPopupForm(string[] items, int selected, Action<Graphics, RectangleF, int, string, bool, bool> painter, Action<int> onPick)
        {
            _items = items; _selected = selected; _painter = painter; _onPick = onPick;
            _rowH = Ui.S(painter != null ? 38 : 32);
            _pad = Ui.S(4);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.White;
            _visibleRows = Math.Min(items.Length, 9);
            ClientSize = new Size(Ui.S(200), _visibleRows * _rowH + _pad * 2);
            if (selected >= _visibleRows) _top = Math.Max(0, selected - _visibleRows + 1);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            UpdateRegion();
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateRegion(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateRegion(); }

        private void UpdateRegion()
        {
            try { Region = new Region(Ui.Round(new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Ui.SF(9))); } catch { }
        }

        public void ShowPopup(Control anchor)
        {
            var p = anchor.PointToScreen(new Point(0, anchor.Height + Ui.S(2)));
            var wa = Screen.FromControl(anchor).WorkingArea;
            if (p.Y + Height > wa.Bottom) p.Y = anchor.PointToScreen(new Point(0, 0)).Y - Height - Ui.S(2);
            if (p.X + Width > wa.Right) p.X = Math.Max(wa.Left, wa.Right - Width);
            Location = p;
            var owner = anchor.FindForm();
            Show(owner);
            Activate();
            // 落下的果冻动画
            Point baseLoc = p;
            UiAnim.Run(200, prog =>
            {
                if (IsDisposed) return;
                float k = 1f - UiAnim.EaseOutBack((float)prog, 1.8f);
                int dy = (int)Math.Round(-Ui.S(8) * k);
                try { Location = new Point(baseLoc.X, baseLoc.Y + dy); } catch { }
                if (prog >= 1.0) { try { Location = baseLoc; } catch { } }
            });
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);
            Ui.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Ui.SF(9), Ui.Line, 1f);
            int listTop = _pad;
            for (int row = 0; row < _visibleRows; row++)
            {
                int idx = _top + row;
                if (idx >= _items.Length) break;
                var r = new RectangleF(_pad, listTop + row * _rowH, Width - _pad * 2, _rowH);
                bool hov = idx == _hover, sel = idx == _selected;
                if (hov) Ui.FillRound(g, r, Ui.SF(7), Ui.Hex("#EDF5F0"));
                else if (sel) Ui.FillRound(g, r, Ui.SF(7), Ui.Hex("#F2F8F5"));
                if (_painter != null) _painter(g, r, idx, _items[idx], hov, sel);
                else
                {
                    var f = Ui.Font(12.5f, sel || hov);
                    Ui.DrawTextEllipsis(g, _items[idx], f, sel ? Ui.Ink : Ui.Hex("#2C3A33"), new RectangleF(r.X + Ui.SF(10), r.Y, r.Width - Ui.SF(34), r.Height), Ui.LeftMid);
                    if (sel) UiIcon.Draw(g, "check", new RectangleF(r.Right - Ui.SF(24), r.Y + (r.Height - Ui.SF(12)) / 2f, Ui.SF(12), Ui.SF(12)), Ui.Accent, 2.4f);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = IndexAt(e.Y);
            if (idx != _hover) { _hover = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = IndexAt(e.Y);
            if (idx >= 0) Pick(idx);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_items.Length <= _visibleRows) return;
            _top = Math.Max(0, Math.Min(_items.Length - _visibleRows, _top + (e.Delta < 0 ? 1 : -1) * 3));
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            if (e.KeyCode == Keys.Enter) { if (_hover >= 0) Pick(_hover); else Close(); return; }
            int next = _hover;
            if (next < 0) next = _selected;
            if (e.KeyCode == Keys.Down) next++;
            else if (e.KeyCode == Keys.Up) next--;
            else if (e.KeyCode == Keys.Home) next = 0;
            else if (e.KeyCode == Keys.End) next = _items.Length - 1;
            else if (e.KeyCode == Keys.PageDown) next += _visibleRows;
            else if (e.KeyCode == Keys.PageUp) next -= _visibleRows;
            else return;
            if (next < 0) next = 0;
            if (next >= _items.Length) next = _items.Length - 1;
            _hover = next;
            if (_hover < _top) _top = _hover;
            if (_hover >= _top + _visibleRows) _top = _hover - _visibleRows + 1;
            Invalidate();
            e.Handled = true;
        }

        private int IndexAt(int y)
        {
            int row = (y - _pad) / _rowH;
            if (row < 0 || row >= _visibleRows) return -1;
            int idx = _top + row;
            return idx < _items.Length ? idx : -1;
        }

        private void Pick(int idx)
        {
            Close();
            if (_onPick != null) _onPick(idx);
        }
    }
}
