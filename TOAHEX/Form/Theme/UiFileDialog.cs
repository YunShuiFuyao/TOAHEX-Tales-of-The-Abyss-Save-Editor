using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 主题化存档文件对话框：替代 OpenFileDialog / SaveFileDialog。
    /// 完整目录浏览（此电脑→磁盘→文件夹→存档文件）+ 文件名输入 + 系统原生对话框逃生舱。
    /// </summary>
    public class UiFileDialog : Form
    {
        private enum EntryKind { Computer, Drive, Folder, File }
        private class Entry
        {
            public EntryKind Kind;
            public string Name;
            public string FullPath;
            public FileInfo File;
        }

        private readonly Label _lblTitle;
        private readonly TextBox _txtPath;
        private readonly UiButton _btnUp;
        private readonly UiButton _btnChange;
        private readonly UiButton _btnOk;
        private readonly UiButton _btnCancel;
        private readonly TextBox _txtName;
        private readonly UiFieldPanel _nameHost;
        private readonly Label _nameCap;
        private readonly ListBox _lst;
        private readonly Panel _listCard;
        private readonly Label _lblHint;

        private const string ComputerPath = "@computer";
        private string _curPath;
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly bool _saveMode;

        public string FileName { get; private set; }

        private static bool IsSaveFile(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = Path.GetFileName(name);
            return n.StartsWith("TOA_", StringComparison.OrdinalIgnoreCase)
                || n.Equals("TOASYS", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("TOASB", StringComparison.OrdinalIgnoreCase)
                || n.StartsWith("BISLPS-", StringComparison.OrdinalIgnoreCase);
        }

        private static string TypeLabel(Entry en)
        {
            switch (en.Kind)
            {
                case EntryKind.Computer: return Lang.T("此电脑", "PC");
                case EntryKind.Drive:
                    try
                    {
                        var di = new DriveInfo(en.FullPath);
                        string cap = di.IsReady && di.TotalSize > 0
                            ? string.Format("{0:N0} GB", di.TotalSize / (1024.0 * 1024 * 1024)) : "";
                        return Lang.T("磁盘", "ドライブ") + " " + en.Name.TrimEnd('\\', ':') + (cap.Length > 0 ? " · " + cap : "");
                    }
                    catch { return Lang.T("磁盘", "ドライブ"); }
                case EntryKind.Folder: return Lang.T("文件夹", "フォルダ");
                case EntryKind.File:
                    var f = en.File;
                    long len = f.Length;
                    string name = f.Name;
                    bool sys = name.Equals("TOASYS", StringComparison.OrdinalIgnoreCase) || len == 1860 || len == 1832;
                    bool ps2 = len == 49096 || len == 1832;
                    if (sys) return "TOASYS · " + (ps2 ? "PS2" : "3DS");
                    string slot = "";
                    var m = System.Text.RegularExpressions.Regex.Match(name, @"(\d{3})$");
                    if (m.Success) slot = " · " + Lang.T("槽", "スロット") + " " + m.Groups[1].Value;
                    return (ps2 ? Lang.T("主档 PS2", "メイン PS2") : Lang.T("主档 3DS", "メイン 3DS")) + slot;
            }
            return "";
        }

        private UiFileDialog(bool saveMode, string title, string initialFile)
        {
            _saveMode = saveMode;
            UiDialogKit.PrepareForm(this, 640, 480);
            Text = title;

            _lblTitle = new Label
            {
                Text = title,
                Font = Ui.Font(15f, true), ForeColor = Ui.Ink, BackColor = Color.White,
                AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            Controls.Add(_lblTitle);

            _btnUp = new UiButton { Kind = UiButtonKind.Outline, Text = Lang.T("上级", "上位"), BackColor = Color.White, Font = Ui.Font(12f, true) };
            _btnUp.Click += (s, e) => NavigateUp();
            Controls.Add(_btnUp);

            _btnChange = new UiButton { Kind = UiButtonKind.Outline, Text = Lang.T("更改文件夹…", "フォルダ変更…"), BackColor = Color.White, Font = Ui.Font(12f, true) };
            _btnChange.Click += (s, e) => OpenNativePicker();
            Controls.Add(_btnChange);

            // 地址栏：可选中复制，也可粘贴路径后回车直接跳转（在此电脑视图显示提示文字）
            _txtPath = new TextBox
            {
                Font = Ui.Font(11.5f), ForeColor = Ui.Ink2, BackColor = Color.White,
                BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Left,
                AutoSize = false, ShortcutsEnabled = true
            };
            _txtPath.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) JumpToPath(); };
            _txtPath.Enter += (s, e) => { try { _txtPath.SelectAll(); } catch { } }; // 点一下全选，方便 Ctrl+C 复制整条路径
            var pathTip = new ToolTip();
            pathTip.SetToolTip(_txtPath, Lang.T("可复制地址；粘贴路径后回车跳转", "パスをコピー可 · パスを貼り付けてEnterで移動"));
            Controls.Add(_txtPath);

            _listCard = new Panel { BackColor = Color.White };
            _lst = new ListBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Ui.Ink,
                Font = Ui.Font(12.5f),
                IntegralHeight = false,
                ItemHeight = Ui.S(34)
            };
            _lst.DrawMode = DrawMode.OwnerDrawFixed;
            _lst.DrawItem += ListDrawItem;
            _lst.SelectedIndexChanged += (s, e) =>
            {
                var en = CurrentEntry();
                if (en != null && en.Kind == EntryKind.File) _txtName.Text = en.Name;
                UpdatePreview();
            };
            _lst.DoubleClick += (s, e) =>
            {
                var en = CurrentEntry();
                if (en == null) return;
                if (en.Kind == EntryKind.File)
                {
                    _txtName.Text = en.Name;
                    if (Pick()) CloseWithOk();
                }
                else Navigate(en.FullPath); // 磁盘/文件夹 → 进入
            };
            _listCard.Controls.Add(_lst);
            Controls.Add(_listCard);

            _nameCap = new Label
            {
                Text = Lang.T("文件名:", "ファイル名:"),
                Font = Ui.Font(12f, true), ForeColor = Ui.Label, BackColor = Color.White,
                AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            Controls.Add(_nameCap);
            _nameHost = UiDialogKit.AddTextField(this, Ui.Paper, _txtName = new TextBox(), 0, 0, 100, 32);
            _txtName.Text = saveMode ? (string.IsNullOrEmpty(initialFile) ? "" : Path.GetFileName(initialFile)) : "";
            _txtName.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { Pick(); CloseWithOk(); } };

            _lblHint = new Label
            {
                Text = Lang.T("地址栏可复制/粘贴路径回车跳转 · 双击文件夹进入 · 双击存档文件打开", "アドレス欄でパスコピー/貼り付けEnter移動 · フォルダをダブルクリックで移動 · ファイルをダブルクリックで開く"),
                Font = Ui.Font(11f), ForeColor = Ui.Ink2, BackColor = Color.White,
                AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            Controls.Add(_lblHint);

            _btnCancel = new UiButton { Kind = UiButtonKind.Outline, Text = Lang.T("取消", "キャンセル"), BackColor = Color.White, DialogResult = DialogResult.Cancel };
            Controls.Add(_btnCancel);
            _btnOk = new UiButton { Kind = UiButtonKind.Primary, Text = saveMode ? Lang.T("保存", "保存") : Lang.T("读取", "読込"), BackColor = Ui.Paper };
            _btnOk.Click += (s, e) => { Pick(); CloseWithOk(); };
            Controls.Add(_btnOk);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            string initialDir = ResolveInitialDir(initialFile);
            string forceDir = Environment.GetEnvironmentVariable("TOAHEX_FILEDLG_DIR");
            if (!string.IsNullOrEmpty(forceDir)) initialDir = forceDir;
            if (Environment.GetEnvironmentVariable("TOAHEX_FILEDLG_COMPUTER") == "1") initialDir = ComputerPath;
            Navigate(string.IsNullOrEmpty(initialDir) ? ComputerPath : initialDir);
            LayoutControls();

            // DEBUG：在地址栏填入指定路径并回车，验证复制/粘贴跳转
            string jumpTo = Environment.GetEnvironmentVariable("TOAHEX_FILEDLG_JUMP");
            if (!string.IsNullOrEmpty(jumpTo))
            {
                var t = new Timer { Interval = 600 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); _txtPath.Text = jumpTo; JumpToPath(); };
                t.Start();
            }

            if (Environment.GetEnvironmentVariable("TOAHEX_FILEDLG_NATIVE") == "1")
            {
                var t = new Timer { Interval = 600 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); OpenNativePicker(); };
                t.Start();
            }
        }

        /// <summary>选中存档后在提示行显示初步信息（平台/槽位/大小），供读取前核对。</summary>
        private void UpdatePreview()
        {
            if (_lblHint == null) return;
            var en = CurrentEntry();
            if (en == null || en.Kind != EntryKind.File)
            {
                _lblHint.Text = Lang.T("地址栏可复制/粘贴路径回车跳转 · 双击文件夹进入 · 双击存档文件读取",
                                       "アドレス欄でパスコピー/貼り付けEnter移動 · フォルダをダブルクリックで移動 · ファイルをダブルクリックで読込");
                return;
            }
            _lblHint.Text = Lang.T("初步信息", "概算情報") + ": " + TypeLabel(en) + " · " + en.File.Length.ToString("N0") + " B";
        }

        private Entry CurrentEntry()
        {
            int i = _lst.SelectedIndex;
            return i >= 0 && i < _entries.Count ? _entries[i] : null;
        }

        private void CloseWithOk()
        {
            if (string.IsNullOrEmpty(FileName)) return;
            DialogResult = DialogResult.OK;
            Close();
        }

        private string ResolveInitialDir(string file)
        {
            try
            {
                if (!string.IsNullOrEmpty(file))
                {
                    string full = Path.GetFullPath(file);
                    if (File.Exists(full)) return Path.GetDirectoryName(full);
                    // 另存为/新建：路径尚不存在，但父目录存在时直接落到父目录
                    string parent = Path.GetDirectoryName(full);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent)) return parent;
                    // 传入的就是一个已存在的目录
                    if (Directory.Exists(full)) return full;
                }
                string cur = Directory.GetCurrentDirectory();
                if (Directory.Exists(cur) && Directory.GetFiles(cur).Any(f => IsSaveFile(f))) return cur;
            }
            catch { }
            return null; // 无合适目录 → 显示「此电脑」，由用户选磁盘
        }

        private void Navigate(string path)
        {
            try
            {
                _entries.Clear();
                if (path == ComputerPath)
                {
                    _curPath = ComputerPath;
                    foreach (var d in DriveInfo.GetDrives())
                        _entries.Add(new Entry { Kind = EntryKind.Drive, Name = d.Name, FullPath = d.Name });
                    _txtPath.Text = Lang.T("此电脑", "PC");
                }
                else
                {
                    var di = new DirectoryInfo(path);
                    if (!di.Exists) return;
                    _curPath = di.FullName;
                    // 具体文件夹内不再显示「此电脑」入口（回磁盘根用「上级」按钮）
                    foreach (var sub in di.GetDirectories().OrderBy(d => d.Name))
                        _entries.Add(new Entry { Kind = EntryKind.Folder, Name = sub.Name, FullPath = sub.FullName });
                    foreach (var f in di.GetFiles().Where(f => IsSaveFile(f.Name)).OrderBy(f => f.Name))
                        _entries.Add(new Entry { Kind = EntryKind.File, Name = f.Name, FullPath = f.FullName, File = f });
                    _txtPath.Text = di.FullName;
                }
                _lst.Items.Clear();
                foreach (var en in _entries) _lst.Items.Add(en.Name);
                if (_lst.Items.Count > 0) _lst.SelectedIndex = 0;
                UpdatePreview();
            }
            catch (Exception ex) { _lblHint.Text = ex.Message; }
        }

        private void NavigateUp()
        {
            try
            {
                if (_curPath == ComputerPath || string.IsNullOrEmpty(_curPath)) return;
                var di = new DirectoryInfo(_curPath);
                if (di.Parent != null) Navigate(di.Parent.FullName);
                else Navigate(ComputerPath); // 盘符根目录 → 此电脑
            }
            catch { Navigate(ComputerPath); }
        }

        /// <summary>地址栏回车：粘贴/输入的路径直接跳转；文件则切到其目录并填入文件名。</summary>
        private void JumpToPath()
        {
            string p = (_txtPath.Text ?? "").Trim().Trim('"');
            if (p.Length == 0) return;
            try
            {
                if (p == ComputerPath || p == Lang.T("此电脑", "PC") || p == Lang.T("此电脑（磁盘）", "PC（ドライブ）"))
                {
                    Navigate(ComputerPath);
                    return;
                }
                if (File.Exists(p))
                {
                    ApplyNativeSelection(p);
                    return;
                }
                if (Directory.Exists(p))
                {
                    Navigate(p);
                    return;
                }
                // 不存在但父目录存在：视作另存为的新文件路径
                string parent = Path.GetDirectoryName(Path.GetFullPath(p));
                if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                {
                    Navigate(parent);
                    _txtName.Text = Path.GetFileName(p);
                    return;
                }
                _lblHint.Text = Lang.T("找不到该路径", "パスが見つかりません") + ": " + p;
            }
            catch (Exception ex) { _lblHint.Text = ex.Message; }
        }

        private void OpenNativePicker()
        {
            try
            {
                // 「更改文件夹」：系统原生文件夹选择器，只选目录；选中后读取该目录下的存档初步信息
                string start = (_curPath != null && _curPath != ComputerPath && Directory.Exists(_curPath))
                    ? _curPath : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                using (var dlg = new FolderBrowserDialog
                {
                    Description = Lang.T("选择存档所在文件夹", "セーブデータのあるフォルダを選択"),
                    SelectedPath = start,
                    ShowNewFolderButton = false
                })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    Navigate(dlg.SelectedPath);
                    // 若目录内有存档，自动选中第一个并填入文件名（供读取）
                    if (_entries.Any(e => e.Kind == EntryKind.File))
                    {
                        int first = _entries.FindIndex(e => e.Kind == EntryKind.File);
                        _lst.SelectedIndex = first;
                        _txtName.Text = _entries[first].Name;
                    }
                }
            }
            catch (Exception ex) { _lblHint.Text = ex.Message; }
        }

        private void ApplyNativeSelection(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            string name = Path.GetFileName(path);
            if (Directory.Exists(dir)) Navigate(dir);
            _txtName.Text = name;
        }

        private bool Pick()
        {
            string name = (_txtName.Text ?? "").Trim();
            if (name.Length == 0) return false;
            if (string.IsNullOrEmpty(_curPath) || _curPath == ComputerPath) return false;
            FileName = Path.Combine(_curPath, name);
            return true;
        }

        private void ListDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _entries.Count) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var b = e.Bounds;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(sel ? Ui.Hex("#EAF3ED") : Color.White))
                g.FillRectangle(brush, b);
            var en = _entries[e.Index];
            Color nameColor = en.Kind == EntryKind.File ? Ui.Ink : Ui.Primary;
            Ui.DrawText(g, en.Name, Ui.Font(12.5f, true), nameColor,
                new RectangleF(b.X + Ui.SF(10), b.Y, Ui.SF(240), b.Height), Ui.LeftMid);
            Ui.DrawText(g, TypeLabel(en), Ui.Font(11f), Ui.Ink2,
                new RectangleF(b.X + Ui.SF(252), b.Y, Ui.SF(180), b.Height), Ui.LeftMid);
            if (en.Kind == EntryKind.File)
                Ui.DrawText(g, string.Format("{0:N0} B", en.File.Length), Ui.Font(11f), Ui.Faint,
                    new RectangleF(b.Right - Ui.SF(100), b.Y, Ui.SF(90), b.Height), Ui.RightMid);
        }

        private void LayoutControls()
        {
            int w = ClientSize.Width, h = ClientSize.Height;
            int pad = Ui.S(20);
            _lblTitle.SetBounds(pad, Ui.S(16), w - pad * 2, Ui.S(26));
            int upW = Ui.S(72), changeW = Ui.S(120), gapW = Ui.S(8);
            _btnUp.SetBounds(w - pad - upW, Ui.S(50), upW, Ui.S(30));
            _btnChange.SetBounds(w - pad - upW - gapW - changeW, Ui.S(50), changeW, Ui.S(30));
            _txtPath.SetBounds(pad, Ui.S(50), w - pad * 2 - upW - changeW - gapW - Ui.S(10), Ui.S(30));

            int ly = Ui.S(90), lh = Ui.S(250);
            _listCard.SetBounds(pad, ly, w - pad * 2, lh);
            _lst.SetBounds(Ui.S(1), Ui.S(1), _listCard.Width - Ui.S(2), lh - Ui.S(2));

            int ny = ly + lh + Ui.S(14);
            _nameCap.SetBounds(pad, ny, Ui.S(76), Ui.S(32));
            _nameHost.SetBounds(pad + Ui.S(80), ny, w - pad * 2 - Ui.S(80), Ui.S(32));
            _lblHint.SetBounds(pad, ny + Ui.S(38), w - pad * 2, Ui.S(22));

            int by = h - Ui.S(50);
            int bw = Ui.S(92), bh = Ui.S(34);
            _btnCancel.SetBounds(w - pad - bw, by, bw, bh);
            _btnOk.SetBounds(w - pad - bw - Ui.S(8) - bw, by, bw, bh);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Paper);
            Ui.FillRound(g, new RectangleF(Ui.S(10), Ui.S(10), Width - Ui.S(20), Height - Ui.S(20)), Ui.SF(12), Color.White);
            Ui.DrawRound(g, new RectangleF(Ui.S(10), Ui.S(10), Width - Ui.S(20), Height - Ui.S(20)), Ui.SF(12), Ui.Line, 1f);
            Ui.HLine(g, Ui.S(10), Width - Ui.S(10), Ui.S(84), Ui.Line2);
        }

        public static string Open(IWin32Window owner, string initialFile)
        {
            // 打开存档暂时回退为系统经典 OpenFileDialog
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = Lang.T("打开存档文件", "セーブファイルを開く");
                dlg.Filter = "TOA Save Files (*.TOA_*;*.TOASYS;*.bin;*.ps2;*.*)|*.TOA_*;*.TOASYS;*.bin;*.ps2;*.*|All Files (*.*)|*.*";
                dlg.CheckFileExists = true;
                dlg.Multiselect = false;
                dlg.RestoreDirectory = false;
                if (!string.IsNullOrEmpty(initialFile))
                {
                    try
                    {
                        if (Directory.Exists(initialFile)) dlg.InitialDirectory = initialFile;
                        else
                        {
                            string dir = Path.GetDirectoryName(initialFile);
                            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                            string name = Path.GetFileName(initialFile);
                            if (!string.IsNullOrEmpty(name)) dlg.FileName = name;
                        }
                    }
                    catch { }
                }
                return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.FileName : null;
            }
        }

        public static string SaveAs(IWin32Window owner, string initialFile, string title = null)
        {
            // 另存为 / 新建初始存档统一回退为系统经典 SaveFileDialog
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = string.IsNullOrEmpty(title) ? Lang.T("另存为", "名前を付けて保存") : title;
                dlg.Filter = "TOA Save Files (*.TOA_*;*.TOASYS;*.bin;*.ps2)|*.TOA_*;*.TOASYS;*.bin;*.ps2|All Files (*.*)|*.*";
                dlg.OverwritePrompt = true;
                dlg.AddExtension = false;
                dlg.RestoreDirectory = false;
                if (!string.IsNullOrEmpty(initialFile))
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(initialFile);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                        string name = Path.GetFileName(initialFile);
                        if (!string.IsNullOrEmpty(name)) dlg.FileName = name;
                    }
                    catch { }
                }
                return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.FileName : null;
            }
        }
    }
}
