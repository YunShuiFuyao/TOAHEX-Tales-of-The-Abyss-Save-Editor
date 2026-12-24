using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>对话框统一版式：Paper 背景 + 圆角搜索框 + 白卡表格 + 右下主/次按钮。</summary>
    internal static class UiDialogKit
    {
        public static void PrepareForm(Form f, int clientW, int clientH)
        {
            f.Font = Ui.Font(12.5f);
            f.BackColor = Ui.Paper;
            f.ForeColor = Ui.Ink;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = false;
            f.MinimizeBox = false;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ClientSize = new Size(Ui.S(clientW), Ui.S(clientH));
            try { typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(f, true, null); } catch { }
            try { f.Icon = MainForm.GetAppIcon(); } catch { }
        }

        public static UiFieldPanel WrapSearch(TextBox tb)
        {
            var host = new UiFieldPanel { Radius = 8, BackColor = Color.White, FillColor = Color.White };
            tb.BorderStyle = BorderStyle.None;
            tb.Font = Ui.Font(12.5f);
            tb.ForeColor = Ui.Ink;
            tb.BackColor = Color.White;
            host.Controls.Add(tb);
            var icon = new UiIconBox { IconName = "search", IconColor = Ui.Hex("#8C9791"), BackColor = Color.White };
            host.Controls.Add(icon);
            host.Tag = icon;
            host.TrackFocus();
            return host;
        }

        public static void PlaceSearchInHost(UiFieldPanel host, TextBox tb)
        {
            if (host == null) return;
            var icon = host.Tag as Control;
            if (icon != null) icon.SetBounds(Ui.S(11), (host.Height - Ui.S(15)) / 2, Ui.S(15), Ui.S(15));
            int nh = tb.PreferredHeight > 0 ? tb.PreferredHeight : Ui.S(22);
            tb.SetBounds(Ui.S(34), Math.Max(Ui.S(2), (host.Height - nh) / 2), Math.Max(Ui.S(20), host.Width - Ui.S(46)), nh);
        }

        /// <summary>把 TextBox 包进圆角输入框并按给定矩形放在 form 上，返回宿主。</summary>
        public static UiFieldPanel AddTextField(Form form, TextBox tb, int x, int y, int w, int h)
        {
            return AddTextField((Control)form, Ui.Paper, tb, x, y, w, h);
        }

        public static UiFieldPanel AddTextField(Control parent, Color hostBack, TextBox tb, int x, int y, int w, int h)
        {
            var host = new UiFieldPanel { Radius = 8, BackColor = hostBack, FillColor = Color.White };
            tb.BorderStyle = BorderStyle.None;
            tb.Font = Ui.Font(12.5f);
            tb.ForeColor = Ui.Ink;
            tb.BackColor = Color.White;
            host.Controls.Add(tb);
            parent.Controls.Add(host);
            host.SetBounds(x, y, w, h);
            int nh = tb.PreferredHeight > 0 ? tb.PreferredHeight : Ui.S(22);
            tb.SetBounds(Ui.S(10), Math.Max(Ui.S(2), (h - nh) / 2), w - Ui.S(20), nh);
            host.TrackFocus();
            return host;
        }

        /// <summary>搜索/选择器统一版式：可选搜索框 + 表格卡片 + 底部计数与按钮。</summary>
        public static void LayoutPicker(Form form, TextBox search, DataGridView grid, Label count, UiButton ok, UiButton cancel)
        {
            int w = form.ClientSize.Width, h = form.ClientSize.Height;
            int pad = Ui.S(16);
            int top = Ui.S(14);
            if (search != null)
            {
                var host = WrapSearch(search);
                host.SetBounds(pad, top, w - pad * 2, Ui.S(34));
                form.Controls.Add(host);
                PlaceSearchInHost(host, search);
                top += Ui.S(34) + Ui.S(10);
            }
            int footH = Ui.S(46);
            int cardH = h - top - footH - Ui.S(10);
            var card = new UiCard();
            card.SetBounds(pad, top, w - pad * 2, cardH);
            form.Controls.Add(card);
            UiGridSkin.Apply(grid);
            card.Controls.Add(grid);
            UiScrollSkin.Apply(grid);
            grid.SetBounds(Ui.S(8), Ui.S(6), card.Width - Ui.S(16), card.Height - Ui.S(12));
            if (count != null)
            {
                count.AutoSize = false;
                count.Font = Ui.Font(11.5f);
                count.ForeColor = Ui.Faint2;
                count.BackColor = Ui.Paper;
                count.TextAlign = ContentAlignment.MiddleLeft;
                count.UseMnemonic = false;
                count.SetBounds(pad, h - footH, w - pad * 2 - Ui.S(210), footH);
                form.Controls.Add(count);
            }
            int by = h - footH + (footH - Ui.S(34)) / 2;
            if (cancel != null)
            {
                cancel.Kind = UiButtonKind.Outline;
                cancel.Font = Ui.Font(12.5f, true);
                cancel.BackColor = Ui.Paper;
                cancel.SetBounds(w - pad - Ui.S(84), by, Ui.S(84), Ui.S(34));
                form.Controls.Add(cancel);
            }
            if (ok != null)
            {
                ok.Kind = UiButtonKind.Primary;
                ok.Font = Ui.Font(12.5f, true);
                ok.BackColor = Ui.Paper;
                int ow = Ui.S(98);
                ok.SetBounds(w - pad - Ui.S(84) - Ui.S(8) - ow, by, ow, Ui.S(34));
                form.Controls.Add(ok);
            }
        }
    }

    /// <summary>小图标盒（矢量图标，用于输入框内放大镜等）。</summary>
    public class UiIconBox : Control
    {
        public string IconName = "search";
        public Color IconColor = Color.Gray;

        public UiIconBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, ClientRectangle);
            UiIcon.Draw(e.Graphics, IconName, new RectangleF(0, 0, Width, Height), IconColor, 2f);
        }
    }

    /// <summary>按比例绘制位图的图片盒（关于对话框的 Logo）。</summary>
    public class UiImageBox : Control
    {
        public Image Picture;

        public UiImageBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, ClientRectangle);
            if (Picture == null) return;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = Math.Min(Width / (float)Picture.Width, Height / (float)Picture.Height);
            float w = Picture.Width * s, h = Picture.Height * s;
            g.DrawImage(Picture, (Width - w) / 2f, (Height - h) / 2f, w, h);
        }
    }
}
