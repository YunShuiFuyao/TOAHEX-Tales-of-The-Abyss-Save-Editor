using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>新 UI 的下拉菜单浮层：圆角白卡 + 悬停浅绿 + 勾选标记；点击仍调用原 ToolStripMenuItem.PerformClick()（逻辑零改动）。</summary>
    internal class UiMenuPopup : Form
    {
        private readonly List<ToolStripItem> _items = new List<ToolStripItem>();
        private readonly List<RectangleF> _rows = new List<RectangleF>();
        private int _hover = -1;
        private int _pad = 6, _rowH = 34, _sep = 9, _checkW = 24, _rightPad = 16;

        private UiMenuPopup(ToolStripItemCollection items)
        {
            foreach (ToolStripItem it in items)
            {
                if (!it.Available) continue;
                _items.Add(it);
            }
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.White;
            TopMost = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BuildLayout();
        }

        public static void Show(Control anchor, ToolStripItemCollection items)
        {
            if (anchor == null || items == null || items.Count == 0) return;
            var popup = new UiMenuPopup(items);
            popup.ShowAt(anchor);
        }

        /// <summary>取菜单项登记的快捷键文本（如 F1 / Ctrl+Shift+S），没有则返回空串。</summary>
        private static string ShortcutOf(ToolStripItem it)
        {
            var mi = it as ToolStripMenuItem;
            if (mi == null) return "";
            return mi.ShortcutKeyDisplayString ?? "";
        }

        private void BuildLayout()
        {
            var f = Ui.Font(12.5f, false);
            var kf = Ui.Font(11f, false);
            int maxW = Ui.S(150);
            int h = _pad * 2;
            foreach (var it in _items)
            {
                if (it is ToolStripSeparator) { h += _sep; continue; }
                h += _rowH;
                int tw = Ui.TextWidth(it.Text ?? "", f);
                int sw = Ui.TextWidth(ShortcutOf(it), kf);
                int need = tw + _checkW + _rightPad + (sw > 0 ? sw + Ui.S(24) : 0);
                if (need > maxW) maxW = need;
            }
            ClientSize = new Size(Math.Max(Ui.S(150), maxW + Ui.S(20)), h);
            UpdateRegion();
            _rows.Clear();
            float y = _pad;
            foreach (var it in _items)
            {
                if (it is ToolStripSeparator) { _rows.Add(RectangleF.Empty); y += _sep; continue; }
                _rows.Add(new RectangleF(_pad, y, Width - _pad * 2, _rowH));
                y += _rowH;
            }
        }

        private void UpdateRegion()
        {
            try { Region = new Region(Ui.Round(new RectangleF(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Ui.SF(10))); } catch { }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateRegion(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); UpdateRegion(); }

        private void ShowAt(Control anchor)
        {
            Point p = anchor.PointToScreen(new Point(0, anchor.Height + Ui.S(4)));
            var wa = Screen.FromControl(anchor).WorkingArea;
            if (p.X + Width > wa.Right) p.X = Math.Max(wa.Left, wa.Right - Width - Ui.S(4));
            if (p.Y + Height > wa.Bottom) p.Y = anchor.PointToScreen(new Point(0, 0)).Y - Height - Ui.S(4);
            Location = p;
            var owner = anchor.FindForm();
            Show(owner);
            Activate();
            // 落下的果冻动画
            Point baseLoc = p;
            UiAnim.Run(220, prog =>
            {
                if (IsDisposed) return;
                float k = 1f - UiAnim.EaseOutBack((float)prog, 1.8f);
                int dy = (int)Math.Round(-Ui.S(9) * k);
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
            var f = Ui.Font(12.5f, false);
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                if (it is ToolStripSeparator)
                {
                    float sy = _rows[i].Y + _sep / 2f;
                    Ui.HLine(g, Ui.SF(12), Width - Ui.SF(12), sy, Ui.Line2);
                    continue;
                }
                var r = _rows[i];
                bool en = it.Enabled;
                bool hov = i == _hover && en;
                if (hov) Ui.FillRound(g, r, Ui.SF(7), Ui.Hex("#EDF5F0"));
                var mi = it as ToolStripMenuItem;
                if (mi != null && mi.Checked)
                    UiIcon.Draw(g, "check", new RectangleF(r.X + Ui.SF(8), r.Y + (r.Height - Ui.SF(13)) / 2f, Ui.SF(13), Ui.SF(13)), en ? Ui.Accent : Ui.DisabledText, 2.4f);
                string sc = ShortcutOf(it);
                float scW = string.IsNullOrEmpty(sc) ? 0 : Ui.TextWidth(sc, Ui.Font(11f, false));
                if (scW > 0)
                    Ui.DrawText(g, sc, Ui.Font(11f, false), en ? Ui.Faint2 : Ui.DisabledText,
                        new RectangleF(r.Right - Ui.SF(10) - scW - 2, r.Y, scW + 4, r.Height), Ui.RightMid);
                float textRight = r.Right - Ui.SF(8) - (scW > 0 ? scW + Ui.SF(16) : 0);
                float textX = r.X + Ui.SF(30);
                Ui.DrawTextEllipsis(g, it.Text ?? "", en ? Ui.Font(12.5f, hov) : f, en ? Ui.Ink : Ui.DisabledText,
                    new RectangleF(textX, r.Y, Math.Max(Ui.SF(10), textRight - textX), r.Height), Ui.LeftMid);
            }
            Ui.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Ui.SF(10), Ui.Line, 1f);
        }

        private int IndexAt(Point p)
        {
            for (int i = 0; i < _rows.Count; i++)
                if (!_rows[i].IsEmpty && _rows[i].Contains(p) && !(_items[i] is ToolStripSeparator)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = IndexAt(e.Location);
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
            int idx = IndexAt(e.Location);
            if (idx >= 0) { Pick(idx); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { Close(); return; }
            if (e.KeyCode == Keys.Enter) { if (_hover >= 0) Pick(_hover); else Close(); return; }
            int cur = _hover < 0 ? -1 : _hover;
            int next = cur;
            if (e.KeyCode == Keys.Down) next = cur + 1;
            else if (e.KeyCode == Keys.Up) next = cur - 1;
            else return;
            for (int guard = 0; guard < _items.Count + 1; guard++)
            {
                if (next < 0) next = _items.Count - 1;
                if (next >= _items.Count) next = 0;
                if (!(_items[next] is ToolStripSeparator) && _items[next].Enabled) break;
                next += e.KeyCode == Keys.Down ? 1 : -1;
            }
            _hover = next;
            Invalidate();
            e.Handled = true;
        }

        private void Pick(int idx)
        {
            if (idx < 0 || idx >= _items.Count) return;
            var it = _items[idx];
            Close();
            try { it.PerformClick(); } catch { }
        }
    }
}
