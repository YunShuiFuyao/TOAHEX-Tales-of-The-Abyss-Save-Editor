using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace TOAHEX
{
    public class ConvertPs2Form : Form
    {
        private TextBox txtMainPath;
        private TextBox txtSysPath;
        private TextBox txtOutput;
        private UiButton btnBrowseMain;
        private UiButton btnBrowseSys;
        private UiButton btnBrowseDir;
        private CheckBox chkOutputMain;
        private CheckBox chkOutputSys;
        private Label lblSlot;
        private UiButton btnConvert;
        private Label lblResult;
        // 语言切换需重刷的文本控件（本窗体独立于 MainForm，不参与 Lang.ApplyTree）
        private Label _lblCardTitle;
        private readonly Label[] _caps = new Label[3];
        private readonly UiButton[] _browses = new UiButton[3];
        private Func<string> _rebuildResult; // 结果文本渲染器（切语言时按当前语言重生成）

        public ConvertPs2Form(string prefillMain = null, string prefillSys = null, Icon icon = null)
        {
            Text = LangText("PS2 → 3DS 存档转换", "PS2 → 3DS セーブ変換");
            AutoScaleMode = AutoScaleMode.None;
            UiDialogKit.PrepareForm(this, 560, 400);
            if (icon != null) this.Icon = icon;

            // === 输入区卡片（三项输入 + 两个输出选项 + 自动槽位识别）===
            int cw = ClientSize.Width, chh = ClientSize.Height;
            var card = new UiCard();
            card.SetBounds(Ui.S(16), Ui.S(14), cw - Ui.S(32), Ui.S(234));
            Controls.Add(card);

            int padX = Ui.S(18), labelW = Ui.S(116), rowH = Ui.S(34);
            int pathX = padX + labelW + Ui.S(8);
            int btnW = Ui.S(78);
            int pathW = card.Width - pathX - btnW - Ui.S(14) - Ui.S(8);
            int startY = Ui.S(44);

            var lblCardTitle = new Label
            {
                Text = LangText("存档文件与输出设置（可直接拖入文件）", "セーブデータと出力設定（ドラッグ＆ドロップ対応）"),
                AutoSize = false, Font = Ui.Font(14.5f, true), ForeColor = Ui.Ink, BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            };
            lblCardTitle.SetBounds(padX, Ui.S(14), card.Width - padX * 2, Ui.S(18));
            card.Controls.Add(lblCardTitle);
            _lblCardTitle = lblCardTitle;

            int capIdx = 0, browseIdx = 0;
            Label AddCap(string text, int y)
            {
                var l = new Label
                {
                    Text = text, AutoSize = false, Font = Ui.Font(12f, true), ForeColor = Ui.Label, BackColor = Color.White,
                    TextAlign = ContentAlignment.MiddleRight, UseMnemonic = false
                };
                l.SetBounds(padX, y, labelW, rowH);
                card.Controls.Add(l);
                if (capIdx < _caps.Length) _caps[capIdx++] = l;
                return l;
            }
            UiButton AddBrowse(int y, EventHandler handler)
            {
                var b = new UiButton { Kind = UiButtonKind.Soft, Text = LangText("浏览…", "参照…"), Font = Ui.Font(12f, true), BackColor = Color.White };
                b.SetBounds(pathX + pathW + Ui.S(8), y, btnW, Ui.S(32));
                b.Click += handler;
                card.Controls.Add(b);
                if (browseIdx < _browses.Length) _browses[browseIdx++] = b;
                return b;
            }

            // 主存档
            AddCap(LangText("PS2 主存档:", "PS2 メインセーブ:"), startY);
            txtMainPath = new TextBox { Text = prefillMain ?? string.Empty };
            txtMainPath.TextChanged += (s, e) => UpdateSlotLabel();
            UiDialogKit.AddTextField(card, Color.White, txtMainPath, pathX, startY, pathW, rowH);
            btnBrowseMain = AddBrowse(startY, BtnBrowseMain_Click);

            // 系统存档
            int y2 = startY + rowH + Ui.S(4);
            AddCap(LangText("PS2 系统存档:", "PS2 システムセーブ:"), y2);
            txtSysPath = new TextBox { Text = prefillSys ?? string.Empty };
            txtSysPath.TextChanged += (s, e) => UpdateSlotLabel();
            UiDialogKit.AddTextField(card, Color.White, txtSysPath, pathX, y2, pathW, rowH);
            btnBrowseSys = AddBrowse(y2, BtnBrowseSys_Click);

            // 输出目录
            int y3 = y2 + rowH + Ui.S(4);
            AddCap(LangText("输出目录:", "出力フォルダ:"), y3);
            txtOutput = new TextBox();
            UiDialogKit.AddTextField(card, Color.White, txtOutput, pathX, y3, pathW, rowH);
            btnBrowseDir = AddBrowse(y3, BtnBrowseDir_Click);

            // 输出选项（开关式复选框，横向并排）
            int y4 = y3 + rowH + Ui.S(8);
            chkOutputMain = new UiSwitch { Text = LangText("输出游戏存档", "メインセーブを出力"), Checked = true, BackColor = Color.White, Font = Ui.Font(12f, false), TextColor = Ui.Hex("#2A3346") };
            chkOutputMain.SetBounds(pathX - Ui.S(4), y4, Ui.S(168), Ui.S(30));
            card.Controls.Add(chkOutputMain);
            chkOutputSys = new UiSwitch { Text = LangText("输出系统存档", "システムセーブを出力"), Checked = true, BackColor = Color.White, Font = Ui.Font(12f, false), TextColor = Ui.Hex("#2A3346") };
            chkOutputSys.SetBounds(pathX + Ui.S(176), y4, Ui.S(168), Ui.S(30));
            card.Controls.Add(chkOutputSys);

            // 槽位识别行
            int y5 = y4 + Ui.S(34);
            lblSlot = new Label();
            lblSlot.AutoSize = false;
            lblSlot.Font = Ui.Font(11.5f);
            lblSlot.ForeColor = Ui.Faint2;
            lblSlot.BackColor = Color.White;
            lblSlot.TextAlign = ContentAlignment.MiddleLeft;
            lblSlot.SetBounds(pathX, y5, card.Width - pathX - Ui.S(16), Ui.S(20));
            card.Controls.Add(lblSlot);
            UpdateSlotLabel();

            // === 结果区 ===
            lblResult = new Label();
            lblResult.AutoSize = false;
            lblResult.Font = Ui.Font(11.5f);
            lblResult.ForeColor = Ui.Hex("#3A4942");
            lblResult.BackColor = Ui.Paper;
            lblResult.TextAlign = ContentAlignment.TopLeft;
            lblResult.UseMnemonic = false;
            lblResult.SetBounds(Ui.S(22), Ui.S(258), cw - Ui.S(44), Ui.S(84));
            Controls.Add(lblResult);

            // === 按钮区（底部居右）===
            btnConvert = new UiButton { Kind = UiButtonKind.Primary, Text = LangText("开始转换", "変換開始"), Font = Ui.Font(13f, true), BackColor = Ui.Paper };
            btnConvert.Size = new Size(Ui.S(124), Ui.S(36));
            btnConvert.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnConvert.Location = new Point(cw - Ui.S(16) - Ui.S(124), chh - Ui.S(16) - Ui.S(36));
            btnConvert.Click += BtnConvert_Click;
            Controls.Add(btnConvert);
            AcceptButton = btnConvert;

            // === 拖放支持：三个输入框 + 整个窗口 ===
            EnableDropTarget(txtMainPath);
            EnableDropTarget(txtSysPath);
            EnableDropTarget(txtOutput);
            AllowDrop = true;
            DragEnter += FormDragEnter;
            DragDrop += FormDragDrop;

            // 本窗体独立于 MainForm，不参与 Lang.ApplyTree；订阅语言事件自行重刷全部文本
            LanguageConfig.LanguageChanged += OnLanguageChanged;
            Disposed += (s, e) => LanguageConfig.LanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            try { ApplyLanguage(); } catch { }
        }

        /// <summary>按当前语言重刷本窗体所有文本（含动态生成的槽位/结果文本）。</summary>
        private void ApplyLanguage()
        {
            if (IsDisposed) return;
            Text = LangText("PS2 → 3DS 存档转换", "PS2 → 3DS セーブ変換");
            if (_lblCardTitle != null)
                _lblCardTitle.Text = LangText("存档文件与输出设置（可直接拖入文件）", "セーブデータと出力設定（ドラッグ＆ドロップ対応）");
            // 三个输入标签
            string[] caps = {
                LangText("PS2 主存档:", "PS2 メインセーブ:"),
                LangText("PS2 系统存档:", "PS2 システムセーブ:"),
                LangText("输出目录:", "出力フォルダ:")
            };
            for (int i = 0; i < _caps.Length && i < caps.Length; i++)
                if (_caps[i] != null) _caps[i].Text = caps[i];
            // 三个浏览按钮
            string browse = LangText("浏览…", "参照…");
            foreach (var b in _browses) if (b != null) b.Text = browse;
            if (chkOutputMain != null) chkOutputMain.Text = LangText("输出游戏存档", "メインセーブを出力");
            if (chkOutputSys != null) chkOutputSys.Text = LangText("输出系统存档", "システムセーブを出力");
            if (btnConvert != null) btnConvert.Text = LangText("开始转换", "変換開始");
            UpdateSlotLabel();
            if (_rebuildResult != null && lblResult != null && !string.IsNullOrEmpty(lblResult.Text))
                lblResult.Text = _rebuildResult();
            Invalidate(true);
        }

        private string LangText(string cn, string jp)
        {
            // 统一走词典：Dictory/ 下按语言加载，缺失时回退 jp / 中文原文
            return Lang.T(cn, jp);
        }

        // ===== 拖放支持 =====

        private void EnableDropTarget(TextBox box)
        {
            box.AllowDrop = true;
            box.DragEnter += FormDragEnter;
            box.DragDrop += (s, e) => AssignDroppedToBox(box, e);
        }

        private void FormDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effect = DragDropEffects.Copy;
        }

        private void FormDragDrop(object sender, DragEventArgs e)
        {
            DistributeDroppedItems(GetDropPaths(e));
        }

        /// <summary>拖到具体输入框上：按目标框直接赋值（目录→输出框）。</summary>
        private void AssignDroppedToBox(TextBox box, DragEventArgs e)
        {
            string[] paths = GetDropPaths(e);
            if (paths.Length == 0) return;
            if (box == txtOutput)
            {
                AssignOutput(paths);
                return;
            }
            // 主/系统框：若只拖入一项则按目标框赋值；拖多项时按类型自动分配
            if (paths.Length > 1)
            {
                DistributeDroppedItems(paths);
                return;
            }
            string p = paths[0];
            if (box == txtMainPath && IsDirectory(p))
            {
                // 主存档框不接受目录，转作输出目录
                AssignOutput(paths);
                return;
            }
            box.Text = p;
            if (string.IsNullOrWhiteSpace(txtOutput.Text) && !IsDirectory(p))
                txtOutput.Text = Path.GetDirectoryName(p);
        }

        /// <summary>拖到窗口空白处：按文件大小自动分配（49096=主存档，1832=系统存档，目录=输出）。</summary>
        private void DistributeDroppedItems(string[] paths)
        {
            foreach (string p in paths)
            {
                if (IsDirectory(p))
                {
                    txtOutput.Text = p;
                    continue;
                }
                try
                {
                    long len = new FileInfo(p).Length;
                    if (len == Ps2To3dsConverter.Ps2MainSize)
                        txtMainPath.Text = p;
                    else if (len == Ps2To3dsConverter.Ps2SysSize)
                        txtSysPath.Text = p;
                    else if (Path.GetFileNameWithoutExtension(p).IndexOf("TOA", StringComparison.OrdinalIgnoreCase) >= 0)
                        txtMainPath.Text = p;
                    else if (Path.GetFileNameWithoutExtension(p).IndexOf("SYS", StringComparison.OrdinalIgnoreCase) >= 0)
                        txtSysPath.Text = p;
                    else
                        txtMainPath.Text = p;
                }
                catch
                {
                    txtMainPath.Text = p;
                }
            }
            // 输出目录为空时默认取主存档所在目录
            if (string.IsNullOrWhiteSpace(txtOutput.Text) && !string.IsNullOrWhiteSpace(txtMainPath.Text))
                txtOutput.Text = Path.GetDirectoryName(txtMainPath.Text);
        }

        private void AssignOutput(string[] paths)
        {
            foreach (string p in paths)
            {
                if (IsDirectory(p)) { txtOutput.Text = p; return; }
            }
            if (paths.Length > 0)
                txtOutput.Text = Path.GetDirectoryName(paths[0]);
        }

        private static bool IsDirectory(string p)
        {
            return Directory.Exists(p);
        }

        private static string[] GetDropPaths(DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                return (string[])e.Data.GetData(DataFormats.FileDrop);
            return new string[0];
        }

        /// <summary>
        /// 从 PS2 主存档文件名识别 3DS 槽位名：
        /// BISLPS-25586_TOA_001（或任意 *_TOA_数字、直接 TOA_数字）→ TOA_001；
        /// 无法识别时默认 TOA_000。
        /// </summary>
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

        private void UpdateSlotLabel()
        {
            if (string.IsNullOrWhiteSpace(txtMainPath.Text))
            {
                lblSlot.Text = LangText("识别槽位：—（未选择主存档）", "スロット：—（メインセーブ未選択）");
                return;
            }
            lblSlot.Text = string.Format(LangText("识别槽位：{0}（输出 {0}\\{0}）", "スロット：{0}（{0}\\{0} を出力）"),
                DetectSlotName(txtMainPath.Text));
        }

        private void BtnBrowseMain_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                // PS2 存档无扩展名，不能用 *.sav 过滤
                dlg.Title = LangText("选择 PS2 主存档", "PS2 メインセーブを選択");
                dlg.Filter = LangText("存档文件|*.*", "セーブファイル|*.*");
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    txtMainPath.Text = dlg.FileName;
            }
        }

        private void BtnBrowseSys_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = LangText("选择 PS2 系统存档", "PS2 システムセーブを選択");
                dlg.Filter = LangText("存档文件|*.*", "セーブファイル|*.*");
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    txtSysPath.Text = dlg.FileName;
            }
        }

        private void BtnBrowseDir_Click(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = LangText("选择输出目录", "出力フォルダを選択");
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    txtOutput.Text = dlg.SelectedPath;
            }
        }

        private void BtnConvert_Click(object sender, EventArgs e)
        {
            try
            {
                bool wantMain = chkOutputMain.Checked;
                bool wantSys = chkOutputSys.Checked;

                if (!wantMain && !wantSys)
                {
                    MessageBox.Show(LangText("请至少选择一种输出（游戏存档或系统存档）。",
                        "メインセーブまたはシステムセーブのいずれかを選択してください。"),
                        LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtOutput.Text))
                {
                    MessageBox.Show(LangText("请先选择输出目录。", "出力フォルダを先に選択してください。"),
                        LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                byte[] main = null;
                string slotName = null;
                if (wantMain)
                {
                    if (string.IsNullOrWhiteSpace(txtMainPath.Text))
                    {
                        MessageBox.Show(LangText("请先选择 PS2 主存档。", "PS2 メインセーブを先に選択してください。"),
                            LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    byte[] ps2Main = File.ReadAllBytes(txtMainPath.Text);
                    if (ps2Main.Length != Ps2To3dsConverter.Ps2MainSize)
                    {
                        MessageBox.Show(string.Format(
                            LangText("PS2 主存档大小应为 {0} 字节，实际 {1} 字节。", "PS2 メインセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                            Ps2To3dsConverter.Ps2MainSize, ps2Main.Length),
                            LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    slotName = DetectSlotName(txtMainPath.Text);
                    main = Ps2To3dsConverter.ConvertMain(ps2Main, Ps2To3dsConverter.LoadEmbeddedTemplate());
                    Ps2To3dsConverter.VerifyMain(main);
                }

                byte[] sys = null;
                if (wantSys)
                {
                    if (string.IsNullOrWhiteSpace(txtSysPath.Text))
                    {
                        MessageBox.Show(LangText("请先选择 PS2 系统存档。", "PS2 システムセーブを先に選択してください。"),
                            LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    byte[] ps2Sys = File.ReadAllBytes(txtSysPath.Text);
                    if (ps2Sys.Length != Ps2To3dsConverter.Ps2SysSize)
                    {
                        MessageBox.Show(string.Format(
                            LangText("PS2 系统存档大小应为 {0} 字节，实际 {1} 字节。", "PS2 システムセーブのサイズは {0} バイトのはずですが、実際は {1} バイトです。"),
                            Ps2To3dsConverter.Ps2SysSize, ps2Sys.Length),
                            LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    sys = Ps2To3dsConverter.ConvertSystem(ps2Sys);
                    Ps2To3dsConverter.VerifySystem(sys);
                }

                string outputDir = txtOutput.Text.Trim();
                var sb = new StringBuilder(LangText("转换成功！\n", "変換成功！\n"));

                if (main != null)
                {
                    string slotDir = Path.Combine(outputDir, slotName);
                    Directory.CreateDirectory(slotDir);
                    File.WriteAllBytes(Path.Combine(slotDir, slotName), main);

                    uint mapId = BitConverter.ToUInt32(main, 0x528);
                    float posX = BitConverter.ToSingle(main, 0x530);
                    float posY = BitConverter.ToSingle(main, 0x534);
                    sb.AppendLine(string.Format(
                        LangText("{0}\\{0}：{1} 字节，校验和通过（地图ID：{2}，X：{3:F2}，Y：{4:F2}）",
                                 "{0}\\{0}：{1} バイト、チェックサムOK（マップID：{2}、X：{3:F2}、Y：{4:F2}）"),
                        slotName, main.Length, mapId, posX, posY));
                }

                if (sys != null)
                {
                    string sysDir = Path.Combine(outputDir, "TOASYS");
                    Directory.CreateDirectory(sysDir);
                    File.WriteAllBytes(Path.Combine(sysDir, "TOASYS"), sys);
                    sb.AppendLine(string.Format(
                        LangText("TOASYS\\TOASYS：{0} 字节，校验和通过", "TOASYS\\TOASYS：{0} バイト、チェックサムOK"),
                        sys.Length));
                }

                lblResult.Text = sb.ToString();
                // 记住数据以便切语言时按新语言重新生成结果文本
                string slotCap = slotName;
                int mainLen = main != null ? main.Length : 0;
                uint mapIdVal = main != null ? BitConverter.ToUInt32(main, 0x528) : 0;
                float px = main != null ? BitConverter.ToSingle(main, 0x530) : 0f;
                float py = main != null ? BitConverter.ToSingle(main, 0x534) : 0f;
                int sysLen = sys != null ? sys.Length : 0;
                bool hasMain = main != null, hasSys = sys != null;
                _rebuildResult = () =>
                {
                    var r = new StringBuilder(LangText("转换成功！\n", "変換成功！\n"));
                    if (hasMain)
                        r.AppendLine(string.Format(
                            LangText("{0}\\{0}：{1} 字节，校验和通过（地图ID：{2}，X：{3:F2}，Y：{4:F2}）",
                                     "{0}\\{0}：{1} バイト、チェックサムOK（マップID：{2}、X：{3:F2}、Y：{4:F2}）"),
                            slotCap, mainLen, mapIdVal, px, py));
                    if (hasSys)
                        r.AppendLine(string.Format(
                            LangText("TOASYS\\TOASYS：{0} 字节，校验和通过", "TOASYS\\TOASYS：{0} バイト、チェックサムOK"),
                            sysLen));
                    return r.ToString();
                };
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("转换失败：\n{0}", "変換失敗：\n{0}"), ex.Message),
                    LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
