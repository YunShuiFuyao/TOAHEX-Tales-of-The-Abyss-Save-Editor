using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 主题化消息弹窗：替代系统 MessageBox 的「保存成功 / 打开存档出错」等提示。
    /// 深绿顶带 + 圆角白卡 + UiButton 主按钮，风格与其余弹窗一致。
    /// </summary>
    public class UiMessageBox : Form
    {
        private readonly Label _lblTitle;
        private readonly Label _lblMessage;
        private readonly Label _lblDetail;
        private readonly UiButton _btnOk;
        private string _detail = "";

        public string MessageText
        {
            get { return _lblMessage.Text; }
            set { _lblMessage.Text = value; Invalidate(); }
        }

        public string DetailText
        {
            get { return _detail; }
            set { _detail = value ?? ""; if (_lblDetail != null) _lblDetail.Text = _detail; }
        }

        private UiMessageBox(string message, string caption, MessageBoxIcon icon)
        {
            UiDialogKit.PrepareForm(this, 460, 196);

            _lblTitle = new Label
            {
                Text = caption ?? "",
                Font = Ui.Font(15f, true),
                ForeColor = Ui.Ink,
                BackColor = Color.White,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            Controls.Add(_lblTitle);

            _lblMessage = new Label
            {
                Text = message ?? "",
                Font = Ui.Font(12.5f, true),
                ForeColor = Ui.Ink,
                BackColor = Color.White,
                AutoSize = false,
                TextAlign = ContentAlignment.TopLeft,
                UseMnemonic = false
            };
            Controls.Add(_lblMessage);

            _lblDetail = new Label
            {
                Text = "",
                Font = Ui.Font(11f),
                ForeColor = Ui.Ink2,
                BackColor = Color.White,
                AutoSize = false,
                TextAlign = ContentAlignment.TopLeft,
                UseMnemonic = false
            };
            Controls.Add(_lblDetail);

            // 图标盒（info / warning / error / check 同源矢量）
            string iconName = icon == MessageBoxIcon.Error || icon == MessageBoxIcon.Stop
                ? "cross" : icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Exclamation
                ? "info" : "check";
            Color iconColor = icon == MessageBoxIcon.Error || icon == MessageBoxIcon.Stop ? Ui.Danger
                : icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Exclamation ? Ui.Pending
                : Ui.Valid;
            var iconBox = new UiMessageIcon { IconName = iconName, IconColor = iconColor, BackColor = Color.White };
            Controls.Add(iconBox);

            _btnOk = new UiButton
            {
                Kind = UiButtonKind.Primary,
                Text = Lang.T("确定", "OK"),
                DialogResult = DialogResult.OK
            };
            Controls.Add(_btnOk);

            AcceptButton = _btnOk;
            CancelButton = _btnOk;
            Shown += (s, e) => { try { _btnOk.Focus(); } catch { } };
            LayoutControls(iconBox);
        }

        private void LayoutControls(Control iconBox)
        {
            int w = ClientSize.Width;
            int pad = Ui.S(20);
            int iconSize = Ui.S(30);
            if (iconBox != null) iconBox.SetBounds(pad, Ui.S(28), iconSize, iconSize);
            int tx = pad + iconSize + Ui.S(12);
            int textW = Math.Max(Ui.S(40), w - tx - pad);
            _lblTitle.SetBounds(tx, Ui.S(20), textW, Ui.S(24));

            // 正文按实际文本+可用宽度测量高度（含自动换行），多行不再被截断
            int msgTop = Ui.S(48);
            var sz = TextRenderer.MeasureText(_lblMessage.Text ?? "", _lblMessage.Font,
                new Size(textW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int msgH = Math.Max(Ui.S(26), sz.Height + Ui.S(4));
            int detailTop = msgTop + msgH + Ui.S(4);
            int bw = Ui.S(96), bh = Ui.S(34);
            bool hasDetail = !string.IsNullOrEmpty(_detail);
            int detailH = Ui.S(20);
            if (hasDetail)
            {
                var dsz = TextRenderer.MeasureText(_detail, _lblDetail.Font,
                    new Size(textW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                detailH = Math.Max(Ui.S(26), dsz.Height + Ui.S(4));
            }

            // 内容较多时增高窗体，保证正文/详情不与按钮重叠
            int needH = detailTop + detailH + Ui.S(10) + bh + Ui.S(14);
            if (needH > ClientSize.Height) ClientSize = new Size(w, needH);

            int h = ClientSize.Height;
            _lblMessage.SetBounds(tx, msgTop, textW, msgH);
            _lblDetail.SetBounds(tx, detailTop, textW, detailH);
            _lblDetail.Visible = hasDetail;
            _btnOk.SetBounds(w - pad - bw, h - Ui.S(14) - bh, bw, bh);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Paper);
            // 圆角白卡严格限制在客户区内（Width/Height 含边框与标题栏，会溢出裁掉圆角）
            var card = new RectangleF(Ui.S(12), Ui.S(12),
                Math.Max(Ui.S(20), ClientSize.Width - Ui.S(24)),
                Math.Max(Ui.S(20), ClientSize.Height - Ui.S(24)));
            Ui.FillRound(g, card, Ui.SF(12), Color.White);
            Ui.DrawRound(g, card, Ui.SF(12), Ui.Line, 1f);
        }

        /// <summary>显示主题化提示弹窗（仅 OK）。</summary>
        public static DialogResult Show(IWin32Window owner, string message, string caption, MessageBoxIcon icon = MessageBoxIcon.Information)
        {
            return Show(owner, message, caption, null, icon);
        }

        /// <summary>显示带详情的主题化提示弹窗（如保存成功时列出文件名与大小）。</summary>
        public static DialogResult Show(IWin32Window owner, string message, string caption, string detail, MessageBoxIcon icon = MessageBoxIcon.Information)
        {
            using (var dlg = new UiMessageBox(message, caption, icon))
            {
                dlg.DetailText = detail;
                dlg.LayoutControls(dlg.Controls.OfType<UiMessageIcon>().FirstOrDefault());
                return dlg.ShowDialog(owner);
            }
        }

        private class UiMessageIcon : Control
        {
            public string IconName = "check";
            public Color IconColor = Ui.Valid;
            public UiMessageIcon()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                         ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Ui.FillRound(e.Graphics, new RectangleF(0, 0, Width, Height), Ui.SF(9), Ui.Mint);
                UiIcon.Draw(e.Graphics, IconName, new RectangleF(Ui.SF(6), Ui.SF(6), Width - Ui.SF(12), Height - Ui.SF(12)), IconColor, 2.4f);
            }
        }
    }
}
