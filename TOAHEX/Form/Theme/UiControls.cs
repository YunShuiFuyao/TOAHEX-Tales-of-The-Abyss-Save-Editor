using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TOAHEX
{
    public enum UiButtonKind
    {
        Outline,     // 白底描边（更改 / 装备全开）
        Soft,        // 米色底（次级操作）
        Accent,      // 深绿，用于暗面（顶栏「保存」）
        Primary,     // 深绿，用于白底（保存存档）
        Ghost,       // 透明底（顶栏文字按钮 / 语言 / 工具）
        TileAction,  // 快捷修改磁贴（图标底 + 标题 + 副标题）
        Link
    }

    /// <summary>主题按钮：自绘圆角按钮，保留 Button 的 Click/Enabled/Text 语义（Text 走 Lang.ApplyTree）。</summary>
    public class UiButton : Button
    {
        public UiButtonKind Kind = UiButtonKind.Outline;
        public string IconName;
        public Color IconTileBack = Color.Empty;
        public Color IconTileFore = Color.Empty;
        public string SubText;
        public string Kbd;
        public bool Pill;
        private bool _hover, _down;
        private float _pressScale = 1f;
        private int _bounceSeq;

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
            Font = Ui.Font(12.5f, true);
            UseVisualStyleBackColor = false;
        }

        /// <summary>按当前文本/图标/Kbd 计算合适宽度（内容 + 左右留白 padX，逻辑像素），
        /// 用于文字随语言变化的按钮自适应宽度，避免英文/日文被裁切或贴边。</summary>
        public int PreferredWidth(int padX = 26)
        {
            var font = Font ?? Ui.Font(12.5f, true);
            float total = Ui.TextWidth(Text ?? "", font);
            bool hasIcon = !string.IsNullOrEmpty(IconName) && Kind != UiButtonKind.TileAction;
            if (hasIcon) total += Ui.SF(13) + Ui.SF(6);
            if (!string.IsNullOrEmpty(Kbd))
                total += Ui.SF(6) + Ui.TextWidth(Kbd, Ui.Font(10f, true, true)) + Ui.SF(10);
            return (int)Math.Ceiling(total) + Ui.S(padX);
        }

        public void SetKind(UiButtonKind kind)
        {
            Kind = kind;
            if (kind == UiButtonKind.Accent || kind == UiButtonKind.Ghost)
            {
                BackColor = Ui.TopMid;
                ForeColor = Ui.TopBtnText;
            }
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            if (_down) { _down = false; StartReleaseBounce(); }
            Invalidate(); base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) { _down = true; StartPressSquash(); }
            Invalidate(); base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_down) { _down = false; StartReleaseBounce(); }
            Invalidate(); base.OnMouseUp(e);
        }

        /// <summary>按下：快速压扁到 0.93（果冻压缩感）。</summary>
        private void StartPressSquash()
        {
            int seq = ++_bounceSeq;
            float from = _pressScale;
            UiAnim.Run(90, p =>
            {
                if (seq != _bounceSeq || IsDisposed) return;
                _pressScale = from + (0.93f - from) * (float)p;
                Invalidate();
            });
        }

        /// <summary>松开：阻尼余弦回弹，越过 1 后回稳（果冻弹回）。</summary>
        private void StartReleaseBounce()
        {
            int seq = ++_bounceSeq;
            float start = _pressScale;
            if (Math.Abs(start - 1f) < 0.004f) return;
            UiAnim.Run(440, p =>
            {
                if (seq != _bounceSeq || IsDisposed) return;
                double damp = Math.Exp(-5.2 * p) * Math.Cos(p * Math.PI * 2.4);
                _pressScale = 1f + (start - 1f) * (float)damp;
                if (p >= 1.0) _pressScale = 1f;
                Invalidate();
            });
        }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var topBar = Parent as UiTopBar;
            if (Kind == UiButtonKind.Ghost && topBar != null)
            {
                // 透明文字按钮：按「顶栏坐标 → 子控件坐标」换算刷子矩形，补画与顶栏连续的渐变
                g.Clear(BackColor);
                topBar.PaintGradientForChild(g, new Rectangle(0, 0, Width, Height), Left, Top);
            }
            else
            {
                g.Clear(BackColor);
            }
            // 果冻缩放（顶栏透明按钮不参与缩放，避免破坏连续渐变）
            if (Kind != UiButtonKind.Ghost && Math.Abs(_pressScale - 1f) > 0.003f)
            {
                g.TranslateTransform(Width / 2f, Height / 2f);
                g.ScaleTransform(_pressScale, _pressScale);
                g.TranslateTransform(-Width / 2f, -Height / 2f);
            }
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            bool en = Enabled;
            Color textColor;

            switch (Kind)
            {
                case UiButtonKind.Accent:
                    {
                        Color bg = !en ? Ui.Blend(Ui.TopMid, Color.White, 0.10f) : _down ? Ui.AccentDown : _hover ? Ui.AccentHover : Ui.Accent;
                        Ui.FillRound(g, r, Pill ? r.Height / 2f : Ui.SF(8), bg);
                        textColor = en ? Ui.SaveBtnText : Ui.Hex("#8C9C91");
                        break;
                    }
                case UiButtonKind.Primary:
                    {
                        Color bg = !en ? Ui.Hex("#EDE9DF") : _down ? Ui.PrimaryDown : _hover ? Ui.PrimaryHover : Ui.Primary;
                        Ui.FillRound(g, r, Pill ? r.Height / 2f : Ui.SF(8), bg);
                        textColor = en ? Color.White : Ui.Hex("#B3B0A6");
                        break;
                    }
                case UiButtonKind.Soft:
                    {
                        Color bg = !en ? Ui.Hex("#F4F1E9") : _down ? Ui.Hex("#EDE8DC") : _hover ? Ui.Hex("#F0ECE1") : Ui.Hex("#F6F3EC");
                        Color bd = _hover ? Ui.Hex("#D5CEBD") : Ui.Hex("#E6E0D2");
                        Ui.FillRound(g, r, Ui.SF(8), bg);
                        Ui.DrawRound(g, r, Ui.SF(8), bd, 1f);
                        textColor = en ? Ui.Hex("#3B4354") : Ui.Hex("#B3B0A6");
                        break;
                    }
                case UiButtonKind.Ghost:
                    {
                        if (en && (_hover || _down))
                            Ui.FillRound(g, r, Ui.SF(8), _down ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255));
                        textColor = en ? (ForeColor.IsEmpty ? Ui.TopBtnText : ForeColor) : Ui.Hex("#6F8076");
                        break;
                    }
                case UiButtonKind.Link:
                    textColor = en ? Ui.Accent : Ui.Faint;
                    break;
                case UiButtonKind.TileAction:
                    {
                        Color bg = !en ? Ui.Hex("#F5F3ED") : _down ? Ui.Hex("#F6F3EC") : _hover ? Color.White : Ui.Card2;
                        Color bd = _hover ? Ui.Hex("#D9D2C2") : Ui.Line3;
                        Ui.FillRound(g, r, Ui.SF(12), bg);
                        Ui.DrawRound(g, r, Ui.SF(12), bd, 1f);
                        DrawTileAction(g, !en);
                        DrawFocus(g);
                        return;
                    }
                default: // Outline
                    {
                        Color bg = !en ? Ui.Hex("#FAF8F3") : _down ? Ui.Hex("#F0ECE2") : _hover ? Ui.Hex("#F7F4EC") : Color.White;
                        Color bd = _hover ? Ui.Hex("#D5CEBD") : Ui.InputBorder;
                        Ui.FillRound(g, r, Pill ? r.Height / 2f : Ui.SF(8), bg);
                        Ui.DrawRound(g, r, Pill ? r.Height / 2f : Ui.SF(8), bd, 1f);
                        textColor = en ? Ui.Hex("#34433C") : Ui.Hex("#B3B0A6");
                        break;
                    }
            }

            // 内容：图标 + 文本 (+ Kbd)
            bool hasIcon = !string.IsNullOrEmpty(IconName) && Kind != UiButtonKind.TileAction;
            float iconSize = Ui.SF(13);
            float textW = Ui.TextWidth(Text ?? "", Font);
            float kbdW = 0, kbdH = Ui.SF(17);
            Font kbdFont = Ui.Font(10f, true, true);
            if (!string.IsNullOrEmpty(Kbd)) kbdW = Ui.TextWidth(Kbd, kbdFont) + Ui.SF(10);
            float gap = hasIcon ? Ui.SF(6) : 0;
            float gap2 = kbdW > 0 ? Ui.SF(6) : 0;
            float total = (hasIcon ? iconSize : 0) + gap + textW + gap2 + kbdW;
            float x = (Width - total) / 2f;
            if (!en) x = (Width - total) / 2f;
            float cy = Height / 2f;
            if (hasIcon)
            {
                UiIcon.Draw(g, IconName, new RectangleF(x, cy - iconSize / 2f, iconSize, iconSize), textColor, 2f);
                x += iconSize + gap;
            }
            var tr = new RectangleF(x, 0, textW + 2, Height);
            Ui.DrawText(g, Text, Font, textColor, tr, Ui.LeftMid);
            x += textW + gap2;
            if (kbdW > 0)
            {
                var kr = new RectangleF(x, cy - kbdH / 2f, kbdW, kbdH);
                Color kbg = Kind == UiButtonKind.Primary || Kind == UiButtonKind.Accent
                    ? Color.FromArgb(36, 255, 255, 255)
                    : Color.FromArgb(16, 22, 33, 29);
                Color kfg = Kind == UiButtonKind.Primary || Kind == UiButtonKind.Accent
                    ? Ui.Hex("#D6E8DC") : Ui.Ink2;
                Ui.FillRound(g, kr, Ui.SF(4), kbg);
                Ui.DrawText(g, Kbd, kbdFont, kfg, new RectangleF(kr.X, kr.Y - Ui.SF(0.5f), kr.Width, kr.Height), Ui.CenterMid);
            }
            DrawFocus(g);
        }

        private void DrawFocus(Graphics g)
        {
            if (!Focused || !ShowFocusCues) return;
            Color fc = Kind == UiButtonKind.Accent || Kind == UiButtonKind.Ghost ? Ui.Hex("#8FD5BC") : Ui.Accent;
            var fr = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            Ui.DrawRound(g, fr, Ui.SF(Kind == UiButtonKind.TileAction ? 11 : 7), fc, 2f);
        }

        /// <summary>快捷磁贴：文本超宽时逐步缩小字号，尽量避免英文/日文译文被省略号截断。</summary>
        private static Font FitTileFont(string text, bool bold, float startPx, float minPx, float maxW)
        {
            string t = text ?? "";
            for (float sz = startPx; sz >= minPx; sz -= 0.5f)
            {
                var f = Ui.Font(sz, bold);
                if (Ui.TextWidth(t, f) <= maxW) return f;
            }
            return Ui.Font(minPx, bold);
        }

        private void DrawTileAction(Graphics g, bool disabled)
        {
            float pad = Ui.SF(12);
            float tile = Ui.SF(32);
            var ir = new RectangleF(pad, (Height - tile) / 2f, tile, tile);
            Color back = IconTileBack.IsEmpty ? Ui.Mint : IconTileBack;
            Color fore = IconTileFore.IsEmpty ? Ui.MintText : IconTileFore;
            Ui.FillRound(g, ir, Ui.SF(9), back);
            if (!string.IsNullOrEmpty(IconName))
                UiIcon.Draw(g, IconName, new RectangleF(ir.X + tile * 0.22f, ir.Y + tile * 0.22f, tile * 0.56f, tile * 0.56f), fore, 2f);

            float tx = ir.Right + Ui.SF(10);
            float tw = Width - tx - Ui.SF(8);
            bool hasSub = !string.IsNullOrEmpty(SubText);
            var titleFont = FitTileFont(Text, true, 13f, 10.5f, tw);
            var subFont = FitTileFont(SubText, false, 10.5f, 8.5f, tw);
            if (hasSub)
            {
                float titleH = Ui.SF(16), subH = Ui.SF(14), gap = Ui.SF(3);
                float y0 = (Height - (titleH + gap + subH)) / 2f;
                Ui.DrawTextEllipsis(g, Text, titleFont, disabled ? Ui.DisabledText : Ui.Ink, new RectangleF(tx, y0, tw, titleH), Ui.LeftMid);
                Ui.DrawTextEllipsis(g, SubText, subFont, disabled ? Ui.DisabledText : Ui.Faint, new RectangleF(tx, y0 + titleH + gap, tw, subH), Ui.LeftMid);
            }
            else
            {
                Ui.DrawTextEllipsis(g, Text, titleFont, disabled ? Ui.DisabledText : Ui.Ink, new RectangleF(tx, 0, tw, Height), Ui.LeftMid);
            }
        }
    }

    /// <summary>圆角白卡（含 1px 描边与底部淡色带）。子控件底色请用白色。</summary>
    public class UiCard : Panel
    {
        public int Radius = 14;
        public bool SoftFill;

        public UiCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Paper;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float rad = Ui.SF(Radius);
            // 底部淡色带（替代模糊阴影）
            var shade = new RectangleF(0.5f, 2.5f, Width - 1f, Height - 3f);
            Ui.FillRound(g, shade, rad, Color.FromArgb(18, 14, 34, 26));
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 3f);
            Ui.FillRound(g, r, rad, SoftFill ? Ui.Card2 : Color.White);
            Ui.DrawRound(g, r, rad, Ui.Line, 1f);
        }
    }

    /// <summary>开关式 CheckBox（右侧轨道 38×21）；CheckStyle=true 时画成方形勾选（用于 GRADE 清单等紧凑场景）。</summary>
    public class UiSwitch : CheckBox
    {
        public bool CheckStyle;
        public Color TextColor = Color.Empty;
        private bool _hover;

        public UiSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            BackColor = Color.White;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            bool en = Enabled;
            Color tc = TextColor.IsEmpty ? Ui.Hex("#28352E") : TextColor;
            if (!en) tc = Ui.DisabledText;

            if (CheckStyle)
            {
                float box = Ui.SF(16);
                var br = new RectangleF(Ui.SF(2), (Height - box) / 2f, box, box);
                if (Checked)
                {
                    Ui.FillRound(g, br, Ui.SF(5), en ? Ui.SwitchOn : Ui.Hex("#B5C3BA"));
                    UiIcon.Draw(g, "check", new RectangleF(br.X + box * 0.22f, br.Y + box * 0.24f, box * 0.56f, box * 0.5f), Color.White, 2.6f);
                }
                else
                {
                    Ui.FillRound(g, br, Ui.SF(5), en ? Color.White : Ui.Hex("#F4F1E9"));
                    Ui.DrawRound(g, br, Ui.SF(5), _hover && en ? Ui.Hex("#B9C9BF") : Ui.Hex("#CFD6CF"), 1.2f);
                }
                var tr = new RectangleF(br.Right + Ui.SF(7), 0, Width - br.Right - Ui.SF(7), Height);
                Ui.DrawTextEllipsis(g, Text, Font, Checked && en ? Ui.Ink : tc, tr, Ui.LeftMid);
                if (Focused && ShowFocusCues) Ui.DrawRound(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), Ui.SF(6), Ui.Accent, 1.5f);
                return;
            }

            // 开关样式：文字在左，轨道在右
            float sw = Ui.SF(38), sh = Ui.SF(21);
            var track = new RectangleF(Width - sw - Ui.SF(1), (Height - sh) / 2f, sw, sh);
            var tr2 = new RectangleF(0, 0, track.X - Ui.SF(6), Height);
            Ui.DrawTextEllipsis(g, Text, Font, tc, tr2, Ui.LeftMid);
            Color on = en ? (_hover ? Ui.Hex("#2A8F6B") : Ui.SwitchOn) : Ui.Hex("#A9BDB2");
            Ui.FillRound(g, track, sh / 2f, Checked ? on : Ui.SwitchOff);
            float k = sh - Ui.SF(5);
            float kx = Checked ? track.Right - k - Ui.SF(2.5f) : track.X + Ui.SF(2.5f);
            Ui.FillEllipse(g, new RectangleF(kx, track.Y + Ui.SF(2.5f), k, k), Color.White);
            if (Focused && ShowFocusCues)
                Ui.DrawRound(g, new RectangleF(track.X - 2, track.Y - 2, track.Width + 4, track.Height + 4), sh / 2f + 2, Ui.Accent, 1.5f);
        }
    }

    /// <summary>圆角输入框宿主：白底 + 1px 边框 + 焦点绿色外圈。把 UiNumberBox / UiSelect 放进来。</summary>
    public class UiFieldPanel : Panel
    {
        public int Radius = 8;
        public bool Multiline;
        private bool _focused;
        public Color FillColor = Color.White;

        public UiFieldPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        /// <summary>监视内部子控件焦点，刷新描边。</summary>
        public void TrackFocus()
        {
            foreach (Control c in Controls) Hook(c);
        }

        private void Hook(Control c)
        {
            c.Enter += (s, e) => { _focused = true; Invalidate(); };
            c.Leave += (s, e) => { _focused = false; Invalidate(); };
            c.GotFocus += (s, e) => { _focused = true; Invalidate(); };
            c.LostFocus += (s, e) => { _focused = false; Invalidate(); };
            c.MouseDown += (s, e) => { try { c.Focus(); } catch { } };
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            // 启用态变化时同步右侧覆盖带颜色，避免禁用后残留白条 / 恢复后残留灰条
            bool en = Enabled && (Parent == null || Parent.Enabled);
            foreach (Control c in Controls)
                if (c is Panel && c.Name == "numStripCover")
                    c.BackColor = en ? FillColor : Ui.InputDisabledBg;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = Ui.SF(Radius);
            bool en = Enabled && (Parent == null || Parent.Enabled);
            Ui.FillRound(g, r, rad, en ? FillColor : Ui.InputDisabledBg);
            if (_focused && en)
            {
                var gr = RectangleF.Inflate(r, -Ui.SF(1.2f), -Ui.SF(1.2f));
                // 外圈淡绿光晕
                using (var glow = new Pen(Color.FromArgb(56, 31, 117, 87), Ui.SF(3.2f)))
                    g.DrawPath(glow, Ui.Round(RectangleF.Inflate(r, Ui.SF(1.4f), Ui.SF(1.4f)), rad + Ui.SF(1.4f)));
                Ui.DrawRound(g, r, rad, Ui.Hex("#1B352C"), Ui.SF(1.5f));
            }
            else
            {
                Ui.DrawRound(g, r, rad, en ? Ui.InputBorder : Ui.Hex("#E9E5DA"), 1f);
            }
        }
    }

    /// <summary>无边框 NumericUpDown（隐藏原生上下箭头），放进 UiFieldPanel 使用。</summary>
    public class UiNumberBox : NumericUpDown
    {
        public UiNumberBox()
        {
            BorderStyle = BorderStyle.None;
            TextAlign = HorizontalAlignment.Left;
            BackColor = Color.White;
            ForeColor = Ui.Ink;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HideSpin();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            HideSpin();
        }

        /// <summary>NumericUpDown 不自行绘制背景，原生化区域会露出父级底色；这里用自身 BackColor 铺满整个客户区。</summary>
        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            using (var b = new SolidBrush(BackColor))
                pevent.Graphics.FillRectangle(b, ClientRectangle);
        }

        /// <summary>高 DPI 缩放下 NumericUpDown 会在底边描出原生按钮残影，绘制后铺满自身底色彻底覆盖。</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var b = new SolidBrush(BackColor))
                e.Graphics.FillRectangle(b, ClientRectangle);
        }

        /// <summary>用与输入框同色的小面板盖住数字框右侧原生按钮位的 16px 空带（UpDownButtons 移除后该区域会透出父级底色）。
        /// 宿主的 Layout 里调用；返回覆盖面板以便换色。</summary>
        public static Panel EnsureStripCover(Control host, NumericUpDown num, Color fill)
        {
            Control edit = null;
            foreach (Control c in num.Controls) if (c.GetType().Name == "UpDownEdit") { edit = c; break; }
            if (edit == null || host == null) return null;
            int x = num.Left + edit.Right;
            int w = host.Width - 2 - x; // 留出右侧 1px 圆角边框
            Panel cover = null;
            foreach (Control c in host.Controls) if (c is Panel && c.Name == "numStripCover") { cover = (Panel)c; break; }
            if (w <= 1) { if (cover != null) cover.Visible = false; return cover; }
            if (cover == null)
            {
                cover = new Panel { Name = "numStripCover", TabStop = false };
                host.Controls.Add(cover);
                var n = num;
                cover.MouseDown += (s, e) => { try { n.Focus(); } catch { } };
            }
            // 宿主禁用时（如未导入存档）必须跟 UiFieldPanel.OnPaint 一样用禁用底色，
            // 否则这条覆盖带会保持白色，在灰色输入框右侧露出一条突兀的白条。
            bool en = host.Enabled && (host.Parent == null || host.Parent.Enabled);
            cover.BackColor = en ? fill : Ui.InputDisabledBg;
            // 覆盖带必须完整盖住数字框本体高度（原生 UpDown 按钮随数字框高度贴顶/贴底；
            // 若只盖 host.Height-4，在矮宿主(如20px)会从上下各露出 1px 原生按钮边线，且压掉输入框圆角边框）。
            int cy = Math.Max(2, num.Top);
            int cbot = Math.Min(host.Height - 2, num.Bottom);
            if (cbot - cy < 4)
            {
                cy = Math.Max(1, Math.Min(num.Top, host.Height - 5));
                cbot = Math.Min(host.Height - 1, Math.Max(cy + 4, num.Bottom));
            }
            cover.SetBounds(x, cy, w, Math.Max(4, cbot - cy));
            cover.Visible = true;
            cover.BringToFront();
            return cover;
        }

        /// <summary>移除原生上下按钮子控件。外层宿主用「控件比宿主宽 16px 并裁剪」让编辑区铺满，无需再改写编辑区尺寸。</summary>
        /// <summary>移除原生上下按钮，并让编辑区铺满整个数字框（高 DPI 缩放下不会在右侧露出按钮残影）。</summary>
        private void HideSpin()
        {
            Control edit = null;
            for (int i = Controls.Count - 1; i >= 0; i--)
            {
                Control c = Controls[i];
                string n = c.GetType().Name;
                if (n == "UpDownButtons")
                {
                    Controls.Remove(c);
                    try { c.Dispose(); } catch { }
                }
                else if (n == "UpDownEdit") edit = c;
            }
            if (edit != null && edit.Width != ClientSize.Width && ClientSize.Width > 0)
                edit.Width = ClientSize.Width;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            HideSpin();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            HideSpin();
        }
    }
}