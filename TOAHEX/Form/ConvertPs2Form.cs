using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>转换方向切换磁贴：3DS → PS2 / PS2 → 3DS（点击切换）。</summary>
    internal sealed class ConvertDirectionTile : Control
    {
        public bool Active;
        public bool Beta;                       // 右上角 BETA 角标（功能仍在验证的方向）
        public string LeftBadge = "3DS";
        public string RightBadge = "PS2";
        private bool _hover;

        public ConvertDirectionTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Paper);

            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 4f);
            float rad = Ui.SF(14);
            Ui.FillRound(g, r, rad, Active ? Ui.Mint : Color.White);
            Color border = Active ? Ui.Accent : (_hover ? Ui.Faint3 : Ui.Line);
            Ui.DrawRound(g, r, rad, border, Active ? 1.8f : 1f);

            var font = Ui.Font(15.5f, true, true);
            float pillH = Ui.SF(34);
            float pillW = Math.Max(Ui.SF(58), Ui.TextWidth(LeftBadge, font) + Ui.SF(26));
            float pillW2 = Math.Max(Ui.SF(58), Ui.TextWidth(RightBadge, font) + Ui.SF(26));
            float arrowW = Ui.SF(44);
            float total = pillW + arrowW + pillW2;
            float x = (Width - total) / 2f;
            float y = (Height - 4f - pillH) / 2f;
            var left = new RectangleF(x, y, pillW, pillH);
            var right = new RectangleF(x + pillW + arrowW, y, pillW2, pillH);
            Color pillBack = Active ? Ui.Accent : Ui.ChipPlainBg;
            Color pillFore = Active ? Color.White : Ui.Ink;
            Ui.FillRound(g, left, Ui.SF(9), pillBack);
            Ui.FillRound(g, right, Ui.SF(9), pillBack);
            TextRenderer.DrawText(g, LeftBadge, font, Rectangle.Round(left), pillFore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, RightBadge, font, Rectangle.Round(right), pillFore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // 单向箭头
            float ay = y + pillH / 2f;
            float ax1 = left.Right + Ui.SF(7);
            float ax2 = right.Left - Ui.SF(7);
            Color arrowColor = Active ? Ui.Accent : Ui.Ink3;
            using (var pen = new Pen(arrowColor, Ui.SF(2.3f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, ax1, ay, ax2, ay);
                float hs = Ui.SF(5.5f);
                g.DrawLine(pen, ax2 - hs, ay - hs, ax2, ay);
                g.DrawLine(pen, ax2 - hs, ay + hs, ax2, ay);
            }

            // 右上角 BETA 角标：提示该方向仍在验证
            if (Beta)
            {
                var bf = Ui.Font(9f, true, true);
                const string bt = "BETA";
                float bw = Ui.TextWidth(bt, bf) + Ui.SF(14);
                float bh = Ui.SF(17);
                var badge = new RectangleF(Width - bw - Ui.SF(10), Ui.SF(8), bw, bh);
                Ui.FillRound(g, badge, bh / 2f, Ui.Pending);
                TextRenderer.DrawText(g, bt, bf, Rectangle.Round(badge), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>拖放转换区：整块区域支持点击选文件与拖入文件/文件夹。</summary>
    internal sealed class ConvertDropZone : Control
    {
        public bool IsDragOver;
        public string Line1 = "";
        public string Line2 = "";
        public string Line3 = "";

        public ConvertDropZone()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Paper);

            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 4f);
            float rad = Ui.SF(14);
            Ui.FillRound(g, r, rad, IsDragOver ? Ui.Mint : Color.White);
            using (var pen = new Pen(IsDragOver ? Ui.Accent : Ui.Line, Ui.SF(1.6f)))
            {
                pen.DashStyle = DashStyle.Dash;
                pen.DashPattern = new[] { Ui.SF(5f), Ui.SF(3.5f) };
                using (var path = Ui.Round(r, rad))
                    g.DrawPath(pen, path);
            }

            // 圆形向下箭头图标
            float cx = Width / 2f;
            float cy = Ui.SF(36f);
            float radCircle = Ui.SF(17f);
            using (var brush = new SolidBrush(IsDragOver ? Ui.Accent : Ui.Mint))
                g.FillEllipse(brush, cx - radCircle, cy - radCircle, radCircle * 2, radCircle * 2);
            using (var pen = new Pen(IsDragOver ? Color.White : Ui.Accent, Ui.SF(2.4f))
            { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float top = cy - Ui.SF(7f), bot = cy + Ui.SF(5f);
                g.DrawLine(pen, cx, top, cx, bot);
                float hs = Ui.SF(4.6f);
                g.DrawLine(pen, cx - hs, bot - hs, cx, bot);
                g.DrawLine(pen, cx + hs, bot - hs, cx, bot);
            }

            int y1 = Ui.S(64), y2 = Ui.S(96), y3 = Ui.S(124);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (!string.IsNullOrEmpty(Line1))
                TextRenderer.DrawText(g, Line1, Ui.Font(13.5f, true), new Rectangle(Ui.S(14), y1, Width - Ui.S(28), Ui.S(26)),
                    Ui.Ink, flags);
            if (!string.IsNullOrEmpty(Line2))
                TextRenderer.DrawText(g, Line2, Ui.Font(11.5f), new Rectangle(Ui.S(14), y2, Width - Ui.S(28), Ui.S(22)),
                    Ui.Ink2, flags);
            if (!string.IsNullOrEmpty(Line3))
                TextRenderer.DrawText(g, Line3, Ui.Font(11f), new Rectangle(Ui.S(14), y3, Width - Ui.S(28), Ui.S(22)),
                    Ui.Faint2, flags);
        }
    }

    /// <summary>
    /// 存档转换（简化版）：拖入 3DS/PS2 存档自动识别方向并立即转换；系统存档可选。
    /// 顶部为 3DS ⇄ PS2 双向箭头图标。
    /// </summary>
    public class ConvertPs2Form : Form
    {
        private enum Direction { DsToPs2, Ps2ToDs }
        private enum ResultKind { None, Info, Success, Error }

        private ConvertDirectionTile _tileDsToPs2;
        private ToolTip _betaTip;
        private ConvertDirectionTile _tilePs2ToDs;
        private ConvertDropZone _dropZone;
        private Label _lblTitle;
        private Label _lblOutput;
        private UiButton _btnOutDir;
        private UiButton _btnConvert;
        private Label _lblResult;

        private Direction _direction = Direction.DsToPs2;
        private string _mainPath;
        private string _sysPath;
        private string _outDirOverride;

        private ResultKind _resultKind = ResultKind.None;
        private string _resultMainName;
        private int _resultMainLen;
        private uint _resultMapId;
        private string _resultSysName;
        private int _resultSysLen;
        private string _resultMessage;

        public ConvertPs2Form(string prefillMain = null, string prefillSys = null, Icon icon = null)
        {
            AutoScaleMode = AutoScaleMode.None;
            UiDialogKit.PrepareForm(this, 640, 500);
            if (icon != null) this.Icon = icon;
            Text = LangText("PS2 ↔ 3DS 存档转换", "PS2 ↔ 3DS セーブ変換");

            int cw = ClientSize.Width;

            _lblTitle = new Label
            {
                AutoSize = false, Font = Ui.Font(15f, true), ForeColor = Ui.Ink, BackColor = Ui.Paper,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            _lblTitle.SetBounds(Ui.S(18), Ui.S(12), cw - Ui.S(36), Ui.S(24));
            Controls.Add(_lblTitle);

            int gap = Ui.S(12);
            int tileW = (cw - Ui.S(36) - gap) / 2;
            int tileH = Ui.S(86);
            int tileY = Ui.S(42);
            _tileDsToPs2 = new ConvertDirectionTile { LeftBadge = "3DS", RightBadge = "PS2", Active = true, Beta = true };
            _tileDsToPs2.SetBounds(Ui.S(18), tileY, tileW, tileH);
            _tileDsToPs2.Click += (s, e) => SelectDirection(Direction.DsToPs2);
            Controls.Add(_tileDsToPs2);
            _betaTip = new ToolTip();
            _betaTip.SetToolTip(_tileDsToPs2,
                LangText("Beta：3DS→PS2 转换仍在验证，转换前请保留原始存档备份",
                         "Beta：3DS→PS2 変換は検証中。元のセーブを必ずバックアップしてください"));
            _tilePs2ToDs = new ConvertDirectionTile { LeftBadge = "PS2", RightBadge = "3DS", Active = false };
            _tilePs2ToDs.SetBounds(Ui.S(18) + tileW + gap, tileY, tileW, tileH);
            _tilePs2ToDs.Click += (s, e) => SelectDirection(Direction.Ps2ToDs);
            Controls.Add(_tilePs2ToDs);

            _dropZone = new ConvertDropZone();
            _dropZone.SetBounds(Ui.S(18), Ui.S(140), cw - Ui.S(36), Ui.S(168));
            _dropZone.Click += (s, e) => ChooseFiles();
            Controls.Add(_dropZone);

            _lblOutput = new Label
            {
                AutoSize = false, Font = Ui.Font(11.5f), ForeColor = Ui.Ink2, BackColor = Ui.Paper,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            _lblOutput.SetBounds(Ui.S(20), Ui.S(318), cw - Ui.S(160), Ui.S(28));
            Controls.Add(_lblOutput);

            _btnOutDir = new UiButton
            {
                Kind = UiButtonKind.Soft, Text = LangText("输出目录…", "出力フォルダ…"),
                Font = Ui.Font(11.5f, true), BackColor = Ui.Paper
            };
            _btnOutDir.SetBounds(cw - Ui.S(18) - Ui.S(126), Ui.S(317), Ui.S(126), Ui.S(30));
            _btnOutDir.Click += (s, e) => ChooseOutputDir();
            Controls.Add(_btnOutDir);

            _lblResult = new Label
            {
                AutoSize = false, Font = Ui.Font(11.5f), ForeColor = Ui.Ink2, BackColor = Ui.Paper,
                TextAlign = ContentAlignment.TopLeft, UseMnemonic = false
            };
            _lblResult.SetBounds(Ui.S(20), Ui.S(354), cw - Ui.S(40), Ui.S(88));
            Controls.Add(_lblResult);

            _btnConvert = new UiButton
            {
                Kind = UiButtonKind.Primary, Text = LangText("开始转换", "変換開始"),
                Font = Ui.Font(13f, true), BackColor = Ui.Paper
            };
            _btnConvert.SetBounds(cw - Ui.S(18) - Ui.S(124), ClientSize.Height - Ui.S(16) - Ui.S(36), Ui.S(124), Ui.S(36));
            _btnConvert.Click += (s, e) => RunConversion();
            Controls.Add(_btnConvert);
            AcceptButton = _btnConvert;

            // 预填（从主界面携带当前 PS2 存档进入）
            if (!string.IsNullOrEmpty(prefillMain) || !string.IsNullOrEmpty(prefillSys))
            {
                _direction = Direction.Ps2ToDs;
                if (!string.IsNullOrEmpty(prefillMain) && File.Exists(prefillMain)) _mainPath = prefillMain;
                if (!string.IsNullOrEmpty(prefillSys) && File.Exists(prefillSys)) _sysPath = prefillSys;
                if (_mainPath != null)
                    SetInfo(string.Format(LangText("已选择主存档：{0}（点击「开始转换」）", "メインセーブを選択：{0}（「変換開始」をクリック）"),
                        Path.GetFileName(_mainPath)));
                else if (!string.IsNullOrEmpty(_sysPath))
                    SetInfo(LangText("已选择系统存档，请拖入对应的主存档", "システムセーブを選択しました。対応するメインセーブをドロップしてください"));
            }

            EnableDropRecursive(this);
            LanguageConfig.LanguageChanged += OnLanguageChanged;
            Disposed += (s, e) => LanguageConfig.LanguageChanged -= OnLanguageChanged;
            UpdateDirectionUi();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            try { ApplyLanguage(); } catch { }
        }

        private void ApplyLanguage()
        {
            if (IsDisposed) return;
            Text = LangText("PS2 ↔ 3DS 存档转换", "PS2 ↔ 3DS セーブ変換");
            if (_lblTitle != null) _lblTitle.Text = LangText("PS2 ↔ 3DS 存档转换", "PS2 ↔ 3DS セーブ変換");
            if (_btnOutDir != null) _btnOutDir.Text = LangText("输出目录…", "出力フォルダ…");
            if (_btnConvert != null) _btnConvert.Text = LangText("开始转换", "変換開始");
            if (_betaTip != null && _tileDsToPs2 != null)
                _betaTip.SetToolTip(_tileDsToPs2,
                    LangText("Beta：3DS→PS2 转换仍在验证，转换前请保留原始存档备份",
                             "Beta：3DS→PS2 変換は検証中。元のセーブを必ずバックアップしてください"));
            UpdateDirectionUi();
            RenderResult();
            Invalidate(true);
        }

        private string LangText(string cn, string jp)
        {
            return Lang.T(cn, jp);
        }

        private void SelectDirection(Direction dir)
        {
            if (_direction == dir) return;
            _direction = dir;
            if (!string.IsNullOrEmpty(_mainPath) && !MatchesDirection(_mainPath, dir, true)) _mainPath = null;
            if (!string.IsNullOrEmpty(_sysPath) && !MatchesDirection(_sysPath, dir, false)) _sysPath = null;
            _resultKind = ResultKind.None;
            _resultMessage = null;
            RenderResult();
            UpdateDirectionUi();
        }

        private void UpdateDirectionUi()
        {
            _tileDsToPs2.Active = _direction == Direction.DsToPs2;
            _tilePs2ToDs.Active = _direction == Direction.Ps2ToDs;
            _tileDsToPs2.Invalidate();
            _tilePs2ToDs.Invalidate();
            if (_direction == Direction.DsToPs2)
            {
                _dropZone.Line1 = LangText("拖入 3DS 主存档（TOA_XXX），再点击「开始转换」",
                    "3DS メインセーブ（TOA_XXX）をドロップし、「変換開始」をクリック");
            }
            else
            {
                _dropZone.Line1 = LangText("拖入 PS2 主存档，再点击「开始转换」",
                    "PS2 メインセーブをドロップし、「変換開始」をクリック");
            }
            _dropZone.Line2 = LangText("系统存档可选：与主存档一起拖入即可同时转换",
                "システムセーブは任意：メインセーブと一緒にドロップで同時変換");
            _dropZone.Line3 = LangText("也可点击此区域选择文件；拖入文件夹可更改输出目录",
                "クリックでファイル選択；フォルダーをドロップで出力先を変更");
            _dropZone.Invalidate();
            UpdateOutputLabel();
        }

        private void UpdateOutputLabel()
        {
            string dir = ResolveOutputDir();
            string shown = string.IsNullOrEmpty(dir)
                ? LangText("（自动：与主存档同目录）", "（自動：メインセーブと同じフォルダー）")
                : dir;
            _lblOutput.Text = string.Format(LangText("输出目录：{0}", "出力フォルダ：{0}"), shown);
        }

        private string ResolveOutputDir()
        {
            if (!string.IsNullOrEmpty(_outDirOverride)) return _outDirOverride;
            if (!string.IsNullOrEmpty(_mainPath))
            {
                try { return Path.GetDirectoryName(_mainPath); } catch { }
            }
            return null;
        }

        private static bool IsDirectory(string p)
        {
            try { return Directory.Exists(p); } catch { return false; }
        }

        private static bool MatchesDirection(string path, Direction dir, bool main)
        {
            try
            {
                if (!File.Exists(path)) return false;
                long len = new FileInfo(path).Length;
                if (main)
                    return dir == Direction.DsToPs2 ? len == Ds3dsToPs2Converter.DsMainSize : len == Ps2To3dsConverter.Ps2MainSize;
                return dir == Direction.DsToPs2 ? len == Ds3dsToPs2Converter.DsSysSize : len == Ps2To3dsConverter.Ps2SysSize;
            }
            catch { return false; }
        }

        // ===== 拖放 =====

        private void EnableDropRecursive(Control c)
        {
            if (c == null) return;
            c.AllowDrop = true;
            c.DragEnter += OnDragEnter;
            c.DragLeave += OnDragLeave;
            c.DragDrop += OnDragDrop;
            foreach (Control child in c.Controls)
                EnableDropRecursive(child);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                if (!_dropZone.IsDragOver) { _dropZone.IsDragOver = true; _dropZone.Invalidate(); }
            }
            else e.Effect = DragDropEffects.None;
        }

        private void OnDragLeave(object sender, EventArgs e)
        {
            if (_dropZone.IsDragOver) { _dropZone.IsDragOver = false; _dropZone.Invalidate(); }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            _dropZone.IsDragOver = false;
            _dropZone.Invalidate();
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null && paths.Length > 0) ProcessPaths(paths);
        }

        private void ChooseFiles()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = LangText("选择存档文件", "セーブファイルを選択");
                dlg.Filter = LangText("存档文件|*.*", "セーブファイル|*.*");
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    ProcessPaths(dlg.FileNames);
            }
        }

        private void ChooseOutputDir()
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = LangText("选择输出目录", "出力フォルダを選択");
                if (!string.IsNullOrEmpty(_outDirOverride) && Directory.Exists(_outDirOverride))
                    dlg.SelectedPath = _outDirOverride;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _outDirOverride = dlg.SelectedPath;
                    UpdateOutputLabel();
                    if (_mainPath != null) SetInfo(string.Format(LangText("输出目录已设为：{0}", "出力フォルダを設定しました：{0}"), _outDirOverride));
                }
            }
        }

        private void ProcessPaths(string[] paths)
        {
            if (paths == null || paths.Length == 0) return;
            string newMain = null;
            Direction? mainDir = null;
            string newSys = null;
            Direction? sysDir = null;
            bool sawDir = false;
            string firstError = null;

            foreach (string p in paths)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (IsDirectory(p))
                {
                    _outDirOverride = p;
                    sawDir = true;
                    continue;
                }
                try
                {
                    if (!File.Exists(p)) continue;
                    long len = new FileInfo(p).Length;
                    if (len == Ds3dsToPs2Converter.DsMainSize)
                    {
                        newMain = p; mainDir = Direction.DsToPs2;
                    }
                    else if (len == Ps2To3dsConverter.Ps2MainSize)
                    {
                        newMain = p; mainDir = Direction.Ps2ToDs;
                    }
                    else if (len == Ds3dsToPs2Converter.DsSysSize)
                    {
                        newSys = p; sysDir = Direction.DsToPs2;
                    }
                    else if (len == Ps2To3dsConverter.Ps2SysSize)
                    {
                        newSys = p; sysDir = Direction.Ps2ToDs;
                    }
                    else if (firstError == null)
                    {
                        firstError = string.Format(LangText("不支持的文件：{0}（{1} 字节）", "対応していないファイル：{0}（{1} バイト）"),
                            Path.GetFileName(p), len);
                    }
                }
                catch
                {
                    if (firstError == null) firstError = p;
                }
            }

            if (mainDir != null)
            {
                if (mainDir.Value != _direction)
                {
                    UpdateOutputLabel();
                    SetError(LangText("文件与当前转换方向不匹配，请点击上方切换方向",
                        "ファイルが現在の変換方向と一致しません。上部の方向をクリックして切り替えてください"));
                    return;
                }
                _mainPath = newMain;
                if (newSys != null)
                {
                    if (sysDir == _direction) _sysPath = newSys;
                    else
                    {
                        _sysPath = null;
                        if (firstError == null)
                            firstError = LangText("系统存档与主存档平台不匹配", "システムセーブとメインセーブの機種が一致しません");
                    }
                }
                else
                {
                    // 仅拖入主存档：保留先前已选/预填且平台匹配的系统存档，只清掉不匹配的残留项
                    if (!string.IsNullOrEmpty(_sysPath) && File.Exists(_sysPath))
                    {
                        long sl = 0;
                        try { sl = new FileInfo(_sysPath).Length; } catch { }
                        bool match = (_direction == Direction.DsToPs2 && sl == Ds3dsToPs2Converter.DsSysSize)
                                  || (_direction == Direction.Ps2ToDs && sl == Ps2To3dsConverter.Ps2SysSize);
                        if (!match) _sysPath = null;
                    }
                    else _sysPath = null;
                }
                UpdateDirectionUi();
                if (firstError != null) SetError(firstError);
                else
                {
                    string msg = string.Format(LangText("已选择主存档：{0}（点击「开始转换」）", "メインセーブを選択：{0}（「変換開始」をクリック）"),
                        Path.GetFileName(_mainPath));
                    if (!string.IsNullOrEmpty(_sysPath) && File.Exists(_sysPath))
                        msg += LangText("，同时已选系统存档：", "／システムセーブ：") + Path.GetFileName(_sysPath);
                    SetInfo(msg);
                }
                return;
            }

            if (sysDir != null)
            {
                if (sysDir.Value != _direction)
                {
                    UpdateOutputLabel();
                    SetError(LangText("文件与当前转换方向不匹配，请点击上方切换方向",
                        "ファイルが現在の変換方向と一致しません。上部の方向をクリックして切り替えてください"));
                    return;
                }
                _sysPath = newSys;
                UpdateDirectionUi();
                if (!string.IsNullOrEmpty(_mainPath) && MatchesDirection(_mainPath, _direction, true))
                    SetInfo(string.Format(LangText("已选择主存档：{0}（点击「开始转换」）", "メインセーブを選択：{0}（「変換開始」をクリック）"),
                        Path.GetFileName(_mainPath)));
                else
                    SetInfo(LangText("已选择系统存档，请拖入对应的主存档", "システムセーブを選択しました。対応するメインセーブをドロップしてください"));
                return;
            }

            if (sawDir)
            {
                UpdateDirectionUi();
                SetInfo(string.Format(LangText("输出目录已设为：{0}", "出力フォルダを設定しました：{0}"), _outDirOverride));
                return;
            }
            if (firstError != null) SetError(firstError);
        }

        // ===== 转换 =====

        private void RunConversion()
        {
            if (string.IsNullOrEmpty(_mainPath) || !File.Exists(_mainPath))
            {
                SetInfo(LangText("请先拖入主存档", "先にメインセーブをドロップしてください"));
                return;
            }
            try
            {
                string outDir = ResolveOutputDir();
                if (string.IsNullOrEmpty(outDir)) outDir = Path.GetDirectoryName(_mainPath);
                if (string.IsNullOrEmpty(outDir)) throw new InvalidOperationException("output directory empty");

                if (_direction == Direction.DsToPs2)
                {
                    byte[] dsMain = File.ReadAllBytes(_mainPath);
                    if (dsMain.Length != Ds3dsToPs2Converter.DsMainSize)
                        throw new InvalidOperationException(string.Format(
                            LangText("3DS 主存档大小应为 {0} 字节，实际 {1} 字节。", "3DS メインセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                            Ds3dsToPs2Converter.DsMainSize, dsMain.Length));
                    string slotName = DetectSlotName(_mainPath);
                    byte[] ps2 = Ds3dsToPs2Converter.ConvertMain(dsMain, Ds3dsToPs2Converter.LoadEmbeddedPs2Template(), SlotFromName(slotName));
                    Ds3dsToPs2Converter.VerifyMain(ps2);
                    string slotNum = slotName.Substring(4);
                    // PS2 记忆卡命名：日版 BISLPS-25586_TOA_XXX / 美版 BASLUS-21386_TOA_XXX
                    // 依据 3DS 存档头部 0x4C 地点名判断区域（纯 ASCII → 美版/英文版，否则日版/中文版）
                    string ps2Prefix = IsUsEnglish3dsSave(dsMain) ? "BASLUS-21386" : "BISLPS-25586";
                    string outFile = Path.Combine(outDir, ps2Prefix + "_TOA_" + slotNum);

                    // 先完成系统存档的读取/转换/校验，全部通过后再统一写盘（避免失败留下半成品主档）
                    byte[] ps2Sys = null; string sysFile = null;
                    if (!string.IsNullOrEmpty(_sysPath) && File.Exists(_sysPath))
                    {
                        byte[] dsSys = File.ReadAllBytes(_sysPath);
                        if (dsSys.Length != Ds3dsToPs2Converter.DsSysSize)
                            throw new InvalidOperationException(string.Format(
                                LangText("3DS 系统存档大小应为 {0} 字节，实际 {1} 字节。", "3DS システムセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                                Ds3dsToPs2Converter.DsSysSize, dsSys.Length));
                        ps2Sys = Ds3dsToPs2Converter.ConvertSystem(dsSys, Ds3dsToPs2Converter.LoadEmbeddedPs2SysTemplate());
                        Ds3dsToPs2Converter.VerifySystem(ps2Sys);
                        sysFile = Path.Combine(outDir, ps2Prefix + "_TOASYS");
                    }

                    Directory.CreateDirectory(outDir);
                    File.WriteAllBytes(outFile, ps2);
                    string sysName = null; int sysLen = 0;
                    if (ps2Sys != null)
                    {
                        File.WriteAllBytes(sysFile, ps2Sys);
                        sysName = Path.GetFileName(sysFile); sysLen = ps2Sys.Length;
                    }
                    SetSuccess(Path.GetFileName(outFile), ps2.Length, BitConverter.ToUInt32(ps2, 0x52C), sysName, sysLen);
                }
                else
                {
                    byte[] ps2Main = File.ReadAllBytes(_mainPath);
                    if (ps2Main.Length != Ps2To3dsConverter.Ps2MainSize)
                        throw new InvalidOperationException(string.Format(
                            LangText("PS2 主存档大小应为 {0} 字节，实际 {1} 字节。", "PS2 メインセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                            Ps2To3dsConverter.Ps2MainSize, ps2Main.Length));
                    string slotName = DetectSlotName(_mainPath);
                    byte[] main = Ps2To3dsConverter.ConvertMain(ps2Main, Ps2To3dsConverter.LoadEmbeddedTemplate(), SlotFromName(slotName));
                    Ps2To3dsConverter.VerifyMain(main);

                    // 先完成系统存档的读取/转换/校验，全部通过后再统一写盘
                    byte[] sys = null;
                    if (!string.IsNullOrEmpty(_sysPath) && File.Exists(_sysPath))
                    {
                        byte[] ps2Sys = File.ReadAllBytes(_sysPath);
                        if (ps2Sys.Length != Ps2To3dsConverter.Ps2SysSize)
                            throw new InvalidOperationException(string.Format(
                                LangText("PS2 系统存档大小应为 {0} 字节，实际 {1} 字节。", "PS2 システムセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                                Ps2To3dsConverter.Ps2SysSize, ps2Sys.Length));
                        sys = Ps2To3dsConverter.ConvertSystem(ps2Sys);
                        Ps2To3dsConverter.VerifySystem(sys);
                    }

                    string slotDir = Path.Combine(outDir, slotName);
                    Directory.CreateDirectory(slotDir);
                    string outFile = Path.Combine(slotDir, slotName);
                    File.WriteAllBytes(outFile, main);
                    string sysName = null; int sysLen = 0;
                    if (sys != null)
                    {
                        string sysDir = Path.Combine(outDir, "TOASYS");
                        Directory.CreateDirectory(sysDir);
                        string sysFile = Path.Combine(sysDir, "TOASYS");
                        File.WriteAllBytes(sysFile, sys);
                        sysName = "TOASYS\\TOASYS"; sysLen = sys.Length;
                    }
                    SetSuccess(slotName + "\\" + slotName, main.Length, BitConverter.ToUInt32(main, 0x528), sysName, sysLen);
                }
                UpdateOutputLabel();
            }
            catch (Exception ex)
            {
                SetError(ex.Message);
            }
        }

        /// <summary>TOA_002 → 2（无法解析时 0）。</summary>
        private static int SlotFromName(string slotName)
        {
            if (string.IsNullOrEmpty(slotName) || slotName.Length <= 4) return 0;
            int slot;
            return int.TryParse(slotName.Substring(4), out slot) && slot >= 0 ? slot : 0;
        }

        private void SetSuccess(string mainName, int mainLen, uint mapId, string sysName, int sysLen)
        {
            _resultKind = ResultKind.Success;
            _resultMainName = mainName;
            _resultMainLen = mainLen;
            _resultMapId = mapId;
            _resultSysName = sysName;
            _resultSysLen = sysLen;
            _resultMessage = null;
            RenderResult();
        }

        private void SetInfo(string msg)
        {
            _resultKind = ResultKind.Info;
            _resultMessage = msg;
            RenderResult();
        }

        private void SetError(string msg)
        {
            _resultKind = ResultKind.Error;
            _resultMessage = msg;
            RenderResult();
        }

        private void RenderResult()
        {
            if (_lblResult == null) return;
            switch (_resultKind)
            {
                case ResultKind.Success:
                    var sb = new StringBuilder();
                    sb.Append(string.Format(
                        LangText("转换完成：{0}（{1} 字节，校验和通过，地图ID：{2}）",
                                 "変換完了：{0}（{1} バイト、チェックサムOK、マップID：{2}）"),
                        _resultMainName, _resultMainLen, _resultMapId));
                    if (!string.IsNullOrEmpty(_resultSysName))
                        sb.Append("\n").Append(string.Format(
                            LangText("系统存档：{0}（{1} 字节，校验和通过）", "システムセーブ：{0}（{1} バイト、チェックサムOK）"),
                            _resultSysName, _resultSysLen));
                    _lblResult.ForeColor = Ui.Valid;
                    _lblResult.Text = sb.ToString();
                    break;
                case ResultKind.Info:
                    _lblResult.ForeColor = Ui.Ink2;
                    _lblResult.Text = _resultMessage ?? "";
                    break;
                case ResultKind.Error:
                    _lblResult.ForeColor = Ui.DangerText;
                    _lblResult.Text = string.Format(LangText("转换失败：{0}", "変換失敗：{0}"), _resultMessage ?? "");
                    break;
                default:
                    _lblResult.Text = "";
                    break;
            }
        }

        /// <summary>3DS 存档头部 0x4C 地点名是否为纯可打印 ASCII（美版/英文 3DS 存档；日版/中文版为 Shift-JIS/TBL 非 ASCII）。</summary>
        private static bool IsUsEnglish3dsSave(byte[] dsMain)
        {
            if (dsMain == null || dsMain.Length <= 0x50) return false;
            int end = 0x4C;
            while (end < 0x8C && dsMain[end] != 0) end++;
            if (end == 0x4C) return false;
            for (int i = 0x4C; i < end; i++)
            {
                byte b = dsMain[i];
                if (b < 0x20 || b > 0x7E) return false;
            }
            return true;
        }

        /// <summary>从文件名识别 3DS 槽位名：TOA_001 / *_TOA_001 → TOA_001；无法识别默认 TOA_000。</summary>
        private static string DetectSlotName(string path)
        {
            string name = Path.GetFileNameWithoutExtension((path ?? string.Empty).Trim());
            if (name.Length > 4 && name.StartsWith("TOA_", StringComparison.OrdinalIgnoreCase))
            {
                int slot;
                if (int.TryParse(name.Substring(4), out slot) && slot >= 0 && slot <= 999)
                    return string.Format("TOA_{0:D3}", slot);
            }
            int idx = name.LastIndexOf("_TOA_", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int slot;
                if (int.TryParse(name.Substring(idx + 5), out slot) && slot >= 0 && slot <= 999)
                    return string.Format("TOA_{0:D3}", slot);
            }
            return "TOA_000";
        }
    }
}
