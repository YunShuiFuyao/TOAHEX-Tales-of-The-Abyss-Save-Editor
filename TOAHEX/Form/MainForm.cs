using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace TOAHEX
{
    public partial class MainForm : Form
    {
        private SaveData _saveData;
        private bool _loading;
        private bool _showCombatStats; // 基础/战斗属性面板切换状态（false=显示基础）
        private readonly int[] _lastCharLevel = new int[9]; // 各角色 UI 上次显示的等级（等级联动成长用）
        private ushort[] _arteIds = new ushort[4];
        private uint _currentTitleIndex;
        private Image[] _charPortraits;
        private Image[] _cookIcons;
        // 附加技能搜索：_adSkillIds 为当前显示行 → 技能 ID(0..87) 映射，过滤时不能再用行号当技能号
        private string _adSkillFilter = "";
        private int[] _adSkillIds;
        private ItemWheelFilter _itemWheelFilter;

        public MainForm()
        {
            // 构建期让所有文本保留中文原文，随后统一按词典翻译（切换语言时可回到原文）
            Lang.BeginBuild();
            try { InitializeComponent(); }
            finally { Lang.EndBuild(); }
            Lang.ApplyTree(this);
            ApplyGradeShopTexts();   // 复选框名由 bit 号+名称+费用拼成，需单独按语言生成
            RefreshFSChamberColumnItems();
            if (cmbFSCharSelect != null && cmbFSCharSelect.Items.Count > 0)
                cmbFSCharSelect.SelectedIndex = 0;   // 触发 LoadFSChamberData，必须在构建期之后
            RefreshRedesignTexts();

            SetControlsEnabled(false);
            LoadCharPortraits();
            LoadDatData();
            RebuildCookingList();
            RebuildStoryChapterCombo();
            RebuildADSkillList();

#if DEBUG
            // 开发自检：TOAHEX_OPEN=存档 自动载入；TOAHEX_TAB/SUBTAB 指定页，便于三语截图核对
            string autoOpen = Environment.GetEnvironmentVariable("TOAHEX_OPEN");
            // TOAHEX_OPEN_DELAY=1 → 延迟到切换语言之后再开档，复现"先切语言、后开存档"的顺序
            if (Environment.GetEnvironmentVariable("TOAHEX_OPEN_DELAY") == "1")
            {
                var tOpen = new System.Windows.Forms.Timer { Interval = 2000 };
                tOpen.Tick += (sO, eO) =>
                {
                    tOpen.Stop();
                    if (!string.IsNullOrEmpty(autoOpen) && File.Exists(autoOpen))
                    { try { LoadSaveFile(autoOpen); } catch { } }
                };
                tOpen.Start();
            }
            else if (!string.IsNullOrEmpty(autoOpen) && File.Exists(autoOpen))
            {
                try { LoadSaveFile(autoOpen); } catch { }
            }

            int idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_TAB"), out idx)
                && idx >= 0 && idx < tabControl.TabPages.Count)
                tabControl.SelectedIndex = idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_SUBTAB"), out idx)
                && idx >= 0 && idx < charInnerTab.TabPages.Count)
                charInnerTab.SelectedIndex = idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_STORYSUB"), out idx)
                && idx >= 0 && idx < subStoryTab.TabPages.Count)
                subStoryTab.SelectedIndex = idx;

            // 隐藏的子页模型没有原生句柄通知：手动同步自绘标签条与子页显示
            try
            {
                if (_cSubTabs != null) { _cSubTabs.RefreshView(); ShowCharSubPage(); }
                if (_stTabs != null) { _stTabs.RefreshView(); ShowStorySubPage(); }
            }
            catch { }

            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "rename")
            {
                var t2 = new System.Windows.Forms.Timer { Interval = 1500 };
                t2.Tick += (s3, e3) => { t2.Stop(); menuEditCharName_Click(this, EventArgs.Empty); };
                t2.Start();
            }
            // 自检：打开转换窗体后切语言，验证独立窗体文本随语言刷新
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "convertlang")
            {
                var t2 = new System.Windows.Forms.Timer { Interval = 1200 };
                int step = 0;
                t2.Tick += (s3, e3) =>
                {
                    t2.Stop();
                    string seq = Environment.GetEnvironmentVariable("TOAHEX_CONVERT_LANG") ?? "en";
                    var f = new ConvertPs2Form(null, null, this.Icon);
                    f.Show(this); // 非模态，便于随后切语言验证文本刷新
                    LanguageConfig.Current = seq == "cn" ? Language.CN : Language.EN;
                };
                t2.Start();
            }
            // 自检：弹出多行错误提示框（截图核对正文不被截断）
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "sizeerr")
            {
                var te = new System.Windows.Forms.Timer { Interval = 1400 };
                te.Tick += (s3, e3) =>
                {
                    te.Stop();
                    UiMessageBox.Show(this, LangText("文件大小不匹配！\n3DS：TOA_XXX应为49120字节，TOASYS应为1860字节。\nPS2：主存档应为49096字节，系统存档应为1832字节。", "ファイルサイズが一致しません！\n3DS：TOA_XXXは49120バイト、TOASYSは1860バイト。\nPS2：メインは49096バイト、システムは1832バイト。"), LangText("错误", "エラー"), MessageBoxIcon.Error);
                };
                te.Start();
            }
            // 自检：验证用户样本新功能（掉落率开关 / 角色状态 / 卢克发型）读写
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "newfeat")
            {
                var tf = new System.Windows.Forms.Timer { Interval = 1600 };
                tf.Tick += (s3, e3) =>
                {
                    tf.Stop();
                    try
                    {
                        string root = Environment.GetEnvironmentVariable("TOAHEX_SAMPLE_ROOT");
                        if (string.IsNullOrEmpty(root)) root = @"C:\Users\Administrator\Desktop\1";
                        // 1) 掉落率（实测修正）：关=flag清零→checked=false；开=flag置位→checked=true
                        LoadSaveFile(Path.Combine(root, @"道具掉落率100%\关\TOA_001"));
                        UiLog("NEWFEAT drop 关 checked=" + chkDropRate.Checked + " flag=" + _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_DROP_RATE_100));
                        LoadSaveFile(Path.Combine(root, @"道具掉落率100%\开\TOA_000"));
                        UiLog("NEWFEAT drop 开 checked=" + chkDropRate.Checked + " flag=" + _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_DROP_RATE_100));
                        chkDropRate.Checked = false; // 写回关：flag 应变 0
                        UiLog("NEWFEAT drop after uncheck flag=" + _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_DROP_RATE_100));
                        // 2) 状态：读 Poison 样本 → 下拉应=中毒(2)；改成 石化(4) → 字节 0x08
                        LoadSaveFile(Path.Combine(root, @"角色状态\Poison\TOA_002"));
                        UiLog("NEWFEAT status poison sel=" + cmbCharStatus.SelectedIndex + " byte=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS));
                        cmbCharStatus.SelectedIndex = 4;
                        UiLog("NEWFEAT status set 4 byte=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS));
                        // 3) 发型：短=1/1/1 长=0/0/0；双击切换
                        LoadSaveFile(Path.Combine(root, @"长发短发\短发\TOA_000"));
                        UiLog("NEWFEAT hair 短 short=" + IsLukeShortHair() + " hdr8C=" + _saveData.ReadU32(SaveOffsets.HEADER_LUKE_HAIR_FLAG) + " var152=" + _saveData.ReadU32(SaveOffsets.SCRIPT_VARS + 152 * 8) + " text=" + (_stHairItem != null ? _stHairItem.Text : "null"));
                        lblHair_DoubleClick(this, EventArgs.Empty);
                        UiLog("NEWFEAT hair after dbl short=" + IsLukeShortHair() + " hdr8C=" + _saveData.ReadU32(SaveOffsets.HEADER_LUKE_HAIR_FLAG) + " var152=" + _saveData.ReadU32(SaveOffsets.SCRIPT_VARS + 152 * 8) + " text=" + (_stHairItem != null ? _stHairItem.Text : "null"));
                        LoadSaveFile(Path.Combine(root, @"长发短发\长发\TOA_001"));
                        UiLog("NEWFEAT hair 长 short=" + IsLukeShortHair());
                        // 4) 完整交叉比对：把短发样本切成"长发"，应与长发样本的关键字段一致
                        LoadSaveFile(Path.Combine(root, @"长发短发\短发\TOA_000"));
                        SetLukeShortHair(false);
                        byte[] refLong = File.ReadAllBytes(Path.Combine(root, @"长发短发\长发\TOA_001"));
                        UiLog("NEWFEAT hair->长 vs ref: 8C=" + _saveData.ReadU32(SaveOffsets.HEADER_LUKE_HAIR_FLAG) + "/" + BitConverter.ToUInt32(refLong, 0x8C)
                            + " f2005=" + _saveData.ReadGlobalFlag(2005) + "/" + ((refLong[0x312] >> 5) & 1)
                            + " c1+15=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_HAIR_MODEL) + "/" + refLong[0x7E5]
                            + " var152=" + _saveData.ReadU32(SaveOffsets.SCRIPT_VARS + 152 * 8) + "/" + BitConverter.ToUInt32(refLong, 0x3065));
                        // 5) 状态：把 Normal 切成"中毒"，应与 Poison 样本状态字节 + var774 一致
                        LoadSaveFile(Path.Combine(root, @"角色状态\Normal\TOA_000"));
                        cmbCharStatus.SelectedIndex = 2;
                        byte[] refPois = File.ReadAllBytes(Path.Combine(root, @"角色状态\Poison\TOA_002"));
                        int fx = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + SaveOffsets.SCRIPT_VAR_STATUS_FX * 8;
                        UiLog("NEWFEAT poison vs ref: 858=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS) + "/" + refPois[0x858]
                            + " fxType=" + _saveData.ReadU16(fx) + "/" + BitConverter.ToUInt16(refPois, fx)
                            + " fxHigh=" + _saveData.ReadU16(fx + 2) + "/" + BitConverter.ToUInt16(refPois, fx + 2)
                            + " fxVal=" + _saveData.ReadU32(fx + 4) + "/" + BitConverter.ToUInt32(refPois, fx + 4));
                        // 6) 语言切换不得改写存档：切到英文再读回状态字节
                        int stBefore = _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS);
                        LanguageConfig.Current = Language.EN;
                        int stAfter = _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS);
                        UiLog("NEWFEAT lang switch status byte: before=" + stBefore + " after=" + stAfter);
                        // 7) 角色按索引寻址（非显示名）：逐个角色设置状态，切语言后字节不得串位
                        foreach (Language lang in new[] { Language.CN, Language.JP, Language.EN })
                        {
                            LanguageConfig.Current = lang;
                            for (int ci = 0; ci < 7; ci++)
                            {
                                cmbCharSelect.SelectedIndex = ci;
                                cmbCharStatus.SelectedIndex = ci % 7 + 1;
                                int off1 = _saveData.GetCharBaseOffset(ci + 1) + SaveOffsets.CHAR_STATUS;
                                byte want = (byte)CHAR_STATUS_BITS[ci % 7 + 1];
                                byte got = _saveData.ReadU8(off1);
                                int offOther = _saveData.GetCharBaseOffset((ci % 7) + 1) + SaveOffsets.CHAR_STATUS;
                                UiLog("NEWFEAT lang=" + lang + " sel=" + ci + " name=" + cmbCharSelect.Text + " want=" + want + " got=" + got + " prevCharByte=" + _saveData.ReadU8(offOther));
                            }
                        }
                    }
                    catch (Exception ex2) { UiLog("NEWFEAT error: " + ex2); }
                };
                tf.Start();
            }
            // 自检：切成卢克长发并显示角色页（核对新立绘联动）
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "longhair")
            {
                var tl = new System.Windows.Forms.Timer { Interval = 3200 };
                tl.Tick += (s3, e3) =>
                {
                    tl.Stop();
                    try
                    {
                        SetLukeShortHair(false);
                        UiLog("LONGHAIR hook short=" + IsLukeShortHair());
                        LoadCharPortraits();
                        UiLog("LONGHAIR hook portrait0=" + (_charPortraits != null && _charPortraits[0] != null));
                        tabControl.SelectedTab = tabCharacter;
                    }
                    catch { }
                };
                tl.Start();
            }
            // 自检：弹出主题化「保存成功」提示框（截图核对新 UI）
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "savedlg")
            {
                var t2 = new System.Windows.Forms.Timer { Interval = 1500 };
                t2.Tick += (s3, e3) => { t2.Stop(); ShowSaveSuccess(_saveData != null ? _saveData.FilePath : "TOA_000"); };
                t2.Start();
            }
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "opendlg" || Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "asdlg")
            {
                bool asMode = Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "asdlg";
                var t2 = new System.Windows.Forms.Timer { Interval = 1500 };
                t2.Tick += (s3, e3) =>
                {
                    t2.Stop();
                    if (asMode) UiFileDialog.SaveAs(this, _saveData != null ? _saveData.FilePath : null);
                    else UiFileDialog.Open(this, _saveData != null ? _saveData.FilePath : null);
                };
                t2.Start();
            }
            // 自检：称号/装备选择器（可带 TOAHEX_DLG_TEXT 预填搜索词）与附加技能搜索
            string dlgKind = Environment.GetEnvironmentVariable("TOAHEX_DIALOG");
            if (dlgKind == "titledlg" || dlgKind == "equipdlg")
            {
                var td = new System.Windows.Forms.Timer { Interval = 1500 };
                td.Tick += (s3, e3) =>
                {
                    td.Stop();
                    try
                    {
                        Form dlg;
                        if (dlgKind == "titledlg") dlg = new TitleSelectForm(1);
                        else
                        {
                            int cur = (_saveData != null && _saveData.Type == SaveType.ToaXxx)
                                ? _saveData.ReadU16(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_EQUIP_ARRAY) : 0;
                            dlg = new EquipSelectForm(1, 0, cur);
                        }
                        string pre = Environment.GetEnvironmentVariable("TOAHEX_DLG_TEXT");
                        if (!string.IsNullOrEmpty(pre))
                        {
                            var fld = dlg.GetType().GetField("txtSearch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                            var tb = fld != null ? fld.GetValue(dlg) as TextBox : null;
                            if (tb != null) tb.Text = pre;
                        }
                        dlg.Show(this);
                    }
                    catch { }
                };
                td.Start();
            }
            if (dlgKind == "adsearch")
            {
                var ta = new System.Windows.Forms.Timer { Interval = 1500 };
                ta.Tick += (s3, e3) =>
                {
                    ta.Stop();
                    try
                    {
                        string pre = Environment.GetEnvironmentVariable("TOAHEX_DLG_TEXT") ?? "";
                        if (txtAdSkillSearch != null) txtAdSkillSearch.Text = pre;
                        UiLog("ADSEARCH text=" + pre + " rows=" + clbADSkills.Items.Count
                            + " ids=" + (_adSkillIds != null ? string.Join(",", _adSkillIds.Select(x => x.ToString()).ToArray()) : "null"));
                        if (clbADSkills.Items.Count > 0 && _saveData != null && _saveData.Type == SaveType.ToaXxx)
                        {
                            bool before = clbADSkills.GetItemChecked(0);
                            clbADSkills.SetItemChecked(0, !before);
                            BeginInvoke(new Action(() =>
                            {
                                try
                                {
                                    int ci = cmbCharSelect.SelectedIndex + 1;
                                    byte[] ab = _saveData.ReadBytes(_saveData.GetCharBaseOffset(ci) + SaveOffsets.CHAR_AD_SKILL, SaveOffsets.CHAR_AD_SKILL_SIZE);
                                    int sid0 = _adSkillIds != null && _adSkillIds.Length > 0 ? _adSkillIds[0] : 0;
                                    bool bit = (ab[sid0 / 8] & (1 << (sid0 % 8))) != 0;
                                    UiLog("ADSEARCH toggle id=" + sid0 + " before=" + before + " bitAfter=" + bit);
                                }
                                catch (Exception ex) { UiLog("ADSEARCH toggle err " + ex.Message); }
                            }));
                        }
                    }
                    catch (Exception ex) { UiLog("ADSEARCH err " + ex.Message); }
                };
                ta.Start();
            }

            // 自检：拖放遮罩预览 / 模拟拖入并释放
            if (Environment.GetEnvironmentVariable("TOAHEX_DROP_PREVIEW") == "1")
            {
                var tv = new System.Windows.Forms.Timer { Interval = 1500 };
                tv.Tick += (s3, e3) =>
                {
                    tv.Stop();
                    try { ShowDropOverlay(Environment.GetEnvironmentVariable("TOAHEX_DROP_FILE") ?? "TOA_000"); }
                    catch (Exception ex) { UiLog("DROP preview err " + ex.Message); }
                };
                tv.Start();
            }
            if (Environment.GetEnvironmentVariable("TOAHEX_DROP_SIM") == "1")
            {
                var ts = new System.Windows.Forms.Timer { Interval = 1600 };
                ts.Tick += (s3, e3) =>
                {
                    ts.Stop();
                    try
                    {
                        string path = Environment.GetEnvironmentVariable("TOAHEX_OPEN") ?? "";
                        var data = new DataObject(DataFormats.FileDrop, new[] { path });
                        System.Reflection.ConstructorInfo ctor = null;
                        foreach (var c in typeof(DragEventArgs).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                        {
                            if (c.GetParameters().Length == 6) { ctor = c; break; }
                        }
                        var ps = ctor.GetParameters();
                        object dataArg = ps[0].ParameterType.IsInstanceOfType(data) ? (object)data
                            : (ps[0].ParameterType.IsInstanceOfType((System.Runtime.InteropServices.ComTypes.IDataObject)data)
                                ? (object)(System.Runtime.InteropServices.ComTypes.IDataObject)data : null);
                        UiLog("DROPSIM ctor=" + ps[0].ParameterType.FullName + " dataArg=" + (dataArg != null));
                        var ev = (DragEventArgs)ctor.Invoke(new object[] { dataArg, 0, 10, 10, DragDropEffects.Copy, DragDropEffects.Copy });
                        MainForm_DragEnter(this, ev);
                        UiLog("DROPSIM afterEnter overlay=" + (_dropOverlay != null && _dropOverlay.Visible) + " effect=" + ev.Effect + " file=" + (_dropOverlay != null ? _dropOverlay.FileName : "-"));
                        MainForm_DragOver(this, ev);
                        MainForm_DragDrop(this, ev);
                        UiLog("DROPSIM afterDrop overlay=" + (_dropOverlay != null && _dropOverlay.Visible) + " loaded=" + (_saveData != null ? _saveData.FilePath : "null"));
                    }
                    catch (Exception ex) { UiLog("DROPSIM err " + ex); }
                };
                ts.Start();
            }

            // 自检：全局页数值磁贴共享编辑器（TOAHEX_EDIT_NUM=1 进入编辑态预览；TOAHEX_EDIT_NUM_COMMIT=1 提交校验）
            if (Environment.GetEnvironmentVariable("TOAHEX_EDIT_NUM") == "1")
            {
                var te = new System.Windows.Forms.Timer { Interval = 1600 };
                te.Tick += (s3, e3) =>
                {
                    te.Stop();
                    try
                    {
                        if (_gTiles.Count > 0)
                        {
                            BeginGlobalNumberEdit(_gTiles[0]);
                            UiLog("EDITNUM begin visible=" + (_gNumEditor != null && _gNumEditor.Visible) + " text=" + (_gNumEditor != null ? _gNumEditor.Text : "-"));
                        }
                    }
                    catch (Exception ex) { UiLog("EDITNUM err " + ex.Message); }
                };
                te.Start();
            }
            if (Environment.GetEnvironmentVariable("TOAHEX_EDIT_NUM_COMMIT") == "1")
            {
                var tc = new System.Windows.Forms.Timer { Interval = 1700 };
                tc.Tick += (s3, e3) =>
                {
                    tc.Stop();
                    try
                    {
                        if (_gTiles.Count > 0) BeginGlobalNumberEdit(_gTiles[0]);
                        if (_gNumEditor != null) _gNumEditor.Text = "12345";
                        CommitGlobalNumberEdit();
                        UiLog("EDITNUM commit gald=" + numGald.Value + " save=" + (_saveData != null ? _saveData.Gald.ToString() : "-")
                            + " editorVisible=" + (_gNumEditor != null && _gNumEditor.Visible));
                    }
                    catch (Exception ex) { UiLog("EDITNUM commit err " + ex.Message); }
                };
                tc.Start();
            }

            // 自检：打开角色页属性雷达视图
            if (Environment.GetEnvironmentVariable("TOAHEX_DIALOG") == "radar")
            {
                var tr = new System.Windows.Forms.Timer { Interval = 1300 };
                tr.Tick += (s3, e3) =>
                {
                    tr.Stop();
                    try { ShowRadarView(true); } catch { }
                };
                tr.Start();
            }

            // 运行时切换语言自检（验证 ApplyTree + 动态列表重建）
            string switchTo = Environment.GetEnvironmentVariable("TOAHEX_SWITCH");
            if (!string.IsNullOrEmpty(switchTo))
            {
                var timer = new System.Windows.Forms.Timer { Interval = 1200 };
                timer.Tick += (s2, e2) =>
                {
                    timer.Stop();
                    if (switchTo == "jp") LanguageConfig.Current = Language.JP;
                    else if (switchTo == "en") LanguageConfig.Current = Language.EN;
                    else LanguageConfig.Current = Language.CN;
                };
                timer.Start();
            }

            // 自检：模拟"重新加载词典"后再切语言，验证 _origin 缓存不被译文污染
            if (Environment.GetEnvironmentVariable("TOAHEX_RELOAD") == "1")
            {
                var rt = new System.Windows.Forms.Timer { Interval = 800 };
                rt.Tick += (s2, e2) => { rt.Stop(); Lang.Reload(); };
                rt.Start();
            }

            // 自检：反复切换语言序列（如 TOAHEX_SWITCH_SEQ=en,cn,en,cn），验证多次切换后文本不漂移
            string switchSeq = Environment.GetEnvironmentVariable("TOAHEX_SWITCH_SEQ");
            if (!string.IsNullOrEmpty(switchSeq))
            {
                var arr = switchSeq.Split(',').Select(s => s.Trim().ToLowerInvariant()).ToArray();
                int seqMs;
                if (!int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_SWITCH_SEQ_MS"), out seqMs)) seqMs = 400;
                var seqTimer = new System.Windows.Forms.Timer { Interval = seqMs };
                int si = 0;
                seqTimer.Tick += (s2, e2) =>
                {
                    if (si >= arr.Length) { seqTimer.Stop(); return; }
                    string sv = arr[si++];
                    LanguageConfig.Current = sv == "jp" ? Language.JP : sv == "en" ? Language.EN : Language.CN;
                };
                seqTimer.Start();
            }

            // 界面文本转储（自检多语言漏翻：单次切换 vs 原生启动逐控件 diff）
            string dumpTo = Environment.GetEnvironmentVariable("TOAHEX_DUMP");
            if (!string.IsNullOrEmpty(dumpTo))
            {
                int dumpMs;
                if (!int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_DUMP_MS"), out dumpMs)) dumpMs = 2600;
                var t3 = new System.Windows.Forms.Timer { Interval = dumpMs };
                t3.Tick += (s4, e4) =>
                {
                    t3.Stop();
                    try { DumpUiText(dumpTo); } catch (Exception ex) { File.WriteAllText(dumpTo + ".err", ex.ToString()); }
                    if (Environment.GetEnvironmentVariable("TOAHEX_DUMP_EXIT") == "1") Close();
                };
                t3.Start();
            }
#endif
            LanguageConfig.LanguageChanged += OnLanguageChanged;
            // 全局捕获滚轮消息：悬停背包"数量"列滚动滚轮直接增减该道具数量
            _itemWheelFilter = new ItemWheelFilter(this);
            Application.AddMessageFilter(_itemWheelFilter);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_itemWheelFilter != null)
                Application.RemoveMessageFilter(_itemWheelFilter);
            base.OnFormClosed(e);
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Lang.SavePreference();
            // ApplyTree 会重译隐藏的状态 ComboBox 并把 SelectedIndex 先清 -1 再恢复，
            // 这两次事件不能当作用户改状态写回存档。
            _suppressStatusWrite = true;
            try { Lang.ApplyTree(this); }
            finally { _suppressStatusWrite = false; }
            RefreshAllUI();
        }

#if DEBUG
        /// <summary>自检：把整棵控件树的可见文本写盘，用于对比“单次切换”与“原生启动”的差异。</summary>
        private void DumpUiText(string path)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("LANG=" + LanguageConfig.Current);
            sb.AppendLine("DICT=" + Lang.DictoryPath + " CN=" + Lang.Count(Language.CN) +
                          " JP=" + Lang.Count(Language.JP) + " EN=" + Lang.Count(Language.EN));
            DumpControl(this, "Form", sb);
            File.WriteAllText(path, sb.ToString(), new System.Text.UTF8Encoding(false));
        }

        private static void DumpControl(Control c, string path, System.Text.StringBuilder sb)
        {
            string id = path + "/" + (string.IsNullOrEmpty(c.Name) ? c.GetType().Name : c.Name);
            if (!(c is TextBox) && !(c is NumericUpDown) && !(c is RichTextBox))
            {
                if (!string.IsNullOrEmpty(c.Text))
                    sb.AppendLine(id + "\tTEXT\t" + c.Text.Replace("\r", "").Replace("\n", "\\n"));
            }

            if (c is ComboBox cb)
            {
                for (int i = 0; i < cb.Items.Count; i++)
                    sb.AppendLine(id + "\tCOMBO\t" + i + "\t" + (cb.Items[i] as string ?? "<obj>"));
            }
            else if (c is ListBox lb)
            {
                for (int i = 0; i < lb.Items.Count; i++)
                    sb.AppendLine(id + "\tLIST\t" + i + "\t" + (lb.Items[i] as string ?? "<obj>") +
                                  (lb is CheckedListBox clb && clb.GetItemChecked(i) ? "\t[√]" : ""));
            }
            else if (c is DataGridView dgv)
            {
                foreach (DataGridViewColumn col in dgv.Columns)
                    sb.AppendLine(id + "\tCOL\t" + col.Index + "\t" + col.HeaderText);
                int rows = Math.Min(dgv.Rows.Count, 400);
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < dgv.Columns.Count; k++)
                    {
                        string v = Convert.ToString(dgv.Rows[r].Cells[k].Value);
                        if (!string.IsNullOrEmpty(v))
                            sb.AppendLine(id + "\tCELL\t" + r + ":" + k + "\t" + v);
                    }
            }

            foreach (Control child in c.Controls)
                DumpControl(child, id, sb);
        }
#endif

        private void RefreshAllUI()
        {
            this.Text = LangText("TOAHEX v1.2.0 - Tales of the Abyss Save Editor", "TOAHEX v1.2.0 - Tales of the Abyss Save Editor");
            menuFile.Text = LangText("文件", "ファイル");
            menuFileOpen.Text = LangText("打开", "開く");
            menuFileSave.Text = LangText("保存", "保存");
            menuFileExit.Text = LangText("退出", "終了");
            menuLanguage.Text = LangText("语言", "言語");
            menuLangCN.Text = LangText("中文", "中文");
            menuLangJP.Text = LangText("日文", "日本語");
            menuLangCN.Text = Lang.T("中文", "中文");
            menuLangJP.Text = Lang.T("日文", "日本語");
            menuLangEN.Text = Lang.T("英文", "英語");
            menuLangReload.Text = Lang.T("重新加载词典", "辞書を再読み込み");
            menuLangCN.Checked = LanguageConfig.Current == Language.CN;
            menuLangJP.Checked = LanguageConfig.Current == Language.JP;
            menuLangEN.Checked = LanguageConfig.Current == Language.EN;
            menuHelp.Text = LangText("帮助", "ヘルプ");
            menuHelpAbout.Text = LangText("关于", "バージョン情報");
            menuTools.Text = LangText("工具", "ツール");
            menuToolsCharName.Text = LangText("更改角色名…", "キャラ名変更…");
            menuToolsConvertPs2.Text = LangText("PS2 → 3DS 存档转换…", "PS2 → 3DS セーブ変換…");
            menuToolsBackupSave.Text = LangText("保存时备份存档（生成 .bak）", "保存時にバックアップ作成（.bak）");
            if (_saveData == null)
                statusLabel.Text = LangText("未加载存档", "セーブ未読み込み");

            tabGlobal.Text = LangText("全局数据", "全局データ");
            tabCharacter.Text = LangText("角色编辑", "キャラ編集");
            tabItems.Text = LangText("背包管理", "バッグ管理");
            tabCooking.Text = LangText("料理修改", "料理編集");
            tabSystem.Text = LangText("系统数据", "システムデータ");
            tabFSChamber.Text = LangText("谱石管理", "FSチャンバー");

            subTabStats.Text = LangText("角色属性", "キャラステータス");
            subTabEquip.Text = LangText("装备", "装備");
            subTabArtes.Text = LangText("术技", "アーツ");
            subTabADSkill.Text = LangText("附加技能", "追加スキル");
            subTabTitle.Text = LangText("称号", "称号");

            lblItemWheelHint.Text = LangText("悬停数量列滚动滚轮调整数量（Ctrl×10）", "数量列にカーソルを合わせホイールで調整（Ctrl×10）");
            btnAllItemsMax.Text = LangText("所有道具全满", "全アイテム最大");
            ApplyGradeShopTexts();
            RelocalizeDynamicLists();

            if (_saveData != null)
            {
                try { LoadGlobalData(); } catch { }
                try { LoadCharacterData(); } catch { }   // 内部 RefreshCharFields 重新套用 AD 勾选/术技/称号
                try { BuildItemTable(); ApplyItemFilter(); } catch { }
                try { LoadCookingData(); } catch { }
                try { if (tabFSChamber != null && tabControl.TabPages.Contains(tabFSChamber)) LoadFSChamberData(); } catch { }
                try { LoadGradeShopData(); } catch { }   // 余额标签会被 ApplyTree 复位成占位符，必须重算
                try { LoadToasysData(); } catch { }
                UpdateStatusBar();   // 切语言后恢复“平台/路径/校验和”状态栏
            }
            RefreshRedesignTexts();
            if (_saveData == null) { try { UpdateStatusBar(); } catch { } }
        }

        /// <summary>
        /// 重建全部"构建期生成、按当前语言拼装"的动态内容（下拉项、勾选列表、表头等）。
        ///
        /// 语言切换与载入存档两条路径都要调用：载入存档本身不会重建这些列表，
        /// 否则"先切语言、后开档"时列表会停留在启动语言的文本上——
        /// 这正是"首次切英文后 AD 页面条目仍是中文、来回切一次才恢复"的成因。
        /// 顺序要求：AD 列表必须先于 LoadCharacterData 重建，勾选状态才套得回去。
        /// </summary>
        private void RelocalizeDynamicLists()
        {
            try { RefreshCategoryCombo(); } catch { }
            try { RefreshSidePageCombo(); } catch { }
            try { RebuildADSkillList(); } catch { }
            try { RebuildCookingList(); } catch { }
            try { RebuildStoryChapterCombo(); } catch { }
            try { RefreshFSChamberColumnItems(); } catch { }
        }

        private void menuLangCN_Click(object sender, EventArgs e)
        {
            LanguageConfig.Current = Language.CN;
        }

        private void menuLangJP_Click(object sender, EventArgs e)
        {
            LanguageConfig.Current = Language.JP;
        }

        private void menuLangEN_Click(object sender, EventArgs e)
        {
            LanguageConfig.Current = Language.EN;
        }

        private void menuLangReload_Click(object sender, EventArgs e)
        {
            Lang.Reload();
            MessageBox.Show(
                string.Format(Lang.T("词典已重新加载：中文 {0} 条 / 日文 {1} 条 / 英文 {2} 条",
                                     "辞書を再読み込みしました：中国語 {0} / 日本語 {1} / 英語 {2}"),
                              Lang.Count(Language.CN), Lang.Count(Language.JP), Lang.Count(Language.EN)),
                Lang.T("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void menuHelpAbout_Click(object sender, EventArgs e)
        {
            using (var aboutForm = new Form())
            {
                aboutForm.Text = LangText("关于", "バージョン情報");
                UiDialogKit.PrepareForm(aboutForm, 430, 336);
                try { aboutForm.Icon = this.Icon; } catch { }

                var logo = new UiImageBox { Picture = LoadBrandLogo(), BackColor = Ui.Paper };
                logo.SetBounds(Ui.S(24), Ui.S(10), Ui.S(382), Ui.S(96));
                aboutForm.Controls.Add(logo);

                var lblInfo = new Label();
                lblInfo.Text = LangText("TOAHEX v1.2.0 · Tales of the Abyss Save Editor\n作者: 云水扶摇|passerby",
                    "TOAHEX v1.2.0 · Tales of the Abyss Save Editor\n作者: 云水扶摇|passerby");
                lblInfo.AutoSize = false;
                lblInfo.TextAlign = ContentAlignment.MiddleCenter;
                lblInfo.Font = Ui.Font(12f);
                lblInfo.ForeColor = Ui.Hex("#3A4942");
                lblInfo.BackColor = Ui.Paper;
                lblInfo.UseMnemonic = false;
                lblInfo.SetBounds(Ui.S(16), Ui.S(112), Ui.S(398), Ui.S(46));
                aboutForm.Controls.Add(lblInfo);

                var btnGithub = new UiButton { Kind = UiButtonKind.Link, Text = LangText("项目仓库 · GitHub", "プロジェクトリポジトリ · GitHub"), Font = Ui.Font(12f, true), BackColor = Ui.Paper };
                btnGithub.SetBounds(Ui.S(16), Ui.S(164), Ui.S(398), Ui.S(28));
                btnGithub.Click += (s, args) => { try { System.Diagnostics.Process.Start("https://github.com/yunshuifuyao-ship-it/TOAHEX-Tales-of-The-Abyss-Save-Editor"); } catch { } };
                aboutForm.Controls.Add(btnGithub);

                var btnDonate = new UiButton { Kind = UiButtonKind.Link, Text = LangText("捐赠（爱发电）", "寄付（愛発電）"), Font = Ui.Font(12f, true), BackColor = Ui.Paper };
                btnDonate.SetBounds(Ui.S(16), Ui.S(194), Ui.S(398), Ui.S(28));
                btnDonate.Click += (s, args) => { try { System.Diagnostics.Process.Start("https://ifdian.net/a/YunShuifuyao"); } catch { } };
                aboutForm.Controls.Add(btnDonate);

                var btnOk = new UiButton { Kind = UiButtonKind.Primary, Text = LangText("确定", "OK"), Font = Ui.Font(12.5f, true), BackColor = Ui.Paper, DialogResult = DialogResult.OK };
                btnOk.SetBounds((Ui.S(430) - Ui.S(104)) / 2, Ui.S(240), Ui.S(104), Ui.S(34));
                aboutForm.Controls.Add(btnOk);
                aboutForm.AcceptButton = btnOk;

                aboutForm.ShowDialog(this);
            }
        }

        private void LoadCharPortraits()
        {
            _charPortraits = new Image[7];
            string[] names = { "luke", "tear", "jade", "anise", "guy", "natalia", "asch" };
            if (!IsLukeShortHair()) names[0] = "luke_long"; // 卢克长发用游戏原生立绘
            for (int i = 0; i < 7; i++)
            {
                try
                {
                    var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(
                        "TOAHEX.Icon." + names[i] + ".png");
                    if (stream != null)
                    {
                        _charPortraits[i] = Image.FromStream(stream);
                        continue;
                    }
                }
                catch { }
                try
                {
                    string path = Path.Combine(Application.StartupPath, "Icon", names[i] + ".png");
                    if (File.Exists(path))
                        _charPortraits[i] = Image.FromFile(path);
                }
                catch { }
            }
            try { Ui.ClearAvatarCache(); } catch { }
            try { RefreshGlobalSummary(); } catch { }
            try { RefreshCharacterSummary(); } catch { }
        }

        /// <summary>游戏"料理图鉴"里的 20 个实际料理图标（Icon/cook_icons.png，5 列 × 4 行，每格 96×96，
        /// 按料理 ID 0-19 顺序排布；来源为游戏料理图鉴截图抠图，颜色与形状与游戏一致）。
        /// 缺资源时返回全 null 数组。</summary>
        private Image[] EnsureCookIcons()
        {
            if (_cookIcons != null) return _cookIcons;
            Bitmap atlas = null;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                using (var stream = asm.GetManifestResourceStream("TOAHEX.Icon.cook_icons.png"))
                {
                    if (stream != null)
                    {
                        using (var raw = Image.FromStream(stream)) atlas = new Bitmap(raw);
                    }
                }
            }
            catch { }
            if (atlas == null)
            {
                try
                {
                    string path = Path.Combine(Application.StartupPath, "Icon", "cook_icons.png");
                    if (File.Exists(path))
                    {
                        using (var raw = Image.FromFile(path)) atlas = new Bitmap(raw);
                    }
                }
                catch { }
            }
            var icons = new Image[20];
            if (atlas != null)
            {
                try
                {
                    const int cell = 96;
                    for (int i = 0; i < 20; i++)
                    {
                        int col = i % 5, row = i / 5;
                        icons[i] = atlas.Clone(new Rectangle(col * cell, row * cell, cell, cell),
                            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    }
                }
                catch { }
                try { atlas.Dispose(); } catch { }
            }
            _cookIcons = icons;
            return _cookIcons;
        }

        private void LoadDatData()
        {
            try
            {
                string datDir = null;
                string tryDir = Path.Combine(Application.StartupPath, "..", "..", "..", "DAT");
                if (Directory.Exists(tryDir)) datDir = Path.GetFullPath(tryDir);
                if (datDir == null)
                {
                    tryDir = Path.Combine(Application.StartupPath, "DAT");
                    if (Directory.Exists(tryDir)) datDir = tryDir;
                }
                if (datDir == null) return;

                string acsFile = Path.Combine(datDir, "_acs_export.txt");
                string spFile = Path.Combine(datDir, "_sp_export.txt");
                string iFile = Path.Combine(datDir, "_i_export.txt");
                string ckdFile = Path.Combine(datDir, "_ckd_export.txt");

                if (File.Exists(acsFile)) ADSkillDatabase.LoadFromDat(acsFile);
                if (File.Exists(spFile)) ArteDatabase.LoadFromDat(spFile);
                if (File.Exists(iFile))
                {
                    ItemDatabase.LoadFromDatFull(iFile);
                }
                if (File.Exists(ckdFile)) CookingDatabase.LoadFromDat(ckdFile);

                // 英版数据（文件名与中日版不同，由 DAT/export_en.py 导出）
                string acsEn = Path.Combine(datDir, "_acs_export_en.txt");
                string spEn = Path.Combine(datDir, "_sp_export_en.txt");
                string iEn = Path.Combine(datDir, "_i_export_en.txt");
                string ckdEn = Path.Combine(datDir, "_ckd_export_en.txt");
                if (File.Exists(acsEn)) ADSkillDatabase.LoadFromDatEn(acsEn);
                if (File.Exists(spEn)) ArteDatabase.LoadFromDatEn(spEn);
                if (File.Exists(iEn)) ItemDatabase.LoadFromDatEn(iEn);
                if (File.Exists(ckdEn)) CookingDatabase.LoadFromDatEn(ckdEn);
            }
            catch { }
        }

        private void LoadSaveFile(string filePath)
        {
            var data = new SaveData();
            if (!data.Load(filePath))
            {
                UiMessageBox.Show(this, LangText("文件大小不匹配！\n3DS：TOA_XXX应为49120字节，TOASYS应为1860字节。\nPS2：主存档应为49096字节，系统存档应为1832字节。", "ファイルサイズが一致しません！\n3DS：TOA_XXXは49120バイト、TOASYSは1860バイト。\nPS2：メインは49096バイト、システムは1832バイト。"), LangText("错误", "エラー"), MessageBoxIcon.Error);
                return;
            }

            _saveData = data;
            bool checksumOk = _saveData.VerifyChecksum();
            if (!checksumOk)
            {
                UiMessageBox.Show(this, LangText("校验和验证失败！存档可能已损坏或被其他工具修改。\n仍可编辑，但请谨慎操作。", "チェックサム検証失敗！セーブデータが破損しているか、他のツールで変更された可能性があります。\n編集は可能ですが、慎重に操作してください。"), LangText("警告", "警告"), MessageBoxIcon.Warning);
            }

            SetControlsEnabled(true);
            UpdateStatusBar();
            if (_saveData.Type == SaveType.Toasys)
            {
                // TOASYS 专属页是运行时才挂上的，启动时 ApplyTree 没走过它们，这里补一次翻译
                if (!tabControl.TabPages.Contains(tabSystem))
                {
                    tabControl.TabPages.Add(tabSystem);
                    Lang.ApplyTree(tabSystem);
                }
                if (!tabControl.TabPages.Contains(tabSystemKills))
                {
                    tabControl.TabPages.Add(tabSystemKills);
                    Lang.ApplyTree(tabSystemKills);
                }
                tabControl.TabPages.Remove(tabGlobal);
                tabControl.TabPages.Remove(tabCharacter);
                tabControl.TabPages.Remove(tabItems);
                tabControl.TabPages.Remove(tabCooking);
                tabControl.TabPages.Remove(tabFSChamber);
                tabControl.TabPages.Remove(tabStoryJump);
                tabControl.TabPages.Remove(tabGradeShop);
                tabControl.SelectedTab = tabSystem;
                try { LoadToasysData(); } catch { }
            }
            else
            {
                if (!tabControl.TabPages.Contains(tabGlobal))
                    tabControl.TabPages.Add(tabGlobal);
                if (!tabControl.TabPages.Contains(tabCharacter))
                    tabControl.TabPages.Add(tabCharacter);
                if (!tabControl.TabPages.Contains(tabItems))
                    tabControl.TabPages.Add(tabItems);
                if (!tabControl.TabPages.Contains(tabCooking))
                    tabControl.TabPages.Add(tabCooking);
                if (!tabControl.TabPages.Contains(tabFSChamber))
                    tabControl.TabPages.Add(tabFSChamber);
                if (!tabControl.TabPages.Contains(tabStoryJump))
                    tabControl.TabPages.Add(tabStoryJump);
                if (!tabControl.TabPages.Contains(tabGradeShop))
                    tabControl.TabPages.Add(tabGradeShop);
                tabControl.TabPages.Remove(tabSystem);
                tabControl.TabPages.Remove(tabSystemKills);
                numGald.Enabled = true;
                numPlayTime.Enabled = true;
                // 列表按当前界面语言重建：界面语言可能在开档之前就已切换过
                RelocalizeDynamicLists();
                try { LoadGlobalData(); } catch { }
                try { LoadCharacterData(); } catch { }
                try { LoadItemData(); } catch { }
                try { LoadCookingData(); } catch { }
                try { LoadFSChamberData(); } catch { }
                try { LoadGradeShopData(); } catch { }
            }
        }

        private void menuFileOpen_Click(object sender, EventArgs e)
        {
            try
            {
                // TOASB 为游戏备份存档（sub_36C4C0 使用 "TOASB%03d" 命名，格式与 TOA_*/TOASYS 相同，按大小识别）
                // BISLPS-25586_TOA_* 为 PS2 虚拟记忆卡(VMCD)提取的主存档（文件夹内同名文件，49096B，按大小识别平台）
                string opened = UiFileDialog.Open(this, _saveData != null ? _saveData.FilePath : null);
                if (string.IsNullOrEmpty(opened)) return;
                LoadSaveFile(opened);
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, string.Format(LangText("打开文件时出错：\n{0}", "ファイルを開く際にエラー：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxIcon.Error);
            }
        }

        /// <summary>保存成功弹窗：附带文件名、大小与平台，避免只有一句干巴巴的提示。</summary>
        private void ShowSaveSuccess(string path)
        {
            string name = "", size = "", meta = "";
            try
            {
                name = Path.GetFileName(path ?? "");
                var fi = new FileInfo(path);
                size = string.Format("{0:N0} bytes", fi.Length);
                string plat = (_saveData != null && _saveData.Platform == Platform.Ps2) ? "PS2" : "3DS";
                string type = _saveData != null && _saveData.Type == SaveType.Toasys
                    ? LangText("系统存档", "システムセーブ") : LangText("主存档", "メインセーブ");
                meta = plat + " · " + type;
            }
            catch { }
            string detail = LangText("文件", "ファイル") + ": " + name + "\n"
                          + LangText("大小", "サイズ") + ": " + size + (string.IsNullOrEmpty(meta) ? "" : "\n" + meta);
            UiMessageBox.Show(this, LangText("保存成功！", "保存成功！"), LangText("提示", "情報"), detail, MessageBoxIcon.Information);
        }

        private void menuFileSave_Click(object sender, EventArgs e)
        {
            try
            {
                if (_saveData == null) return;
                _saveData.Save();
                ShowSaveSuccess(_saveData.FilePath);
                UpdateStatusBar();
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, string.Format(LangText("保存文件时出错：\n{0}", "保存ファイル時エラー：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxIcon.Error);
            }
        }

        private void menuFileSaveAs_Click(object sender, EventArgs e)
        {
            try
            {
                if (_saveData == null) return;
                string target = UiFileDialog.SaveAs(this, _saveData.FilePath);
                if (string.IsNullOrEmpty(target)) return;
                _saveData.Save(target);
                ShowSaveSuccess(_saveData.FilePath);
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, string.Format(LangText("保存文件时出错：\n{0}", "保存ファイル時エラー：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxIcon.Error);
            }
        }

        private void menuFileExit_Click(object sender, EventArgs e)
        {
            Close();
        }

        /// <summary>切换「保存时备份存档」：开启=首次覆盖前生成 .bak；关闭=直接覆盖存档文件。</summary>
        private void menuToolsBackupSave_Click(object sender, EventArgs e)
        {
            SaveData.CreateBackupOnSave = menuToolsBackupSave.Checked;
            statusLabel.Text = menuToolsBackupSave.Checked
                ? LangText("已开启保存备份：首次覆盖前生成 .bak（之后不再更新）", "保存バックアップ有効：初回上書き前に .bak を作成")
                : LangText("已关闭保存备份：保存将直接覆盖存档文件", "保存バックアップ無効：直接上書きします");
        }

        /// <summary>新建初始存档：把内嵌的「游戏开局」3DS 主存档（3ds_template.bin）写到用户指定路径并载入。</summary>
        private void menuToolsNewInitial_Click(object sender, EventArgs e)
        {
            try
            {
                string dir = null;
                if (_saveData != null && !string.IsNullOrEmpty(_saveData.FilePath))
                {
                    try { dir = Path.GetDirectoryName(Path.GetFullPath(_saveData.FilePath)); } catch { }
                }
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string suggested = Path.Combine(dir, "TOA_000");

                // DEBUG 自检：指定目标路径时跳过另存为对话框，便于自动化验证写入
                string target = Environment.GetEnvironmentVariable("TOAHEX_NEWINITIAL_TARGET");
                if (string.IsNullOrEmpty(target))
                    target = UiFileDialog.SaveAs(this, suggested, LangText("新建初始存档（3DS 格式）", "初期セーブを新規作成（3DS 形式）"));
                if (string.IsNullOrEmpty(target)) return;

                byte[] bytes = Ps2To3dsConverter.LoadEmbeddedTemplate();
                File.WriteAllBytes(target, bytes);

                LoadSaveFile(target);
                UiMessageBox.Show(this,
                    string.Format(LangText("已新建初始存档（3DS 格式）：\n{0}\n（{1:N0} 字节）", "初期セーブを作成しました（3DS 形式）：\n{0}\n（{1:N0} バイト）"),
                        target, bytes.Length),
                    LangText("提示", "情報"), MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this,
                    string.Format(LangText("新建初始存档时出错：\n{0}", "初期セーブ作成時エラー：\n{0}"), ex.Message),
                    LangText("错误", "エラー"), MessageBoxIcon.Error);
            }
        }

        private void menuToolsConvertPs2_Click(object sender, EventArgs e)
        {
            string prefillMain = null, prefillSys = null;
            if (_saveData != null && _saveData.IsLoaded && _saveData.Platform == Platform.Ps2)
            {
                if (_saveData.Type == SaveType.ToaXxx) prefillMain = _saveData.FilePath;
                else if (_saveData.Type == SaveType.Toasys) prefillSys = _saveData.FilePath;
            }
            using (var form = new ConvertPs2Form(prefillMain, prefillSys, this.Icon))
                form.ShowDialog(this);
        }

        private void menuEditCharName_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                MessageBox.Show(LangText("请先打开 TOA_XXX 存档。", "先にTOA_XXXセーブデータを開いてください。"), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 动态构建改名对话框（新 UI：圆角输入 + 下拉浮层 + 主题按钮）
            using (var dlg = new Form())
            {
                dlg.Text = LangText("更改角色名", "キャラ名変更");
                UiDialogKit.PrepareForm(dlg, 430, 252);
                try { dlg.Icon = this.Icon; } catch { }

                int pad = Ui.S(22), labW = Ui.S(78), rowH = Ui.S(34);
                int fx = pad + labW, fw = Ui.S(430) - fx - pad;

                var lblChar = new Label { Text = LangText("角色", "キャラ"), AutoSize = false, Font = Ui.Font(12f, true), ForeColor = Ui.Label, BackColor = Ui.Paper, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
                lblChar.SetBounds(pad, Ui.S(22), labW, rowH);
                dlg.Controls.Add(lblChar);

                var cmbChar = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                for (int i = 1; i <= 7; i++)
                    cmbChar.Items.Add(Lang.T(CharNames[i]));
                // 默认选中角色页当前选中的角色（若有）
                int current = (cmbCharSelect != null && cmbCharSelect.SelectedIndex >= 0 && cmbCharSelect.SelectedIndex < 7)
                    ? cmbCharSelect.SelectedIndex : 0;
                cmbChar.SelectedIndex = current;
                cmbChar.Visible = false;
                dlg.Controls.Add(cmbChar);
                var selChar = new UiSelect { BackColor = Color.White, FontPx = 12.5f, BoldFont = true };
                selChar.Bind(cmbChar);
                selChar.SetBounds(fx, Ui.S(22), fw, rowH);
                dlg.Controls.Add(selChar);

                var lblCurrent = new Label { Text = LangText("当前名称", "現在の名前"), AutoSize = false, Font = Ui.Font(12f, true), ForeColor = Ui.Label, BackColor = Ui.Paper, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
                lblCurrent.SetBounds(pad, Ui.S(76), labW, rowH);
                dlg.Controls.Add(lblCurrent);

                var txtCurrent = new TextBox { ReadOnly = true };
                UiDialogKit.AddTextField(dlg, txtCurrent, fx, Ui.S(76), fw, rowH);

                var lblNew = new Label { Text = LangText("新名称", "新しい名前"), AutoSize = false, Font = Ui.Font(12f, true), ForeColor = Ui.Label, BackColor = Ui.Paper, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
                lblNew.SetBounds(pad, Ui.S(130), labW, rowH);
                dlg.Controls.Add(lblNew);

                var txtNew = new TextBox { MaxLength = 15 };
                UiDialogKit.AddTextField(dlg, txtNew, fx, Ui.S(130), fw, rowH);

                // 随下拉切换刷新当前名称显示
                cmbChar.SelectedIndexChanged += (s2, e2) =>
                {
                    int idx = cmbChar.SelectedIndex + 1;
                    txtCurrent.Text = idx >= 1 && idx <= 7 ? _saveData.ReadCharName(idx) : string.Empty;
                };
                txtCurrent.Text = _saveData.ReadCharName(cmbChar.SelectedIndex + 1);

                var btnOk = new UiButton { Kind = UiButtonKind.Primary, Text = LangText("确定", "OK"), Font = Ui.Font(12.5f, true), BackColor = Ui.Paper };
                btnOk.SetBounds(Ui.S(430) - pad - Ui.S(92) * 2 - Ui.S(8), Ui.S(198), Ui.S(92), Ui.S(34));
                dlg.Controls.Add(btnOk);
                dlg.AcceptButton = btnOk;

                var btnCancel = new UiButton { Kind = UiButtonKind.Outline, Text = LangText("取消", "キャンセル"), Font = Ui.Font(12.5f, true), BackColor = Ui.Paper, DialogResult = DialogResult.Cancel };
                btnCancel.SetBounds(Ui.S(430) - pad - Ui.S(92), Ui.S(198), Ui.S(92), Ui.S(34));
                dlg.Controls.Add(btnCancel);
                dlg.CancelButton = btnCancel;

                btnOk.Click += (s2, e2) =>
                {
                    int idx = cmbChar.SelectedIndex + 1;
                    string error;
                    if (_saveData.WriteCharName(idx, txtNew.Text.Trim(), out error))
                    {
                        // 名字仅在对话框与 HEAD 摘要中使用，保存时 RebuildHeadSummary 会自动同步，无需刷新其他控件
                        MessageBox.Show(LangText("角色名已更改。", "キャラ名を変更しました。"), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        dlg.Close();
                    }
                    else
                    {
                        MessageBox.Show(error, LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };

                dlg.ShowDialog(this);
            }
        }

        /// <summary>取拖入的第一个真实文件（文件夹/空数据返回 null）。</summary>
        private string FirstDroppedFile(DragEventArgs e)
        {
            try
            {
                if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return null;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null) return null;
                foreach (string f in files)
                {
                    if (!string.IsNullOrEmpty(f) && File.Exists(f)) return f;
                }
            }
            catch { }
            return null;
        }

        private void MainForm_DragEnter(object sender, DragEventArgs e)
        {
            string file = FirstDroppedFile(e);
            if (file != null)
            {
                e.Effect = DragDropEffects.Copy;
                ShowDropOverlay(file);
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void MainForm_DragOver(object sender, DragEventArgs e)
        {
            string file = FirstDroppedFile(e);
            if (file != null)
            {
                e.Effect = DragDropEffects.Copy;
                if (_dropOverlay == null || !_dropOverlay.Visible) ShowDropOverlay(file);
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void MainForm_DragLeave(object sender, EventArgs e)
        {
            HideDropOverlay();
        }

        private void MainForm_DragDrop(object sender, DragEventArgs e)
        {
            HideDropOverlay();
            try
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    LoadSaveFile(files[0]);
                }
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, string.Format(LangText("打开文件时出错：\n{0}", "ファイルを開く際にエラー：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxIcon.Error);
            }
        }

        private void ShowDropOverlay(string filePath)
        {
            if (_dropOverlay == null) return;
            string name = "";
            try { name = Path.GetFileName(filePath ?? ""); } catch { }
            // 抓取底层界面做高斯模糊背景前先确保遮罩本身不可见
            if (_dropOverlay.Visible) _dropOverlay.Visible = false;
            _dropOverlay.CaptureBackdrop(this);
            _dropOverlay.SetTexts(
                LangText("松开鼠标，载入存档", "ドロップしてセーブを開く"),
                LangText("支持 3DS（TOA_XXX / TOASYS）与 PS2 存档", "3DS（TOA_XXX / TOASYS）と PS2 セーブに対応"),
                name);
            _dropOverlay.Bounds = ClientRectangle;
            _dropOverlay.Visible = true;
            _dropOverlay.BringToFront();
            _dropOverlay.Refresh();
        }

        private void HideDropOverlay()
        {
            if (_dropOverlay != null && _dropOverlay.Visible) _dropOverlay.Visible = false;
        }

        private void SetControlsEnabled(bool enabled)
        {
            tabControl.Enabled = enabled;
            menuFileSave.Enabled = enabled;
            if (_statusBar != null)
            {
                UpdateTopBarButtonsEnabled();
                if (_navStrip != null) _navStrip.RefreshView();
                if (_gBtnSave != null) { _gBtnSave.Enabled = enabled; _gBtnSave.Invalidate(); }
                if (_cBtnSave != null) { _cBtnSave.Enabled = enabled; _cBtnSave.Invalidate(); }
            }
        }

        private void SetNumericSafe(NumericUpDown num, uint value)
        {
            decimal d = (decimal)value;
            if (d < num.Minimum) d = num.Minimum;
            if (d > num.Maximum) d = num.Maximum;
            num.Value = d;
        }

        private void UpdateStatusBar()
        {
            _updatingStatusText = true;
            try
            {
                if (_saveData == null)
                {
                    statusLabel.Text = LangText("未加载存档", "セーブ未読み込み");
                }
                else
                {
                    string type = _saveData.Type == SaveType.ToaXxx ? "TOA_XXX" : "TOASYS";
                    string platform = _saveData.Platform == Platform.Ps2
                        ? LangText("平台：PS2", "プラットフォーム：PS2")
                        : LangText("平台：3DS", "プラットフォーム：3DS");
                    int csState = ChecksumViewState();
                    string csWord = csState == 2 ? LangText("待保存", "保存待ち")
                        : (csState == 0 ? LangText("通过", "OK") : LangText("失败", "NG"));
                    statusLabel.Text = $"{type} | {platform} | {_saveData.FilePath} | {LangText("校验和", "チェックサム")}: {csWord}";
                    // 码表未加载时提示文本回退解码方式（已加载则保持克制不提示）
                    if (!TblCodec.IsLoaded)
                        statusLabel.Text += LangText("（码表未加载，文本按Shift-JIS解码）", "（コード表未読込、テキストはShift-JISでデコード）");
                }
            }
            finally
            {
                _updatingStatusText = false;
            }
            if (_statusBar != null) UpdateStatusBarRedesign();
        }

        #region 全局数据页

        private void LoadGlobalData()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            CancelGlobalNumberEdit();   // 重新载入时丢弃未提交的编辑状态
            _loading = true;
            try
            {
                SetNumericSafe(numGald, _saveData.Gald);
                SetNumericSafe(numPlayTime, _saveData.PlayTime);
                // 通关次数（该存档线累计通关数 0=未通关）：头块 0x90 + 主区 0x2298/0x2794 三副本，
                // 写入走 SaveData.ClearCount 同步三处；主机累计值在系统档 TOASYS 0x18（系统档页）
                SetNumericSafe(numClearCount, _saveData.ClearCount);
                try { lblVersion.Text = _saveData.Version.ToString("F1"); } catch { lblVersion.Text = "-"; }
                // 0x7D0 为真实难度（0=普通 1=困难 2=狂热 3=未知），非法值显示 "-"
                try
                {
                    int diffVal = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY);
                    lblDifficulty.Text = (diffVal >= 0 && diffVal <= 3) ? GetDifficultyName(diffVal) : "-";
                }
                catch { lblDifficulty.Text = "-"; }
                try { lblPartyCount.Text = _saveData.PartyCount.ToString(); } catch { lblPartyCount.Text = "-"; }
                try { lblLocation.Text = _saveData.LocationName; } catch { lblLocation.Text = "-"; }

                try { SetNumericSafe(numEncount, _saveData.ReadU32(SaveOffsets.HEAD_ENCOUNTER)); } catch { }
                try { SetNumericSafe(numHit, _saveData.ReadU32(SaveOffsets.HEAD_HIT)); } catch { }

                // Grade：赌场余额（0xABA4 定点数，游戏显示 floor(/100)），此值是唯一源头。
                try
                {
                    decimal gradeVal = (decimal)_saveData.CasinoGradeDisplay;
                    if (gradeVal < numGrade.Minimum) gradeVal = numGrade.Minimum;
                    if (gradeVal > numGrade.Maximum) gradeVal = numGrade.Maximum;
                    numGrade.Value = gradeVal;
                }
                catch { numGrade.Value = 0; }
                try { SetNumericSafe(numCasinoChips, _saveData.CasinoChips); } catch { }

                try
                {
                    // 功能解锁状态 = 全局 flag 位图教程完成 flag（2026-09-03 修正：旧 0x52C 是地图切换计数，写入无效）
                    chkCCore.Checked = _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_C_CORE);
                    chkFSChamber.Checked = _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_FS_CHAMBER);
                    chkDropRate.Checked = _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_DROP_RATE_100);
                }
                catch { }

                if (cmbPartySlot != null)
                {
                    byte[] partyOrder = _saveData.ReadPartyOrder();
                    for (int i = 0; i < SaveOffsets.BODY_PARTY_ORDER_COUNT && i < cmbPartySlot.Length; i++)
                    {
                        try
                        {
                            int val = partyOrder[i];
                            if (val >= 0 && val < cmbPartySlot[i].Items.Count)
                                cmbPartySlot[i].SelectedIndex = val;
                            else
                                cmbPartySlot[i].SelectedIndex = 0;
                        }
                        catch { cmbPartySlot[i].SelectedIndex = 0; }
                    }
                }

                if (cmbDifficulty != null)
                {
                    try
                    {
                        int diff = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY);
                        if (diff < 0 || diff > 3) diff = 0; // 非法值按普通处理
                        cmbDifficulty.SelectedIndex = diff;
                    }
                    catch { cmbDifficulty.SelectedIndex = 0; }
                }

                // 领队：0x7C3 单写即生效（摘要块只覆盖 runtime[0..115]，+1656 超出范围）
                if (cmbLeader != null)
                {
                    try
                    {
                        int leader = _saveData.ReadU8(SaveOffsets.BODY_LEADER);
                        if (leader < 0 || leader > 7) leader = 1; // 非法值按卢克（1-7 均合法，7=阿修，地图模型表含 ash00.npc）
                        cmbLeader.SelectedIndex = leader;
                    }
                    catch { cmbLeader.SelectedIndex = 1; }
                }

            }
            finally
            {
                _loading = false;
            }

            // 刷新剧情跳跃标签页
            try { RefreshStoryJumpTab(); } catch { }
            try { RefreshGlobalSummary(); } catch { }
            try { UpdateStatusBar(); } catch { }
        }

        private void numGald_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            _saveData.Gald = (uint)numGald.Value;
        }

        private void numPlayTime_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            _saveData.PlayTime = (uint)numPlayTime.Value;
        }

        private void numClearCount_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 通关次数（该存档线累计通关数）：头块 0x90 + 主区 0x2298/0x2794 三副本同步写
            // （IDA sub_37C948 定案，三处在原生档中恒等；主机累计值在 TOASYS 0x18 系统档页改）
            _saveData.ClearCount = (uint)numClearCount.Value;
        }

        private void numEncount_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            uint encount = (uint)numEncount.Value;
            _saveData.WriteU32(SaveOffsets.HEAD_ENCOUNTER, encount);
            _saveData.WriteU32(SaveOffsets.BODY_ENCOUNTER, encount);
        }

        private void numHit_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            uint hit = (uint)numHit.Value;
            _saveData.WriteU32(SaveOffsets.HEAD_HIT, hit);
            _saveData.WriteU32(SaveOffsets.BODY_HIT, hit);
        }

        private void numGrade_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 写 0xABA4（赌场余额定点数，唯一源头，保留小数 0.xx）并同步 var#773 整数缓存。
            // 不再写 0xB080/0xB088（那是战斗 Grade，与赌场余额无关）。
            _saveData.WriteCasinoGrade((uint)numGrade.Value);
        }

        private void numCasinoChips_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            _saveData.CasinoChips = (uint)numCasinoChips.Value;
        }

        private void chkCCore_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // C·コア(响律符)解锁 = 全局 flag 2007（"新手教程 CC符"完成标志）
            _saveData.WriteGlobalFlag(SaveOffsets.GLOBAL_FLAG_C_CORE, chkCCore.Checked);
        }

        private void chkFSChamber_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // FSチャンバー(音素质点嵌石)解锁 = 全局 flag 2009（"新手教程 FS嵌石"完成标志）
            _saveData.WriteGlobalFlag(SaveOffsets.GLOBAL_FLAG_FS_CHAMBER, chkFSChamber.Checked);
        }

        private void chkDropRate_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 道具掉落率 100%：flag 2014（按用户实测 置位=开 / 清零=关）
            _saveData.WriteGlobalFlag(SaveOffsets.GLOBAL_FLAG_DROP_RATE_100, chkDropRate.Checked);
        }

        // ============ 卢克发型（长发/短发：flag 2005 + 头 0x8C + var152 三处同步）============

        private bool IsLukeShortHair()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return false;
            return _saveData.ReadGlobalFlag(SaveOffsets.GLOBAL_FLAG_LUKE_SHORT_HAIR);
        }

        private void SetLukeShortHair(bool shortHair)
        {
            _saveData.WriteGlobalFlag(SaveOffsets.GLOBAL_FLAG_LUKE_SHORT_HAIR, shortHair);
            _saveData.WriteU32(SaveOffsets.HEADER_LUKE_HAIR_FLAG, shortHair ? 1u : 0u);
            _saveData.WriteU32(SaveOffsets.SCRIPT_VARS + SaveOffsets.SCRIPT_VAR_LUKE_HAIR * 8, shortHair ? 1u : 0u);
            // 角色块 +0x15 才是模型本体（另三处只改存档槽预览/剧情 flag）
            int base1 = _saveData.GetCharBaseOffset(1);
            if (base1 != 0) _saveData.WriteU8(base1 + SaveOffsets.CHAR_HAIR_MODEL, (byte)(shortHair ? 0 : 1));
        }

        /// <summary>双击「卢克发型」标签：长发↔短发切换。</summary>
        private void lblHair_DoubleClick(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            bool toShort = !IsLukeShortHair();
            SetLukeShortHair(toShort);
            _saveData.FixChecksum();
            LoadCharPortraits();   // 卢克头像随发型的游戏素材（短/长两张）同步切换
            RefreshAbilityStatus();
            string st = toShort ? LangText("短发", "ショート") : LangText("长发", "ロング");
            statusLabel.Text = string.Format(LangText("卢克发型：{0}", "ルークの髪型：{0}"), st);
        }

        // ============ Grade商店修改（效果位图 0xABA8，证据链见 Grade商店修改计划文档.md）============

        private void LoadGradeShopData()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _loading = true;
            try
            {
                uint flags = _saveData.GradeShopFlags;
                for (int i = 0; i < chkGradeShop.Length; i++)
                    chkGradeShop[i].Checked = (flags & (1u << i)) != 0;
                RefreshGradeBalance();
            }
            finally { _loading = false; }
        }

        private void RefreshGradeBalance()
        {
            // 0xABA4 = GRADE 余额 ×100 定点（与赌场 Grade 同源，游戏显示 = floor(/100)）
            lblGradeBalance.Text = string.Format(
                LangText("当前: {0} G（定点 0x{1:X8}）", "現在: {0} G（固定小数 0x{1:X8}）"),
                _saveData.CasinoGradeDisplay, _saveData.CasinoGradePoint);
        }

        private void chkGradeShop_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            var box = (CheckBox)sender;
            int bit = (int)box.Tag;
            // 读-改-写整字写入：避免多个复选框事件交错时互相覆盖（位图 0xABA8，PS2 经 MapOffset 自动 +4）
            uint flags = _saveData.GradeShopFlags;
            if (box.Checked) flags |= 1u << bit;
            else flags &= ~(1u << bit);
            _saveData.GradeShopFlags = flags;
        }

        private void btnGradeBalanceWrite_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            // WriteCasinoGrade：写 0xABA4（保留原小数）并同步 var#773 整数缓存（赌场菜单显示值）
            _saveData.WriteCasinoGrade((uint)numGradeBalance.Value);
            RefreshGradeBalance();
        }

        private void btnGradeAllOn_Click(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 全选仅置 bit0..27（游戏购买/退款循环权威边界 i<28）；bit28 无消费代码不置位
            _loading = true;
            try
            {
                _saveData.GradeShopFlags = _saveData.GradeShopFlags | 0x0FFFFFFFu;
                for (int i = 0; i < 28; i++) chkGradeShop[i].Checked = true;
            }
            finally { _loading = false; }
        }

        private void btnGradeAllOff_Click(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            _loading = true;
            try
            {
                _saveData.GradeShopFlags = _saveData.GradeShopFlags & ~0x1FFFFFFFu; // 清 bit0..28
                for (int i = 0; i < chkGradeShop.Length; i++) chkGradeShop[i].Checked = false;
            }
            finally { _loading = false; }
        }

        private void btnJournalAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                // 1) 日记条目解锁表：BOOK_SUB(file 0xBAD0) 前 114 字节全 0xFF（2026-08-28 修正：
                //    日记菜单 sub_2DE8CC/sub_2D6488 按 BOOK_SUB[i] 枚举第 i 条日记可见页数，
                //    0xFF=全部显示。与 Example/TOA_000"只日记全开"参考档逐字节一致。
                //    注意：聊天位图(0x418)不属于日记（参考档未动它），且置位后已看聊天不再触发，勿写。
                _saveData.UnlockAllDiaryEntries();

                // 2) 联动脚本变量 type 标记（var 154-269/338-340/563/621 高16位→0x3F80，
                //    同样与参考档逐字节一致）。
                int marked = _saveData.MarkDiaryScriptVars();

                MessageBox.Show(
                    string.Format(LangText("日记已全开（114 条 + 变量标记 {0} 项），不影响剧情进度。",
                        "日記を全開放しました（114条＋変数マーク{0}件）。ストーリー進行には影響しません。"), marked),
                    LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("日志全开失败：\n{0}", "Journal全開放失敗：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnMapAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                // 地图全开 = 全局 flag 位图(0x218) 置位 flag 600-618 + 650-686（共 56 个）。
                // 与 Example/TOA_002"只地图全开"参考档完全一致；TotA15 四份存档交叉验证同一集合。
                // flag 619-649 非地图数据（所有参考档均未置位），不写入。
                int set = _saveData.UnlockAllMaps();

                MessageBox.Show(
                    string.Format(LangText("地图已全开（新增 {0}/56 个地名 flag，当前 {1}/56）。",
                        "マップを全開放しました（新規{0}/56、現在{1}/56）。"), set, _saveData.CountMapUnlockFlags()),
                    LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("地图全开失败：\n{0}", "マップ全開放失敗：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnItemBookAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                // 图鉴登记位：BOOK_EXTRA(file 0xBD10) 每道具 1 字节 bit0=已获得登记
                // （SetItemQtyWithClamp sub_2F366C 数量≠0 时 |=1，Load 遍历 640 道具自动登记，跨周目继承）。
                // 2026-08-28 黑屏排查新增：跳过"无实体/占位"道具 ID（BOOK_NO_ENTITY_IDS，如 43-51 谱石占位、
                // 561+ 敌人图鉴/音盘占位等），图鉴渲染假定 bit0=已获得 的道具必有实体配置，置位会读空配置崩黑屏。
                // ⚠ 二次修订：216 金属利刃、619 应援俱乐部会报 是真实道具，不再跳过（图鉴不再显示问号）。
                int registered = 0;
                for (int i = 0; i < SaveOffsets.BOOK_ITEM_REGISTER_COUNT; i++)
                {
                    if (SaveOffsets.BOOK_NO_ENTITY_IDS.Contains(i)) continue;
                    int off = SaveOffsets.BOOK_EXTRA_DATA_OFFSET + i;
                    byte cur = _saveData.ReadU8(off);
                    if (cur == 0 || (cur & 0x01) == 0)
                    {
                        _saveData.WriteU8(off, (byte)(cur | 0x01));
                        registered++;
                    }
                }

                // 发道具：跳过无实体 ID、id0、剧情贵重品（ID 531 罗蕾莱的宝珠——提前持有会触发
                // 剧情判定异常）与 ID≥561 的任务/系统关键道具，其余未持有的补 1 个用于图鉴登记。
                int itemCount = 0;
                for (int i = 1; i < SaveOffsets.BODY_ITEM_COUNT && i < 561; i++)
                {
                    if (SaveOffsets.BOOK_NO_ENTITY_IDS.Contains(i)) continue;
                    if (i == SaveOffsets.BOOK_STORY_KEEPSAKE_ID) continue;
                    byte val = _saveData.ReadU8(SaveOffsets.BODY_ITEM_ARRAY + i);
                    if (val == 0)
                    {
                        _saveData.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + i, 1);
                        itemCount++;
                    }
                }

                // 道具收集图鉴（ID 565，贵重品·菜单开启钥匙）：持有时才开启主菜单"道具图鉴"页
                // （用户实测：无此道具图鉴菜单不显示），全开时强制设为 1。
                if (_saveData.ReadU8(SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.BOOK_COLLECT_BOOK_ID) == 0)
                {
                    _saveData.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.BOOK_COLLECT_BOOK_ID, 1);
                    itemCount++;
                }

                RefreshItemsTab();
                MessageBox.Show(string.Format(LangText("道具图鉴已全开（登记 {0} 项，获得 {1} 个新道具，含图鉴菜单钥匙 565），跳过无实体/剧情贵重品。", "アイテム図鑑を全開放しました（{0}項目登録、新アイテム{1}個、図鑑メニュー鍵565含む）。実体なし/ストーリー貴重品は除外。"), registered, itemCount), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("道具图鉴全开失败：\n{0}", "アイテム図鑑全開放失敗：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnGetAllEquip_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                var equipItems = ItemDatabase.GetByCategory("武器")
                    .Concat(ItemDatabase.GetByCategory("防具"))
                    .Concat(ItemDatabase.GetByCategory("装饰品"));
                int count = 0;
                foreach (var item in equipItems)
                {
                    int offset = SaveOffsets.BODY_ITEM_ARRAY + item.Id;
                    if (offset < SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.BODY_ITEM_COUNT)
                    {
                        byte val = _saveData.ReadU8(offset);
                        if (val == 0)
                        {
                            _saveData.WriteU8(offset, 1);
                            count++;
                        }
                    }
                }
                RefreshItemsTab();
                MessageBox.Show(string.Format(LangText("已获得 {0} 件装备。", "{0}件の装備を獲得しました。"), count), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnGetAllItems_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                int count = 0;
                for (int i = 0; i < SaveOffsets.BODY_ITEM_COUNT; i++)
                {
                    byte val = _saveData.ReadU8(SaveOffsets.BODY_ITEM_ARRAY + i);
                    if (val == 0)
                    {
                        _saveData.WriteU8(SaveOffsets.BODY_ITEM_ARRAY + i, 1);
                        count++;
                    }
                }
                RefreshItemsTab();
                MessageBox.Show(string.Format(LangText("已获得 {0} 个道具。", "{0}個のアイテムを獲得しました。"), count), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnGetCategoryItems_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (cmbItemCategory.SelectedItem == null) return;

            try
            {
                string category = cmbItemCategory.SelectedItem as string;
                var items = ItemDatabase.GetByFilterCategory(category);
                int count = 0;
                foreach (var item in items)
                {
                    int offset = SaveOffsets.BODY_ITEM_ARRAY + item.Id;
                    if (offset < SaveOffsets.BODY_ITEM_ARRAY + SaveOffsets.BODY_ITEM_COUNT)
                    {
                        byte val = _saveData.ReadU8(offset);
                        if (val == 0)
                        {
                            _saveData.WriteU8(offset, 1);
                            count++;
                        }
                    }
                }
                RefreshItemsTab();
                MessageBox.Show(string.Format(LangText("已获得 {0} 个道具。", "{0}個のアイテムを獲得しました。"), count), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnArteLearnedSelectAll_Click(object sender, EventArgs e)
        {
            if (clbArteLearned == null) return;
            for (int i = 0; i < clbArteLearned.Items.Count; i++)
                clbArteLearned.SetItemChecked(i, true);
        }

        private void btnArteLearnedDeselectAll_Click(object sender, EventArgs e)
        {
            if (clbArteLearned == null) return;
            for (int i = 0; i < clbArteLearned.Items.Count; i++)
                clbArteLearned.SetItemChecked(i, false);
        }

        private void cmbPartySlot_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 统一走 SaveData.WritePartyOrder（8 字节），避免这里再手写下标
            var order = new byte[SaveOffsets.BODY_PARTY_ORDER_COUNT];
            for (int i = 0; i < order.Length && i < cmbPartySlot.Length; i++)
                order[i] = (byte)cmbPartySlot[i].SelectedIndex;
            _saveData.WritePartyOrder(order);
        }

        private void cmbDifficulty_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int diff = cmbDifficulty.SelectedIndex;
            if (diff < 0 || diff > 3) diff = 0;
            _saveData.WriteU8(SaveOffsets.BODY_DIFFICULTY, (byte)diff);
            _saveData.WriteU8(SaveOffsets.BODY_DIFFICULTY_SUMMARY, (byte)diff); // 读档时摘要块覆盖专用字节，此处在游戏内实际生效
        }

        private void cmbLeader_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int leader = cmbLeader.SelectedIndex;
            if (leader < 0 || leader > 7) leader = 1;
            _saveData.WriteU8(SaveOffsets.BODY_LEADER, (byte)leader);
        }

        /// <summary>难度值(0-3)转显示名，非法值返回 "-"</summary>
        private string GetDifficultyName(int diff)
        {
            switch (diff)
            {
                case 0: return LangText("普通", "ノーマル");
                case 1: return LangText("困难", "ハード");
                case 2: return LangText("狂热", "マニア");
                case 3: return LangText("未知", "アンノウン");
                default: return "-";
            }
        }



        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control)
            {
                switch (e.KeyCode)
                {
                    case Keys.S:
                        if (e.Shift) menuFileSaveAs_Click(sender, e);
                        else menuFileSave_Click(sender, e);
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        break;
                    case Keys.O:
                        menuFileOpen_Click(sender, e);
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        break;
                    case Keys.Q:
                        menuFileExit_Click(sender, e);
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        break;
                }
            }
            else if (e.KeyCode == Keys.F1)
            {
                menuHelpAbout_Click(sender, e);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void btnMaxAllLevel_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int i = 1; i <= 7; i++)
            {
                int baseOff = _saveData.GetCharBaseOffset(i);
                uint packed = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LEVEL_FLAGS);
                packed = (packed & 0xFFFFFF00) | 200;
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LEVEL_FLAGS, packed);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_EXP, 0);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PATK, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PDEF, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FATK, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FDEF, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_AGI, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK, 120);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_BASE_PATK, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_BASE_FATK, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_BASE_PDEF, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_BASE_FDEF, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_BASE_AGI, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK_TOTAL, 120);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_PATK, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_PDEF, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_FATK, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_FDEF, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_AGI, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_EQUIP_LUK, 120);
            }
            if (cmbCharSelect.SelectedIndex >= 0) RefreshCharFields();
            MessageBox.Show(LangText("所有角色等级已设为200，属性已全满！", "全キャラクターのレベルを200に設定し、ステータスを最大にしました！"), LangText("完成", "完了"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnAllTitles_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int i = 1; i <= 7; i++)
            {
                int baseOff = _saveData.GetCharBaseOffset(i);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, 0xFFFFFFFF);
            }
            if (cmbCharSelect.SelectedIndex >= 0) RefreshCharFields();
            MessageBox.Show(LangText("所有角色称号已全开！", "全キャラクターの称号を全解放しました！"), LangText("完成", "完了"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnAllADSkills_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int i = 1; i <= 7; i++)
            {
                int baseOff = _saveData.GetCharBaseOffset(i);
                for (int j = 0; j < SaveOffsets.CHAR_AD_SKILL_SIZE; j++)
                {
                    _saveData.WriteByte(baseOff + SaveOffsets.CHAR_AD_SKILL + j, 0xFF);
                    _saveData.WriteByte(baseOff + SaveOffsets.CHAR_AD_SKILL_COPY + j, 0xFF);
                }
            }
            if (cmbCharSelect.SelectedIndex >= 0) RefreshCharFields();
            MessageBox.Show(LangText("所有角色附加技能已全开！", "全キャラクターの追加スキルを全解放しました！"), LangText("完成", "完了"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnAllFSMax_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int c = 1; c <= 7; c++)
            {
                int arteCount = ArteDatabase.GetArteCount(c);
                for (int a = 0; a < arteCount; a++)
                {
                    for (int ci = 0; ci < 4; ci++)
                    {
                        _saveData.SetFSChamberLevel(c, a, ci, 6);
                    }
                }
            }
            MessageBox.Show(LangText("所有角色谱石已满级！", "全キャラクターのFSチャンバーをMAXにしました！"), LangText("完成", "完了"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnAllCookingMax_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int c = 1; c <= 7; c++)
            {
                for (int r = 0; r < 20; r++)
                {
                    _saveData.WriteCookingMastery(c, r, 60);
                }
            }
            MessageBox.Show(LangText("所有角色料理已满级！", "全キャラクターの料理をマスターしました！"), LangText("完成", "完了"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnAllItemsMax_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                MessageBox.Show(LangText("请先打开 TOA_XXX 存档。", "先にTOA_XXXセーブデータを開いてください。"), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                // 全满规则（与游戏 SetItemQtyWithClamp 上限一致）：
                //   TypeCode 0x05~0x0C 武器/防具/装饰品（装备类）→ 16
                //   TypeCode 0x00~0x04 素材/软糖/瓶/强化/特殊（可堆叠类）→ 99
                //   跳过 ID 0（空名）与 ID ≥ 561（任务关键道具/系统道具，提前获得会破坏任务触发）
                int equipCount = 0;
                int stackCount = 0;
                foreach (var item in ItemDatabase.Items.Values)
                {
                    if (item.Id < 1 || item.Id > 560) continue;
                    if (string.IsNullOrEmpty(item.Name)) continue;
                    int qty = (item.TypeCode >= 0x05 && item.TypeCode <= 0x0C) ? 16 : 99;
                    _saveData.SetItemQuantity(item.Id, (byte)qty);
                    if (qty == 16) equipCount++; else stackCount++;
                }

                RefreshItemsTab();
                MessageBox.Show(string.Format(
                    LangText("已将 {0} 个道具拉满（装备×16、消耗品×99），关键道具未改动。", "{0}個のアイテムを最大にしました（装備×16、消費アイテム×99）。キーアイテムは変更していません。"),
                    equipCount + stackCount), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        #endregion

        #region 角色编辑页

        private static readonly string[] CharNames = { "", "卢克", "缇娅", "杰德", "阿妮丝", "凯", "娜塔莉亚", "阿修" };

        // GRADE 商店效果名（中文键，显示时按当前语言翻译）
        private string[,] _gradeEffects;

        private string FormatGradeEffect(int i)
        {
            if (_gradeEffects == null || i < 0 || i >= _gradeEffects.GetLength(0)) return "";
            string name = LangText(_gradeEffects[i, 0], _gradeEffects[i, 0]);
            return string.Format("bit{0} {1}({2})", i, name, _gradeEffects[i, 1]);
        }

        private void ApplyGradeShopTexts()
        {
            if (chkGradeShop == null || _gradeEffects == null) return;
            for (int i = 0; i < chkGradeShop.Length; i++)
                chkGradeShop[i].Text = FormatGradeEffect(i);
        }

        private void LoadCharacterData()
        {
            // 每次按当前语言重建（切换语言时也要刷新显示名）
            int sel = cmbCharSelect.SelectedIndex;
            if (sel < 0) sel = 0;
            cmbCharSelect.Items.Clear();
            for (int i = 1; i <= 7; i++)
                cmbCharSelect.Items.Add(Lang.T(CharNames[i]));
            cmbCharSelect.SelectedIndex = Math.Min(sel, cmbCharSelect.Items.Count - 1);
            RefreshCharFields();
            // 构造函数里 LoadCharPortraits 在存档加载前跑，卢克头像会停在默认（长发）版；
            // 载入存档/切语言时按当前发型重选游戏原生立绘。
            try { LoadCharPortraits(); } catch { }
        }

        private void cmbCharSelect_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshCharFields();
        }

        private void RefreshCharFields()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;

            int portraitIdx = cmbCharSelect.SelectedIndex;
            picCharPortrait.Image = (portraitIdx >= 0 && portraitIdx < 7 && _charPortraits[portraitIdx] != null)
                ? _charPortraits[portraitIdx] : null;

            int baseOff = _saveData.GetCharBaseOffset(idx);
            _loading = true;
            try
            {
                try { SetNumericSafe(numLevel, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LEVEL) & 0xFF); } catch { numLevel.Value = numLevel.Minimum; }
                _lastCharLevel[idx] = (int)numLevel.Value;
                try { SetNumericSafe(numExp, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_EXP)); } catch { numExp.Value = numExp.Minimum; }
                try { SetNumericSafe(numHP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_HP)); } catch { numHP.Value = numHP.Minimum; }
                try { SetNumericSafe(numTP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TP)); } catch { numTP.Value = numTP.Minimum; }
                try { SetNumericSafe(numMaxHP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP)); } catch { numMaxHP.Value = numMaxHP.Minimum; }
                try { SetNumericSafe(numMaxTP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP)); } catch { numMaxTP.Value = numMaxTP.Minimum; }

                try { SetNumericSafe(numBasePATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PATK)); } catch { numBasePATK.Value = numBasePATK.Minimum; }
                try { SetNumericSafe(numBasePDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PDEF)); } catch { numBasePDEF.Value = numBasePDEF.Minimum; }
                try { SetNumericSafe(numBaseFATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FATK)); } catch { numBaseFATK.Value = numBaseFATK.Minimum; }
                try { SetNumericSafe(numBaseFDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FDEF)); } catch { numBaseFDEF.Value = numBaseFDEF.Minimum; }
                try { SetNumericSafe(numBaseAGI, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_AGI)); } catch { numBaseAGI.Value = numBaseAGI.Minimum; }
                try { SetNumericSafe(numBaseLUCK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LUCK)); } catch { numBaseLUCK.Value = numBaseLUCK.Minimum; }
                try { SetNumericSafe(numOvlGauge, _saveData.ReadOvlGauge(idx)); } catch { numOvlGauge.Value = numOvlGauge.Minimum; }
                try { SetNumericSafe(numKillCount, _saveData.ReadU32(SaveOffsets.BODY_CHAR_KILLS + (idx - 1) * 4)); } catch { numKillCount.Value = numKillCount.Minimum; }
                try { SetNumericSafe(numGrowthPoints, _saveData.ReadU16(baseOff + SaveOffsets.CHAR_GROWTH_POINTS)); } catch { numGrowthPoints.Value = numGrowthPoints.Minimum; }

                int charIdx = cmbCharSelect.SelectedIndex + 1;
                try { UpdateEquipRows(charIdx, baseOff); } catch { }

                if (lblArte != null)
                {
                    for (int i = 0; i < SaveOffsets.CHAR_ARTE_COUNT; i++)
                    {
                        try
                        {
                            _arteIds[i] = _saveData.ReadU16(baseOff + SaveOffsets.CHAR_ARTE_ARRAY + i * 2);
                            string arteName = ArteDatabase.GetName(_arteIds[i]);
                            string prefix = LangText("快捷", "ショートカット");
                            string empty = LangText("(空)", "(空)");
                            lblArte[i].Text = string.Format("{0}{1}: {2}", prefix, i + 1, _arteIds[i] == 0 ? empty : arteName);
                        }
                        catch { _arteIds[i] = 0; lblArte[i].Text = string.Format("{0}{1}: {2}", LangText("快捷", "ショートカット"), i + 1, LangText("(空)", "(空)")); }
                    }
                }

                if (clbArteLearned != null)
                {
                    clbArteLearned.Items.Clear();
                    var arteNames = ArteDatabase.GetArteNames(idx);
                    uint arteBitmap = _saveData.ReadArteLearnedBitmap(idx);
                    for (int i = 0; i < arteNames.Count; i++)
                    {
                        bool learned = (arteBitmap & (1u << i)) != 0;
                        clbArteLearned.Items.Add(arteNames[i], learned);
                    }
                }

                ApplyADSkillChecksFromSave();

                try { SetNumericSafe(numCCorePATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_PATK)); } catch { numCCorePATK.Value = numCCorePATK.Minimum; }
                try { SetNumericSafe(numCCorePDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_PDEF)); } catch { numCCorePDEF.Value = numCCorePDEF.Minimum; }
                try { SetNumericSafe(numCCoreFATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_FATK)); } catch { numCCoreFATK.Value = numCCoreFATK.Minimum; }
                try { SetNumericSafe(numCCoreFDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_FDEF)); } catch { numCCoreFDEF.Value = numCCoreFDEF.Minimum; }
                try { SetNumericSafe(numCCoreAGI, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_AGI)); } catch { numCCoreAGI.Value = numCCoreAGI.Minimum; }
                try { SetNumericSafe(numCCoreLUK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_EQUIP_LUK)); } catch { numCCoreLUK.Value = numCCoreLUK.Minimum; }

                int arteCount = ArteDatabase.GetArteCount(idx);
                for (int i = 0; i < 25; i++)
                {
                    if (i < arteCount)
                    {
                        lblArteUsage[i].Text = ArteDatabase.GetArteName(idx, i);
                        lblArteUsage[i].Visible = true;
                        numArteUsage[i].Visible = true;
                        try { numArteUsage[i].Value = _saveData.ReadU16(baseOff + SaveOffsets.CHAR_ARTE_USAGE + i * 2); } catch { }
                    }
                    else
                    {
                        lblArteUsage[i].Text = "";
                        lblArteUsage[i].Visible = false;
                        numArteUsage[i].Visible = false;
                    }
                }
                try { FitArteUsageLabels(); } catch { }

                try
                {
                    _currentTitleIndex = _saveData.ReadU8(baseOff + SaveOffsets.CHAR_TITLE_INDEX);
                    lblTitle.Text = TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);
                }
                catch { lblTitle.Text = LangText("(无)", "(なし)"); }

                if (clbTitles != null)
                {
                    clbTitles.Items.Clear();
                    int titleCount = TitleDatabase.GetTitleCount(idx);
                    uint obtainedFlags = 0;
                    try { obtainedFlags = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS); } catch { }

                    for (int i = 0; i < titleCount; i++)
                    {
                        string name = TitleDatabase.GetTitleNameCn(idx, i + 1);
                        bool obtained = (obtainedFlags & (1u << (i + 1))) != 0;
                        string status = obtained ? "" : LangText(" [未获得]", " [未取得]");
                        clbTitles.Items.Add(string.Format("{0}: {1}{2}", i + 1, name, status), obtained);
                    }
                }

                try { SyncCharStatusU8(); } catch { }
            }
            finally
            {
                _loading = false;
            }
            try { RefreshCharacterSummary(); } catch { }
        }

        // 装备页五行显示：槽位 0-3=装备（角色块 0x88 起 4×u16），4=响律符（0x94）
        private void UpdateEquipRows(int charIdx, int baseOff)
        {
            if (lblEquip == null) return;
            for (int i = 0; i < 4; i++)
            {
                int id = _saveData.ReadU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + i * 2);
                lblEquip[i].Text = EquipSelectForm.SlotName(i) + ": " + ResolveEquipName(i, id);
            }
            int kyId = _saveData.ReadKyouritsufu(charIdx);
            lblEquip[4].Text = EquipSelectForm.SlotName(4) + ": " + ResolveEquipName(4, kyId);
        }

        private string ResolveEquipName(int slotIndex, int id)
        {
            if (id == 0) return LangText("(无)", "(なし)");
            if (slotIndex == 4)
            {
                string n = KyouritsufuDatabase.GetName(id);
                return string.IsNullOrEmpty(n) ? string.Format("(ID:{0})", id) : n;
            }
            string name = ItemDatabase.GetById(id)?.Name;
            return string.IsNullOrEmpty(name) ? string.Format("(ID:{0})", id) : name;
        }

        // 更改按钮：弹出装备选择器（内嵌搜索），确定后写回存档并刷新行显示
        private void btnEquipChange_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            if (baseOff == 0) return;

            int slot = (int)((Button)sender).Tag;
            int currentId = slot == 4
                ? _saveData.ReadKyouritsufu(idx)
                : _saveData.ReadU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * 2);

            using (var dlg = new EquipSelectForm(idx, slot, currentId))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedEquipId >= 0)
                {
                    int newId = dlg.SelectedEquipId;
                    if (slot == 4)
                        _saveData.WriteKyouritsufu(idx, (ushort)newId);
                    else
                        _saveData.WriteU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + slot * 2, (ushort)newId);
                    lblEquip[slot].Text = EquipSelectForm.SlotName(slot) + ": " + ResolveEquipName(slot, newId);
                }
            }
        }

        private void numLevel_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            uint packed = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LEVEL);
            packed = (packed & 0xFFFFFF00) | ((uint)numLevel.Value & 0xFF);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LEVEL, packed);

            // 等级联动成长：按每级增量自动增减基础属性（近似值；读档时游戏按 sub_3E1038 重算衍生属性）
            if (chkLevelGrowth != null && chkLevelGrowth.Checked)
            {
                int delta = (int)numLevel.Value - _lastCharLevel[idx];
                if (delta != 0)
                {
                    ApplyLevelGrowth(baseOff, delta);
                    RefreshCharFields(); // 重读以刷新 UI（同时更新 _lastCharLevel）
                    return;
                }
            }
            _lastCharLevel[idx] = (int)numLevel.Value;
        }

        private void ApplyLevelGrowth(int baseOff, int delta)
        {
            long hp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_HP) + delta * (int)numGrowHP.Value;
            long mhp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP) + delta * (int)numGrowHP.Value;
            long tp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TP) + delta * (int)numGrowTP.Value;
            long mtp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP) + delta * (int)numGrowTP.Value;
            long patk = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_PATK) + delta * (int)numGrowPATK.Value;
            long pdef = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_PDEF) + delta * (int)numGrowPDEF.Value;
            long fatk = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_FATK) + delta * (int)numGrowFATK.Value;
            long fdef = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_FDEF) + delta * (int)numGrowFDEF.Value;
            long agi = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_AGI) + delta * (int)numGrowAGI.Value;
            long luk = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LUCK) + delta * (int)numGrowLUK.Value;

            if (hp < 0) hp = 0; if (mhp < 1) mhp = 1; if (tp < 0) tp = 0; if (mtp < 1) mtp = 1;
            if (patk < 0) patk = 0; if (pdef < 0) pdef = 0; if (fatk < 0) fatk = 0; if (fdef < 0) fdef = 0;
            if (agi < 0) agi = 0; if (luk < 0) luk = 0;
            if (luk > 120) luk = 120;

            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, (uint)hp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP, (uint)mhp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, (uint)tp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP, (uint)mtp);
            // HP/MP 总值有两份（0x28/0x2C 本体 + 0x68/0x6C 总值副本），
            // 头摘要预览与战斗初始化读的是副本 → 必须与本体同步写，否则升级加点后上限不生效。
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY, (uint)mhp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY, (uint)mtp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PATK, (uint)patk);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PDEF, (uint)pdef);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FATK, (uint)fatk);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FDEF, (uint)fdef);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_AGI, (uint)agi);
            // 幸运：同步总和字段（0x84，游戏上限 120）
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK, (uint)luk);
            uint lukEquip = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_EQUIP_LUK);
            uint lukTotal = (uint)Math.Min(120, luk + lukEquip);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK_TOTAL, lukTotal);
        }
        private void numExp_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_EXP, (uint)numExp.Value); }
        private void numHP_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, (uint)numHP.Value); }
        private void numTP_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, (uint)numTP.Value); }
        private void numMaxHP_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint v = (uint)numMaxHP.Value; _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP, v); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY, v); }
        private void numMaxTP_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint v = (uint)numMaxTP.Value; _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP, v); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY, v); }

        /// <summary>取当前选中角色的 body 基址（1-7 号）。存档类型/索引不合法时返回 false。</summary>
        private bool TryGetCharContext(out int charIdx, out int baseOff)
        {
            charIdx = cmbCharSelect.SelectedIndex + 1;
            baseOff = 0;
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return false;
            if (charIdx < 1 || charIdx > 7) return false;
            baseOff = _saveData.GetCharBaseOffset(charIdx);
            return baseOff != 0;
        }

        /// <summary>
        /// 改"基础属性"并保持 total = base + C·コア + 装备加成 的守恒（游戏每帧按此式重算总值）。
        /// 装备加成只能用 "旧总值 - 旧基础 - C·コア" 反推，历史编辑/异常存档可能得到负数，
        /// 这里夹紧到 [0,9999]，避免 uint 回绕成 40 亿这种离谱数值写进存档。
        /// </summary>
        private void WriteBaseStat(NumericUpDown num, int baseConst, int totalConst, int ccoreConst)
        {
            if (_loading) return;
            if (!TryGetCharContext(out _, out int baseOff)) return;

            uint oldBase = _saveData.ReadU32(baseOff + baseConst);
            long ccore = _saveData.ReadU32(baseOff + ccoreConst);
            long equipBonus = (long)_saveData.ReadU32(baseOff + totalConst) - oldBase - ccore;
            if (equipBonus < 0) equipBonus = 0;
            if (equipBonus > 9999) equipBonus = 9999;

            long total = (long)num.Value + ccore + equipBonus;
            if (total < 0) total = 0;
            if (total > 999999) total = 999999;

            _saveData.WriteU32(baseOff + baseConst, (uint)num.Value);
            _saveData.WriteU32(baseOff + totalConst, (uint)total);
        }

        private void numBasePATK_ValueChanged(object sender, EventArgs e) { WriteBaseStat(numBasePATK, SaveOffsets.CHAR_BASE_PATK, SaveOffsets.CHAR_PATK, SaveOffsets.CHAR_CCORE_PATK); }
        private void numBasePDEF_ValueChanged(object sender, EventArgs e) { WriteBaseStat(numBasePDEF, SaveOffsets.CHAR_BASE_PDEF, SaveOffsets.CHAR_PDEF, SaveOffsets.CHAR_CCORE_PDEF); }
        private void numBaseFATK_ValueChanged(object sender, EventArgs e) { WriteBaseStat(numBaseFATK, SaveOffsets.CHAR_BASE_FATK, SaveOffsets.CHAR_FATK, SaveOffsets.CHAR_CCORE_FATK); }
        private void numBaseFDEF_ValueChanged(object sender, EventArgs e) { WriteBaseStat(numBaseFDEF, SaveOffsets.CHAR_BASE_FDEF, SaveOffsets.CHAR_FDEF, SaveOffsets.CHAR_CCORE_FDEF); }
        private void numBaseAGI_ValueChanged(object sender, EventArgs e) { WriteBaseStat(numBaseAGI, SaveOffsets.CHAR_BASE_AGI, SaveOffsets.CHAR_AGI, SaveOffsets.CHAR_CCORE_AGI); }
        private void numBaseLUCK_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; _saveData.WriteLuckBase(idx, (uint)numBaseLUCK.Value); }
        private void numOvlGauge_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; _saveData.WriteOvlGauge(idx, (ushort)numOvlGauge.Value); }
        private void numKillCount_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; _saveData.WriteU32(SaveOffsets.BODY_CHAR_KILLS + (idx - 1) * 4, (uint)numKillCount.Value); }
        private void numGrowthPoints_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); _saveData.WriteU16(baseOff + SaveOffsets.CHAR_GROWTH_POINTS, (ushort)numGrowthPoints.Value); }

        // 基础/战斗属性面板互斥切换：组标题随面板变化，按钮仅切换文字（C-Core 编辑已隐藏）
        private void btnStatToggle_Click(object sender, EventArgs e)
        {
            _showCombatStats = !_showCombatStats;
            pnlStatBasic.Visible = !_showCombatStats;
            pnlStatCombat.Visible = _showCombatStats;
            if (_grpStats != null)
                _grpStats.Text = _showCombatStats
                    ? LangText("战斗属性", "戦闘ステータス")
                    : LangText("基础属性", "基本ステータス");
            btnStatToggle.Text = _showCombatStats
                ? LangText("◂ 返回基础属性", "◂ 基本ステータスへ")
                : LangText("显示战斗属性 ▸", "戦闘ステータスへ ▸");
        }

        private void numCCorePATK_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint newCCore = (uint)numCCorePATK.Value; uint oldBase = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PATK); uint equipBonus = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_PATK) - oldBase - _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_PATK); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_PATK, newCCore); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PATK, oldBase + newCCore + equipBonus); }
        private void numCCorePDEF_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint newCCore = (uint)numCCorePDEF.Value; uint oldBase = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PDEF); uint equipBonus = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_PDEF) - oldBase - _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_PDEF); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_PDEF, newCCore); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PDEF, oldBase + newCCore + equipBonus); }
        private void numCCoreFATK_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint newCCore = (uint)numCCoreFATK.Value; uint oldBase = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FATK); uint equipBonus = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_FATK) - oldBase - _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_FATK); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_FATK, newCCore); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FATK, oldBase + newCCore + equipBonus); }
        private void numCCoreFDEF_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint newCCore = (uint)numCCoreFDEF.Value; uint oldBase = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FDEF); uint equipBonus = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_FDEF) - oldBase - _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_FDEF); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_FDEF, newCCore); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FDEF, oldBase + newCCore + equipBonus); }
        private void numCCoreAGI_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); uint newCCore = (uint)numCCoreAGI.Value; uint oldBase = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_AGI); uint equipBonus = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_AGI) - oldBase - _saveData.ReadU32(baseOff + SaveOffsets.CHAR_CCORE_AGI); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_CCORE_AGI, newCCore); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_AGI, oldBase + newCCore + equipBonus); }
        private void numCCoreLUK_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; _saveData.WriteLuckEquipBonus(idx, (uint)numCCoreLUK.Value); }

        private void numArteUsage_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            int slot = (int)((NumericUpDown)sender).Tag;
            _saveData.WriteU16(baseOff + SaveOffsets.CHAR_ARTE_USAGE + slot * 2, (ushort)((NumericUpDown)sender).Value);
        }


        private void clbArteLearned_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            BeginInvoke(new Action(() => {
                uint arteBitmap = 0;
                for (int i = 0; i < clbArteLearned.Items.Count && i < 32; i++)
                {
                    if (clbArteLearned.GetItemChecked(i))
                        arteBitmap |= (1u << i);
                }
                _saveData.WriteArteLearnedBitmap(idx, arteBitmap);
            }));
        }

        private void clbADSkills_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            BeginInvoke(new Action(() => {
                byte[] adBytes = new byte[SaveOffsets.CHAR_AD_SKILL_SIZE];
                for (int b = 0; b < SaveOffsets.CHAR_AD_SKILL_SIZE; b++)
                    adBytes[b] = _saveData.ReadU8(baseOff + SaveOffsets.CHAR_AD_SKILL + b);
                for (int i = 0; i < clbADSkills.Items.Count; i++)
                {
                    int sid = (_adSkillIds != null && i < _adSkillIds.Length) ? _adSkillIds[i] : i;
                    if (sid < 0 || sid >= 88) continue;
                    int byteIdx = sid / 8;
                    int bitMask = 1 << (sid % 8);
                    if (clbADSkills.GetItemChecked(i))
                        adBytes[byteIdx] |= (byte)bitMask;
                    else
                        adBytes[byteIdx] &= (byte)~bitMask;
                }
                for (int i = 0; i < SaveOffsets.CHAR_AD_SKILL_SIZE; i++)
                {
                    _saveData.WriteU8(baseOff + SaveOffsets.CHAR_AD_SKILL + i, adBytes[i]);
                    _saveData.WriteU8(baseOff + SaveOffsets.CHAR_AD_SKILL_COPY + i, adBytes[i]);
                }
            }));
        }

        private void clbTitles_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            BeginInvoke(new Action(() => {
                uint obtainedFlags = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS);
                int titleCount = TitleDatabase.GetTitleCount(idx);
                for (int i = 0; i < titleCount && i < clbTitles.Items.Count; i++)
                {
                    bool isChecked = clbTitles.GetItemChecked(i);
                    if (isChecked)
                        obtainedFlags |= (1u << (i + 1));
                    else
                        obtainedFlags &= ~(1u << (i + 1));
                    // 实时刷新获得/未获得状态后缀（勾选=已获得）
                    string name = TitleDatabase.GetTitleNameCn(idx, i + 1);
                    string status = isChecked ? "" : LangText(" [未获得]", " [未取得]");
                    clbTitles.Items[i] = string.Format("{0}: {1}{2}", i + 1, name, status);
                }
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, obtainedFlags);
            }));
        }

        private void btnArteChange_Click(object sender, EventArgs e)
        {
            try
            {
                int slot = (int)((Button)sender).Tag;
                int charIdx = cmbCharSelect.SelectedIndex + 1;
                using (var dlg = new ArteSelectForm(charIdx))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedArteId >= 0)
                    {
                        _arteIds[slot] = (ushort)dlg.SelectedArteId;
                        string arteName = ArteDatabase.GetName(_arteIds[slot]);
                        string prefix = LangText("快捷", "ショートカット");
                        string empty = LangText("(空)", "(空)");
                        lblArte[slot].Text = string.Format("{0}{1}: {2}", prefix, slot + 1, _arteIds[slot] == 0 ? empty : arteName);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("术技更改失败：{0}", "アーツ変更失敗：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnADSelectAll_Click(object sender, EventArgs e)
        {
            if (clbADSkills == null) return;
            for (int i = 0; i < clbADSkills.Items.Count; i++)
                clbADSkills.SetItemChecked(i, true);
        }

        private void btnADDeselectAll_Click(object sender, EventArgs e)
        {
            if (clbADSkills == null) return;
            for (int i = 0; i < clbADSkills.Items.Count; i++)
                clbADSkills.SetItemChecked(i, false);
        }

        private void btnADLearnAll_Click(object sender, EventArgs e)
        {
            if (clbADSkills == null) return;
            for (int i = 0; i < clbADSkills.Items.Count; i++)
                clbADSkills.SetItemChecked(i, true);
        }

        private void btnTitleChange_Click(object sender, EventArgs e)
        {
            try
            {
                int idx = cmbCharSelect.SelectedIndex + 1;
                if (idx < 1 || idx > 7) return;

                using (var dlg = new TitleSelectForm(idx))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedTitleIndex >= 0)
                    {
                        _currentTitleIndex = (uint)(dlg.SelectedTitleIndex + 1);
                        lblTitle.Text = TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);

                        if (_saveData != null && _saveData.Type == SaveType.ToaXxx)
                        {
                            int baseOff = _saveData.GetCharBaseOffset(idx);
                            _saveData.WriteU8(baseOff + SaveOffsets.CHAR_TITLE_INDEX, (byte)_currentTitleIndex);

                            uint obtainedFlags = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS);
                            obtainedFlags |= (1u << (int)_currentTitleIndex);
                            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, obtainedFlags);

                            if (clbTitles != null && dlg.SelectedTitleIndex < clbTitles.Items.Count)
                            {
                                clbTitles.SetItemChecked(dlg.SelectedTitleIndex, true);
                                string name = TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);
                                clbTitles.Items[dlg.SelectedTitleIndex] = string.Format("{0}: {1}", dlg.SelectedTitleIndex + 1, name);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("称号更改失败：{0}", "称号変更失敗：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnTitleOpenAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;

            try
            {
                int baseOff = _saveData.GetCharBaseOffset(idx);
                int titleCount = TitleDatabase.GetTitleCount(idx);
                if (titleCount <= 0) return;

                uint flags = 0;
                for (int i = 0; i < titleCount; i++)
                    flags |= (1u << (i + 1));

                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, flags);

                if (clbTitles != null)
                {
                    for (int i = 0; i < titleCount && i < clbTitles.Items.Count; i++)
                    {
                        clbTitles.SetItemChecked(i, true);
                        string name = TitleDatabase.GetTitleNameCn(idx, i + 1);
                        clbTitles.Items[i] = string.Format("{0}: {1}", i + 1, name);
                    }
                }

                MessageBox.Show(string.Format(LangText("已解锁{0}的所有{1}个称号。", "{0}の全{1}個の称号を解放しました。"), Lang.T(CharNames[idx]), titleCount), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("称号全开失败：{0}", "称号全開放失敗：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void cmbFSCharSelect_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            LoadFSChamberData();
        }

        private void LoadFSChamberData()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (cmbFSCharSelect == null) return;
            int charIdx = cmbFSCharSelect.SelectedIndex + 1;
            if (charIdx < 1 || charIdx > 7) return;

            _loading = true;
            try
            {
                dgvFSChamber.Rows.Clear();
                int arteCount = ArteDatabase.GetArteCount(charIdx);
                string[] equippedNames = { LangText("无", "無"), LangText("赤", "赤"), LangText("青", "青"), LangText("緑", "緑"), LangText("黄", "黄") };
                for (int ai = 0; ai < arteCount; ai++)
                {
                    string arteName = ArteDatabase.GetArteName(charIdx, ai);
                    int equipped = _saveData.ReadFSChamberEquippedType(charIdx, ai);
                    var row = new DataGridViewRow();
                    row.CreateCells(dgvFSChamber);
                    row.Cells[0].Value = arteName;
                    row.Cells[1].Value = (equipped >= 0 && equipped <= 4) ? equippedNames[equipped] : equippedNames[0];
                    for (int ci = 0; ci < 4; ci++)
                    {
                        int level = _saveData.GetFSChamberLevel(charIdx, ai, ci);
                        row.Cells[ci + 2].Value = "Lv." + level;
                    }
                    dgvFSChamber.Rows.Add(row);
                }

                for (int i = 0; i < 4; i++)
                {
                    try { numFSChamberMax[i].Value = _saveData.ReadFSStoneMax(i); } catch { }
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void dgvFSChamber_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (e.RowIndex < 0 || e.ColumnIndex < 1) return;
            int charIdx = cmbFSCharSelect.SelectedIndex + 1;
            if (charIdx < 1 || charIdx > 7) return;
            int arteSlot = e.RowIndex;
            try
            {
                var cell = dgvFSChamber.Rows[e.RowIndex].Cells[e.ColumnIndex];
                string cellStr = cell.Value?.ToString() ?? "";
                if (e.ColumnIndex == 1)
                {
                    string[] equippedNames = { LangText("无", "無"), LangText("赤", "赤"), LangText("青", "青"), LangText("緑", "緑"), LangText("黄", "黄") };
                    int val = Array.IndexOf(equippedNames, cellStr);
                    if (val < 0) val = 0;
                    _saveData.WriteFSChamberEquippedType(charIdx, arteSlot, (byte)val);
                }
                else if (e.ColumnIndex >= 2 && e.ColumnIndex <= 5)
                {
                    int colorIdx = e.ColumnIndex - 2;
                    int level = 1;
                    if (cellStr.StartsWith("Lv.") && int.TryParse(cellStr.Substring(3), out int parsed))
                        level = parsed;
                    if (level < 1) level = 1;
                    if (level > 6) level = 6;
                    _saveData.SetFSChamberLevel(charIdx, arteSlot, colorIdx, level);
                }
            }
            catch { }
        }

        private void dgvFSChamber_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
            e.Cancel = true;
        }

        private void numFSChamberMax_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            // 谱石上限是全局值（= 谱石道具持有数 122-125），与"所有道具全满"写同一批字节
            var num = (NumericUpDown)sender;
            _saveData.WriteFSStoneMax((int)num.Tag, (byte)num.Value);
        }

        private void btnFSAllMax_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int charIdx = cmbFSCharSelect.SelectedIndex + 1;
            if (charIdx < 1 || charIdx > 7) return;
            int arteCount = ArteDatabase.GetArteCount(charIdx);
            for (int ai = 0; ai < arteCount; ai++)
            {
                for (int ci = 0; ci < 4; ci++)
                {
                    _saveData.SetFSChamberLevel(charIdx, ai, ci, 6);
                }
            }
            LoadFSChamberData();
        }

        private void btnFSAllReset_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int charIdx = cmbFSCharSelect.SelectedIndex + 1;
            if (charIdx < 1 || charIdx > 7) return;
            int arteCount = ArteDatabase.GetArteCount(charIdx);
            for (int ai = 0; ai < arteCount; ai++)
            {
                _saveData.WriteFSChamberEquippedType(charIdx, ai, 0);
                for (int ci = 0; ci < 4; ci++)
                {
                    _saveData.SetFSChamberLevel(charIdx, ai, ci, 1);
                }
            }
            LoadFSChamberData();
        }

        #endregion

        #region 道具管理页

        private DataTable _itemTable;

        private void LoadItemData()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            if (cmbItemCategory.Items.Count == 0)
                RefreshCategoryCombo();

            BuildItemTable();
            ApplyItemFilter();
        }

        private void BuildItemTable()
        {
            _itemTable = new DataTable();
            _itemTable.Columns.Add("ID", typeof(int));
            _itemTable.Columns.Add("Hex", typeof(string));
            _itemTable.Columns.Add(LangText("名称", "名称"), typeof(string));
            _itemTable.Columns.Add(LangText("数量", "数量"), typeof(int));

            byte[] quantities = _saveData.GetItemQuantities();

            for (int i = 0; i < SaveOffsets.BODY_ITEM_COUNT; i++)
            {
                var item = ItemDatabase.GetById(i);
                // 隐藏只有ID没有具体名称的道具（ID 0/631 空名及 632-639 数据库未定义）
                if (item == null || string.IsNullOrEmpty(item.Name)) continue;
                string name = item.Name;
                int qty = quantities[i];
                _itemTable.Rows.Add(i, $"0x{i:X3}", name, qty);
            }

            dgvItems.DataSource = _itemTable;
            dgvItems.Columns["ID"].ReadOnly = true;
            dgvItems.Columns["ID"].Width = 50;
            dgvItems.Columns["Hex"].ReadOnly = true;
            dgvItems.Columns["Hex"].Width = 60;
            string nameCol = LangText("名称", "名称");
            if (dgvItems.Columns.Contains(nameCol))
            {
                dgvItems.Columns[nameCol].ReadOnly = true;
                dgvItems.Columns[nameCol].Width = 200;
            }
            string qtyCol = LangText("数量", "数量");
            if (dgvItems.Columns.Contains(qtyCol))
            {
                dgvItems.Columns[qtyCol].Width = 60;
            }
        }

        private void cmbItemCategory_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyItemFilter();
        }

        private void txtItemSearch_TextChanged(object sender, EventArgs e)
        {
            ApplyItemFilter();
        }

        private List<string> _itemCategoryKeys = new List<string>();

        /// <summary>类别下拉：显示当前语言，内部用中文键做筛选（切语言不会破坏筛选）。</summary>
        private void RefreshCategoryCombo()
        {
            if (cmbItemCategory == null) return;
            int idx = cmbItemCategory.SelectedIndex;
            _itemCategoryKeys = ItemDatabase.GetCategoryNames();
            cmbItemCategory.Items.Clear();
            foreach (var key in _itemCategoryKeys)
                cmbItemCategory.Items.Add(Lang.T(key));
            cmbItemCategory.SelectedIndex = (idx >= 0 && idx < cmbItemCategory.Items.Count) ? idx : 0;
        }

        /// <summary>切语言后重建支线任务「第 N 页」下拉（构建期文本未被 ApplyCombo 翻到）。</summary>
        private void RefreshSidePageCombo()
        {
            if (cmbSidePage == null) return;
            int idx = cmbSidePage.SelectedIndex;
            cmbSidePage.Items.Clear();
            foreach (int pg in SideQuestJumpDatabase.GetPages())
                cmbSidePage.Items.Add(string.Format(Lang.T("第 {0} 页", "第{0}ページ"), pg));
            cmbSidePage.SelectedIndex = (idx >= 0 && idx < cmbSidePage.Items.Count) ? idx : 0;
        }

        private string SelectedCategoryKey()
        {
            int i = cmbItemCategory.SelectedIndex;
            return (i >= 0 && i < _itemCategoryKeys.Count) ? _itemCategoryKeys[i] : "全部";
        }

        private void ApplyItemFilter()
        {
            if (_itemTable == null) return;
            string category = SelectedCategoryKey();
            if (category == null) return;

            // 类别筛选 + 名称/ID 搜索叠加（AND 组合）
            var conds = new List<string>();

            if (category != "全部")
            {
                var ids = ItemDatabase.GetByFilterCategory(category).Select(i => i.Id).ToList();
                conds.Add(ids.Count == 0 ? "ID = -1" : $"ID IN ({string.Join(",", ids)})");
            }

            string search = txtItemSearch != null ? txtItemSearch.Text.Trim() : "";
            if (search.Length > 0)
            {
                string nameCol = LangText("名称", "名称");
                string like = search.Replace("'", "''");
                string cond = $"{nameCol} LIKE '%{like}%'";
                int id;
                if (int.TryParse(search, out id))
                    cond += $" OR ID = {id}";
                conds.Add($"({cond})");
            }

            _itemTable.DefaultView.RowFilter = string.Join(" AND ", conds);
        }

        private void dgvItems_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || _saveData == null || _itemTable == null) return;
            if (e.RowIndex < 0) return;
            string qtyCol = LangText("数量", "数量");
            try
            {
                // 必须通过 DataBoundItem 取实际数据行：
                // e.RowIndex 是筛选/排序后视图的行号，直接索引 _itemTable.Rows 会写错道具
                DataRowView drv = dgvItems.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (drv == null) return;
                DataRow row = drv.Row;
                int id = (int)row["ID"];
                int qty = Convert.ToInt32(row[qtyCol]);
                if (qty < 0) qty = 0;
                if (qty > 99) qty = 99;
                _saveData.SetItemQuantity(id, (byte)qty);
            }
            catch { }
        }

        private void RefreshItemsTab()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            try { BuildItemTable(); ApplyItemFilter(); } catch { }
        }

        private void dgvItems_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            string qtyCol = LangText("数量", "数量");
            if (dgvItems.Columns.Contains(qtyCol))
            {
                if (e.ColumnIndex != dgvItems.Columns[qtyCol].Index) return;
            }
            else if (e.ColumnIndex != 3)
            {
                return;
            }
            if (!int.TryParse(e.FormattedValue.ToString(), out int val) || val < 0 || val > 99)
            {
                e.Cancel = true;
                MessageBox.Show(LangText("数量必须在0~99之间。", "数量は0～99の間で入力してください。"), LangText("输入错误", "入力エラー"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnSaveBagState_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx || _itemTable == null) return;

            try
            {
                string qtyCol = LangText("数量", "数量");
                int applied = 0;
                foreach (DataRow row in _itemTable.Rows)
                {
                    int id = (int)row["ID"];
                    int qty = Convert.ToInt32(row[qtyCol]);
                    if (qty < 0) qty = 0;
                    if (qty > 99) qty = 99;
                    _saveData.SetItemQuantity(id, (byte)qty);
                    applied++;
                }
                MessageBox.Show(string.Format(LangText("已保存当前背包状态（{0} 项道具）。", "現在のバッグ状態を保存しました（{0}アイテム）。"), applied), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 滚轮悬停编辑：鼠标在背包表格"数量"列上滚动时直接增减数量。
        /// 返回 true 表示已吞掉消息（阻止表格滚动），false 放行保持默认行为。
        /// </summary>
        private bool HandleItemWheel(ref Message m)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return false;
            if (dgvItems == null || !dgvItems.Visible || _itemTable == null) return false;

            // 消息目标控件须属于主窗体（模态弹窗中的滚轮操作不拦截）
            Control target = Control.FromHandle(m.HWnd);
            if (target == null || target.FindForm() != this) return false;

            string qtyCol = LangText("数量", "数量");
            if (!dgvItems.Columns.Contains(qtyCol)) return false;

            // WM_MOUSEWHEEL：lParam 为鼠标屏幕坐标（需转客户区再 HitTest），wParam 高16位为滚轮增量
            long lp = m.LParam.ToInt64();
            var screenPt = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            if (!dgvItems.RectangleToScreen(dgvItems.ClientRectangle).Contains(screenPt)) return false;

            Point clientPt = dgvItems.PointToClient(screenPt);
            DataGridView.HitTestInfo hit = dgvItems.HitTest(clientPt.X, clientPt.Y);
            if (hit.Type != DataGridViewHitTestType.Cell) return false;
            if (hit.ColumnIndex != dgvItems.Columns[qtyCol].Index) return false;

            long wp = m.WParam.ToInt64();
            int delta = (short)((wp >> 16) & 0xFFFF);
            if (delta == 0) return false;
            // MK_CONTROL(0x0008)：按住 Ctrl 时步长 ×10
            int step = ((wp & 0x0008) != 0 || (Control.ModifierKeys & Keys.Control) == Keys.Control) ? 10 : 1;

            try
            {
                if (dgvItems.IsCurrentCellInEditMode)
                {
                    try { dgvItems.EndEdit(); } catch { }
                }

                // 必须通过 DataBoundItem 取实际数据行：
                // hit.RowIndex 是筛选/排序后视图的行号，直接索引 _itemTable.Rows 会写错道具
                DataRowView drv = dgvItems.Rows[hit.RowIndex].DataBoundItem as DataRowView;
                if (drv == null) return false;
                DataRow row = drv.Row;
                int qty = Convert.ToInt32(row[qtyCol]);
                qty += delta > 0 ? step : -step;
                if (qty < 0) qty = 0;
                if (qty > 99) qty = 99;
                // 更新 DataTable 触发 dgvItems_CellValueChanged 写回链把数量写进存档字节
                row[qtyCol] = qty;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>全局滚轮消息过滤器：仅转发 WM_MOUSEWHEEL 给主窗体处理。</summary>
        private sealed class ItemWheelFilter : IMessageFilter
        {
            private const int WM_MOUSEWHEEL = 0x020A;
            private readonly MainForm _owner;

            public ItemWheelFilter(MainForm owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL) return false;
                return _owner.HandleItemWheel(ref m);
            }
        }

        #endregion

        #region 料理修改页

        /// <summary>FS 表格“装备谱石”下拉项（无/赤/青/緑/黄）按当前语言重建，
        /// 单元格值由 LoadFSChamberData 写入，两者必须同语言。</summary>
        private void RefreshFSChamberColumnItems()
        {
            if (dgvFSChamber == null || dgvFSChamber.Columns.Count < 2) return;
            var col = dgvFSChamber.Columns[1] as DataGridViewComboBoxColumn;
            if (col == null) return;
            string[] keys = { "无", "赤", "青", "緑", "黄" };
            col.Items.Clear();
            foreach (var k in keys)
                col.Items.Add(Lang.T(k));
        }

        /// <summary>按当前语言/搜索词重建 AD 技能列表（列表只显示命中项，勾选状态始终按真实技能 ID 从存档套用）。</summary>
        private void RebuildADSkillList()
        {
            if (clbADSkills == null) return;
            string kw = (_adSkillFilter ?? "").Trim();
            var ids = new List<int>();
            var texts = new List<string>();
            for (int i = 0; i < 88; i++)
            {
                string label = string.Format("{0:D2}: {1}", i, ADSkillDatabase.GetName(i));
                if (kw.Length > 0 && label.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0) continue;
                ids.Add(i);
                texts.Add(label);
            }
            bool prevLoading = _loading;
            _loading = true;   // 重建期间屏蔽 ItemCheck 写档
            try
            {
                _adSkillIds = ids.ToArray();
                clbADSkills.Items.Clear();
                for (int k = 0; k < texts.Count; k++)
                    clbADSkills.Items.Add(texts[k], false);
                ApplyADSkillChecksFromSave();
            }
            finally { _loading = prevLoading; }
        }

        /// <summary>按 _adSkillIds 映射把存档里各技能的掌握位套到当前显示行。</summary>
        private void ApplyADSkillChecksFromSave()
        {
            if (clbADSkills == null || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (cmbCharSelect == null) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            byte[] adBytes = _saveData.ReadBytes(baseOff + SaveOffsets.CHAR_AD_SKILL, SaveOffsets.CHAR_AD_SKILL_SIZE);
            for (int i = 0; i < clbADSkills.Items.Count; i++)
            {
                int sid = (_adSkillIds != null && i < _adSkillIds.Length) ? _adSkillIds[i] : i;
                if (sid < 0 || sid >= 88) continue;
                try
                {
                    bool learned = (adBytes[sid / 8] & (1 << (sid % 8))) != 0;
                    clbADSkills.SetItemChecked(i, learned);
                }
                catch { try { clbADSkills.SetItemChecked(i, false); } catch { } }
            }
        }

        /// <summary>按当前语言重建章节下拉（构建期生成的中文串无法被整树翻译覆盖）。</summary>
        private void RebuildStoryChapterCombo()
        {
            if (cmbStoryChapter == null) return;
            int sel = cmbStoryChapter.SelectedIndex;
            cmbStoryChapter.Items.Clear();
            foreach (int chNum in StoryJumpDatabase.GetChapters())
            {
                var ch = StoryJumpDatabase.GetChapter(chNum);
                if (ch != null)
                    cmbStoryChapter.Items.Add(string.Format(Lang.T("{0} ({1}分支)"), ch.DisplayChapter, ch.menu_branch_count));
            }
            if (cmbStoryChapter.Items.Count > 0)
                cmbStoryChapter.SelectedIndex = (sel >= 0 && sel < cmbStoryChapter.Items.Count) ? sel : 0;
        }

        /// <summary>按当前语言重建料理列表（DAT 在 InitializeComponent 之后才加载，必须重建一次）。</summary>
        private void RebuildCookingList()
        {
            if (clbCooking == null) return;
            int sel = clbCooking.SelectedIndex;
            clbCooking.ItemIcons = EnsureCookIcons();
            clbCooking.Items.Clear();
            foreach (var item in CookingDatabase.GetAll())
                clbCooking.Items.Add(string.Format("{0:D2}: {1}", item.id, CookingDatabase.GetName(item.id)));
            if (sel >= 0 && sel < clbCooking.Items.Count) clbCooking.SelectedIndex = sel;

            // 右侧熟练度网格的料理名（构建早于 DAT 加载，需要同步刷新）
            if (lblCookingMasteryName != null)
                for (int i = 0; i < lblCookingMasteryName.Length; i++)
                    lblCookingMasteryName[i].Text = CookingDatabase.GetName(i);
        }

        private void LoadCookingData()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (clbCooking == null || clbCooking.Items.Count == 0) return;

            _loading = true;
            try
            {
                uint cookingFlags = _saveData.ReadCookingFlags();
                int count = Math.Min(clbCooking.Items.Count, 20);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        bool learned = (cookingFlags & (1u << (i + 1))) != 0;
                        clbCooking.SetItemChecked(i, learned);
                    }
                    catch
                    {
                        clbCooking.SetItemChecked(i, false);
                    }
                }

                if (cmbCookingChar != null && cmbCookingChar.SelectedIndex >= 0)
                {
                    LoadCookingMasteryForChar(cmbCookingChar.SelectedIndex + 1);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void LoadCookingMasteryForChar(int charIndex)
        {
            if (_saveData == null || numCookingMastery == null) return;
            _loading = true;
            try
            {
                for (int i = 0; i < 20; i++)
                {
                    try { numCookingMastery[i].Value = _saveData.ReadCookingMastery(charIndex, i); } catch { }
                    UpdateCookingMasteryStar(i);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void btnCookingSelectAll_Click(object sender, EventArgs e)
        {
            if (clbCooking == null) return;
            for (int i = 0; i < clbCooking.Items.Count; i++)
                clbCooking.SetItemChecked(i, true);
        }

        private void btnCookingDeselectAll_Click(object sender, EventArgs e)
        {
            if (clbCooking == null) return;
            for (int i = 0; i < clbCooking.Items.Count; i++)
                clbCooking.SetItemChecked(i, false);
        }

        private void clbCooking_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_loading || _saveData == null) return;
            BeginInvoke(new Action(() => {
                uint cookingFlags = _saveData.ReadCookingFlags();
                cookingFlags &= ~0x1FFFFFEu;
                for (int i = 0; i < clbCooking.Items.Count && i < 20; i++)
                {
                    if (clbCooking.GetItemChecked(i))
                        cookingFlags |= (1u << (i + 1));
                }
                _saveData.WriteCookingFlags(cookingFlags);
            }));
        }

        private void numCookingMastery_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (cmbCookingChar == null) return;
            int charIdx = cmbCookingChar.SelectedIndex + 1;
            if (charIdx < 1 || charIdx > 7) return;
            int idx = (int)((NumericUpDown)sender).Tag;
            _saveData.WriteCookingMastery(charIdx, idx, (byte)((NumericUpDown)sender).Value);
            UpdateCookingMasteryStar(idx);
        }

        private void UpdateCookingMasteryStar(int index)
        {
            if (lblCookingMasteryStar == null || lblCookingMasteryStar.Length <= index) return;
            if (numCookingMastery == null || numCookingMastery.Length <= index) return;
            int star = _saveData.GetCookingMasteryStar((byte)numCookingMastery[index].Value);
            if (_ckStars[index] != null) _ckStars[index].Count = star;
            else lblCookingMasteryStar[index].Text = new string('⭐', star); // 兜底：改造前的旧路径
        }

        private void cmbCookingChar_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (cmbCookingChar.SelectedIndex < 0) return;
            LoadCookingMasteryForChar(cmbCookingChar.SelectedIndex + 1);
        }

        #endregion

        #region 系统数据页

        private void LoadToasysData()
        {
            if (_saveData == null || _saveData.Type != SaveType.Toasys) return;
            _loading = true;
            try
            {
                try { numToasysDifficulty.Value = (decimal)_saveData.ReadFloat(SaveOffsets.TOASYS_VERSION); } catch { }
                // 偏移语义见 SaveOffsets.TOASYS_* 注释（2026-08-19 双存档+IDA 定案）
                try { SetNumericSafe(numToasysGald, _saveData.ReadU32(SaveOffsets.TOASYS_GALD_MAX)); } catch { }
                try { SetNumericSafe(numToasysPlaytime, _saveData.ReadU32(SaveOffsets.TOASYS_PLAYTIME_MAX)); } catch { }
                try { SetNumericSafe(numToasysGaldSpent, _saveData.ReadU32(SaveOffsets.TOASYS_GALD_SPENT)); } catch { }
                try { SetNumericSafe(numToasysSaveCount, _saveData.ReadU32(SaveOffsets.TOASYS_SAVE_COUNT)); } catch { }
                try { SetNumericSafe(numToasysEncounter, _saveData.ReadU32(SaveOffsets.TOASYS_ENCOUNTER)); } catch { }
                try { SetNumericSafe(numToasysClearCount, _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT)); } catch { }
                chkSoundTest.Checked = _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT) != 0;
                try { SetNumericSafe(numToasysEscape, _saveData.ReadU32(SaveOffsets.TOASYS_ESCAPE)); } catch { }
                try { SetNumericSafe(numToasysMaxDamage, _saveData.ReadU32(SaveOffsets.TOASYS_MAX_DAMAGE)); } catch { }
                try { SetNumericSafe(numToasysMaxCombo, _saveData.ReadU32(SaveOffsets.TOASYS_MAX_COMBO)); } catch { }
                try { SetNumericSafe(numToasysDamageDealt, _saveData.ReadU32(SaveOffsets.TOASYS_DAMAGE_DEALT)); } catch { }
                try { SetNumericSafe(numToasysDamageTaken, _saveData.ReadU32(SaveOffsets.TOASYS_DAMAGE_TAKEN)); } catch { }
                try { SetNumericSafe(numToasysBattleTime, _saveData.ReadU32(SaveOffsets.TOASYS_BATTLE_TIME)); } catch { }
                for (int i = 0; i < SaveOffsets.TOASYS_CHAR_USAGE_COUNT; i++)
                {
                    try { SetNumericSafe(numToasysCharUsage[i], _saveData.ReadU32(SaveOffsets.TOASYS_CHAR_USAGE + i * 4)); } catch { }
                    UpdateUsagePct(i);
                }
                for (int i = 0; i < SaveOffsets.CHAR_KILL_COUNT; i++)
                {
                    try { SetNumericSafe(numToasysKillCount[i], _saveData.ReadU32(SaveOffsets.TOASYS_CHAR_KILLS + i * 4)); } catch { }
                }
            }
            finally
            {
                _loading = false;
            }
        }

        // 0x04 是版本号 float 0.2（sub_37D584 固定写入），控件已设为只读，不再写回
        private void numToasysDifficulty_ValueChanged(object sender, EventArgs e) { }
        private void numToasysGald_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_GALD_MAX, (uint)numToasysGald.Value); }
        private void numToasysPlaytime_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_PLAYTIME_MAX, (uint)numToasysPlaytime.Value); }
        private void numToasysGaldSpent_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_GALD_SPENT, (uint)numToasysGaldSpent.Value); }
        private void numToasysSaveCount_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_SAVE_COUNT, (uint)numToasysSaveCount.Value); }
        private void numToasysEncounter_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_ENCOUNTER, (uint)numToasysEncounter.Value); for (int i = 0; i < SaveOffsets.TOASYS_CHAR_USAGE_COUNT; i++) UpdateUsagePct(i); }
        private void numToasysClearCount_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            _saveData.WriteU32(SaveOffsets.TOASYS_CLEAR_COUNT, (uint)numToasysClearCount.Value);
            chkSoundTest.Checked = numToasysClearCount.Value > 0;
        }
        private void numToasysEscape_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_ESCAPE, (uint)numToasysEscape.Value); }
        private void numToasysMaxDamage_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_MAX_DAMAGE, (uint)numToasysMaxDamage.Value); }
        private void numToasysMaxCombo_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_MAX_COMBO, (uint)numToasysMaxCombo.Value); }
        private void numToasysDamageDealt_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_DAMAGE_DEALT, (uint)numToasysDamageDealt.Value); }
        private void numToasysDamageTaken_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; _saveData.WriteU32(SaveOffsets.TOASYS_DAMAGE_TAKEN, (uint)numToasysDamageTaken.Value); }
        // 战斗总时间为游戏内统计汇总（0x5D0），只读展示不写回
        private void numToasysCharUsage_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = (int)((NumericUpDown)sender).Tag;
            _saveData.WriteU32(SaveOffsets.TOASYS_CHAR_USAGE + idx * 4, (uint)((NumericUpDown)sender).Value);
            UpdateUsagePct(idx);
        }

        private void numToasysKillCount_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            int idx = (int)((NumericUpDown)sender).Tag;
            _saveData.WriteU32(SaveOffsets.TOASYS_CHAR_KILLS + idx * 4, (uint)((NumericUpDown)sender).Value);
        }

        // 使用率% = 计数 ÷ 遭遇数（0x1C）
        private void UpdateUsagePct(int idx)
        {
            if (lblToasysUsagePct == null || lblToasysUsagePct.Length <= idx) return;
            if (numToasysCharUsage == null || numToasysCharUsage.Length <= idx || numToasysEncounter == null) return;
            uint enc = (uint)numToasysEncounter.Value;
            if (enc == 0) { lblToasysUsagePct[idx].Text = "-"; return; }
            double pct = (double)(uint)numToasysCharUsage[idx].Value * 100.0 / enc;
            lblToasysUsagePct[idx].Text = pct.ToString("F1") + "%";
        }

        // 音效测试等通关后菜单 = 通关次数≠0（sub_333800/sub_333174 菜单构建）：
        // 勾选时若原值为 0 则写 1（保留已有更高值）；取消勾选清 0
        private void chkSoundTest_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            uint cur = _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT);
            if (chkSoundTest.Checked)
            {
                if (cur == 0)
                {
                    _saveData.WriteU32(SaveOffsets.TOASYS_CLEAR_COUNT, 1);
                    SetNumericSafe(numToasysClearCount, 1);
                }
            }
            else if (cur != 0)
            {
                _saveData.WriteU32(SaveOffsets.TOASYS_CLEAR_COUNT, 0);
                SetNumericSafe(numToasysClearCount, 0);
            }
        }

        // 收集累计全开：0x6C4 起 128B 位图全 FF（byte_53CFE0，含音效曲目等累计解锁）
        private void btnToasysUnlockAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.Toasys) return;
            byte[] fill = new byte[SaveOffsets.TOASYS_UNLOCK_BITMAP_SIZE];
            for (int i = 0; i < fill.Length; i++) fill[i] = 0xFF;
            _saveData.WriteBytes(SaveOffsets.TOASYS_UNLOCK_BITMAP, fill);
            MessageBox.Show(LangText("收集累计已全开（保存后生效）。", "コレクション累計を全開放しました（保存後に有効）。"), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        #endregion

        private class ComboItem
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public override string ToString() { return Name; }
        }

        #region 剧情跳跃标签页

        private StoryJumpDatabase.JumpEntry _selectedJumpEntry;

        /// <summary>
        /// 刷新剧情跳跃标签页的当前进度显示
        /// </summary>
        private void RefreshStoryJumpTab()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                lblStoryCurrentEventVal.Text = LangText("(未加载)", "(未読み込み)");
                lblStoryCurrentMapVal.Text = LangText("(未加载)", "(未読み込み)");
                lblStoryCurrentChapterVal.Text = LangText("(未加载)", "(未読み込み)");
                lblSideDoneStatus.Text = LangText("(未加载)", "(未読み込み)");
                RefreshAbilityStatus();
                return;
            }

            try
            {
                uint eventId = _saveData.ReadU32(SaveOffsets.BODY_EVENT_ID);
                uint mapId = _saveData.ReadU32(SaveOffsets.BODY_MAP_ID);
                string mapName = StoryJumpDatabase.GetMapName(mapId);
                string eventDesc = StoryJumpDatabase.GetEventDescription(eventId);
                int chapter = StoryJumpDatabase.EventIdToChapter(eventId);

                lblStoryCurrentEventVal.Text = string.Format("{0} ({1})", eventDesc, eventId);
                lblStoryCurrentMapVal.Text = string.Format("{0} ({1})", mapName, mapId);
                lblStoryCurrentChapterVal.Text = chapter > 0
                    ? string.Format(LangText("第 {0} 章", "第{0}章"), chapter)
                    : LangText("未知/特殊", "不明/特殊");
            }
            catch
            {
                lblStoryCurrentEventVal.Text = LangText("(读取失败)", "(読込失敗)");
            }

            RefreshAbilityStatus();
            RefreshSideDoneStatus();
            try { LayoutStoryPage(); } catch { }   // 文本变化后重新适配顶部卡片高度/字号
        }

        /// <summary>缪能力真实存储（MYU 000~004 存档差分 + SB7 ICB415 脚本定案）：
        /// 脚本变量 var149=缪火焰等级(0/1/2)、var150=缪撞击(0/1)、var151=缪飞天(0/1)，值在变量 8 字节结构 +0(value:u32)。
        /// 游戏判定是层级依赖：撞击=任意 var>0；火焰=var150>0 或 var151>0；飞行=var151>0。
        /// 故 var149 单独设只会表现为"撞击"（火焰需撞击/飞行解锁）。
        /// 双击 5 档循环（用户实测定案顺序）：未习得→缪撞击→火焰一级→缪飞天→火焰二级。</summary>
        private static readonly int[][] ABILITY_LEVELS = {
            new[] { 0, 0, 0 },  // 0 未习得
            new[] { 1, 0, 0 },  // 1 缪撞击（var149=1，火焰未解锁→仅撞击）
            new[] { 1, 1, 0 },  // 2 火焰一级（+var150=1 撞击解锁火焰）
            new[] { 1, 1, 1 },  // 3 缪飞天（+var151=1）
            new[] { 2, 1, 1 },  // 4 火焰二级（var149=2）
        };
        private static readonly string[] ABILITY_LEVEL_NAMES_CN = {
            "未习得", "缪撞击", "火焰一级", "缪飞天", "火焰二级"
        };
        private static readonly string[] ABILITY_LEVEL_NAMES_JP = {
            "未習得", "バンプ", "ファイア", "フライ", "ファイア2"
        };
        private static readonly string[] ABILITY_NAMES_CN = { "缪撞击", "缪火焰", "缪飞天" };
        private static readonly string[] ABILITY_NAMES_JP = { "ミュウバンプ", "ミュウファイア", "ミュウフライ" };

        private string AbilityName(int i)
        {
            return LangText(ABILITY_NAMES_CN[i], ABILITY_NAMES_JP[i]);
        }

        private int AbilityVarOffset(int i)
        {
            return SaveOffsets.SCRIPT_VARS + (149 + i) * 8;
        }

        private int GetAbilityValue(int i)
        {
            if (_saveData == null) return 0;
            int max = (i == 0) ? 2 : 1;
            int v = (int)_saveData.ReadU32(AbilityVarOffset(i));
            if (v < 0) v = 0;
            if (v > max) v = max;
            return v;
        }

        private void SetAbilityValue(int i, int v)
        {
            _saveData.WriteU32(AbilityVarOffset(i), (uint)v);
        }

        private int GetAbilityLevel()
        {
            int f = GetAbilityValue(0), b = GetAbilityValue(1), y = GetAbilityValue(2);
            for (int lv = ABILITY_LEVELS.Length - 1; lv >= 0; lv--)
            {
                if (f >= ABILITY_LEVELS[lv][0] && b >= ABILITY_LEVELS[lv][1] && y >= ABILITY_LEVELS[lv][2])
                    return lv;
            }
            return 0;
        }

        private void SetAbilityLevel(int lv)
        {
            SetAbilityValue(0, ABILITY_LEVELS[lv][0]);
            SetAbilityValue(1, ABILITY_LEVELS[lv][1]);
            SetAbilityValue(2, ABILITY_LEVELS[lv][2]);
        }

        /// <summary>刷新缪能力显示（按游戏判定：撞击=任意var>0；火焰=撞击/飞行解锁后看var149等级；飞天=var151>0）。</summary>
        private void RefreshAbilityStatus()
        {
            if (lblAbilityItems == null) return;
            bool hasSave = _saveData != null && _saveData.Type == SaveType.ToaXxx;
            int fire = GetAbilityValue(0);  // var149 火焰等级
            int bump = GetAbilityValue(1);  // var150 撞击
            int fly = GetAbilityValue(2);   // var151 飞天

            for (int i = 0; i < 3; i++)
            {
                string st;
                if (!hasSave)
                    st = LangText("未加载", "未読込");
                else if (i == 0)  // 缪撞击 = 任意 var>0
                {
                    bool ok = fire > 0 || bump > 0 || fly > 0;
                    st = LangText(ok ? "已习得" : "未习得", ok ? "習得済" : "未習得");
                }
                else if (i == 1)  // 缪火焰 = 撞击/飞行解锁后，等级看 var149
                {
                    bool unlocked = bump > 0 || fly > 0;
                    st = !unlocked
                        ? LangText("未习得", "未習得")
                        : (fire >= 2 ? LangText("火焰二级", "ファイア2") : LangText("火焰一级", "ファイア"));
                }
                else  // 缪飞天 = var151>0
                {
                    bool ok = fly > 0;
                    st = LangText(ok ? "已习得" : "未习得", ok ? "習得済" : "未習得");
                }
                lblAbilityItems[i].Text = Lang.TFormat("{0}：{1}", AbilityName(i), st);
            }

            // 卢克发型（长发/短发，双击切换）
            if (_stHairItem != null)
            {
                string hs;
                if (!hasSave) hs = LangText("未加载", "未読込");
                else hs = IsLukeShortHair() ? LangText("短发", "ショート") : LangText("长发", "ロング");
                _stHairItem.Text = Lang.TFormat("{0}：{1}", LangText("卢克发型", "ルークの髪型"), hs);
                _stHairItem.Invalidate();
            }
        }

        /// <summary>双击缪能力标签：按 5 档循环切换（未习得→缪撞击→火焰一级→缪飞天→火焰二级→未习得）。</summary>
        private void lblAbility_DoubleClick(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            var lbl = sender as Label;
            if (lbl == null) return;

            int lv = GetAbilityLevel();
            int nlv = (lv + 1) % ABILITY_LEVELS.Length;
            SetAbilityLevel(nlv);

            _saveData.FixChecksum();
            RefreshAbilityStatus();
            RefreshSideDoneStatus();

            string state = LangText(ABILITY_LEVEL_NAMES_CN[nlv], ABILITY_LEVEL_NAMES_JP[nlv]);
            statusLabel.Text = string.Format(LangText("缪能力：{0}", "ミュウ能力：{0}"), state);
        }

        /// <summary>支线完成状态：按任务级完成标志统计（complete_flag 非 0 的任务中，已完成数）。</summary>
        private void RefreshSideDoneStatus()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                if (lblSideDoneStatus != null)
                    lblSideDoneStatus.Text = LangText("支线任务完成情况：(未加载)", "サブクエスト完了：(未読み込み)");
                if (lstQuestSummary != null) lstQuestSummary.Items.Clear();
                return;
            }
            int done = 0, tracked = 0;
            foreach (int pg in SideQuestJumpDatabase.GetPages())
            {
                var entries = SideQuestJumpDatabase.GetEntries(pg);
                if (entries == null) continue;
                foreach (var ent in entries)
                {
                    if (ent.complete_flag <= 0) continue;
                    tracked++;
                    if (IsFlagSet(ent.complete_flag)) done++;
                }
            }
            lblSideDoneStatus.Text = string.Format(
                LangText("支线任务完成情况：{0} / {1} 个已达成（★=有完成标志的任务；其余任务无独立完成标志）",
                    "サブクエスト完了：{0} / {1}（★=完了フラグありのタスク）"),
                done, tracked);
            PopulateSideQuestList();
            PopulateQuestSummary();
        }

        /// <summary>聚合完成度：按 quest 名聚合多步任务（n/m），显示已完成里程碑数/总数。</summary>
        private void PopulateQuestSummary()
        {
            if (lstQuestSummary == null) return;
            lstQuestSummary.Items.Clear();
            bool hasSave = _saveData != null && _saveData.Type == SaveType.ToaXxx;

            // quest_name -> 去重 complete_flag 列表
            var questFlags = new Dictionary<string, List<int>>();
            foreach (int pg in SideQuestJumpDatabase.GetPages())
            {
                var entries = SideQuestJumpDatabase.GetEntries(pg);
                if (entries == null) continue;
                foreach (var ent in entries)
                {
                    if (ent.quest_total <= 1 || ent.complete_flag <= 0) continue;
                    if (!questFlags.ContainsKey(ent.quest_name))
                        questFlags[ent.quest_name] = new List<int>();
                    if (!questFlags[ent.quest_name].Contains(ent.complete_flag))
                        questFlags[ent.quest_name].Add(ent.complete_flag);
                }
            }

            foreach (var kv in questFlags.OrderBy(k => k.Key))
            {
                int total = kv.Value.Count;
                if (total == 0) continue;  // 无独立完成标志的 quest 不显示
                int done = 0;
                if (hasSave)
                    foreach (int f in kv.Value)
                        if (IsFlagSet(f)) done++;
                string bar = done >= total ? "✔" : (done > 0 ? "◐" : "✘");
                lstQuestSummary.Items.Add(string.Format("{0} {1}{2}", bar, Lang.TContent(kv.Key),
                    Lang.TFormat("（{0}/{1}）", done, total)));
            }
        }

        /// <summary>批量设置/清除所有支线任务的完成标志。</summary>
        private void SetAllSideComplete(bool set)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            foreach (int pg in SideQuestJumpDatabase.GetPages())
            {
                var entries = SideQuestJumpDatabase.GetEntries(pg);
                if (entries == null) continue;
                foreach (var ent in entries)
                    if (ent.complete_flag > 0)
                        SetStoryFlag(ent.complete_flag, set);
            }
            _saveData.FixChecksum();
            RefreshSideDoneStatus();
            statusLabel.Text = set
                ? LangText("已全部完成所有支线任务", "すべてのサブクエストを完了にしました")
                : LangText("已重置所有支线任务", "すべてのサブクエストをリセットしました");
        }

        private void btnSideAllDone_Click(object sender, EventArgs e)
        {
            SetAllSideComplete(true);
        }

        private void btnSideAllReset_Click(object sender, EventArgs e)
        {
            SetAllSideComplete(false);
        }

        private List<StoryJumpDatabase.JumpEntry> _currentChapterEntries = new List<StoryJumpDatabase.JumpEntry>();
        private List<StoryJumpDatabase.JumpEntry> _currentStoryEntries = new List<StoryJumpDatabase.JumpEntry>();

        private void cmbStoryChapter_SelectedIndexChanged(object sender, EventArgs e)
        {
            _currentChapterEntries.Clear();
            int idx = cmbStoryChapter.SelectedIndex;
            if (idx >= 0)
            {
                var chapters = new List<int>(StoryJumpDatabase.GetChapters());
                if (idx < chapters.Count)
                {
                    var ch = StoryJumpDatabase.GetChapter(chapters[idx]);
                    if (ch != null)
                        foreach (var item in ch.items)
                            if (!string.IsNullOrEmpty(item.menu_name))
                                _currentChapterEntries.Add(item);
                }
            }
            PopulateStoryBranches();
        }

        private void PopulateStoryBranches()
        {
            lstStoryBranches.Items.Clear();
            _currentStoryEntries.Clear();
            _selectedJumpEntry = null;
            btnStoryJump.Enabled = false;
            btnStoryJumpNoEvent.Enabled = false;
            lblStoryTargetInfo.Text = "";

            string kw = txtStorySearch != null ? txtStorySearch.Text.Trim() : "";
            if (kw.Length == 0)
            {
                // 无搜索词：显示当前章节分支
                foreach (var item in _currentChapterEntries)
                {
                    _currentStoryEntries.Add(item);
                    lstStoryBranches.Items.Add(item.DisplayName);
                }
            }
            else
            {
                // 全局搜索：跨所有章节
                foreach (int chNum in StoryJumpDatabase.GetChapters())
                {
                    var ch = StoryJumpDatabase.GetChapter(chNum);
                    if (ch == null) continue;
                    foreach (var item in ch.items)
                    {
                        if (string.IsNullOrEmpty(item.menu_name)) continue;
                        if (item.DisplayName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0
                            && item.menu_name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        _currentStoryEntries.Add(item);
                        lstStoryBranches.Items.Add(Lang.TFormat("【{0}】{1}", ch.DisplayChapter, item.DisplayName));
                    }
                }
            }
        }

        private void txtStorySearch_TextChanged(object sender, EventArgs e)
        {
            PopulateStoryBranches();
        }

        private void lstStoryBranches_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = lstStoryBranches.SelectedIndex;
            if (idx < 0 || idx >= _currentStoryEntries.Count)
            {
                _selectedJumpEntry = null;
                btnStoryJump.Enabled = false;
                btnStoryJumpNoEvent.Enabled = false;
                lblStoryTargetInfo.Text = "";
                return;
            }
            _selectedJumpEntry = _currentStoryEntries[idx];

            bool hasJumpData = (_selectedJumpEntry.map_id != 0 || _selectedJumpEntry.event_id != 0)
                && _selectedJumpEntry.map_id < 650;  // >=8000 为场景事件ID（运行时触发，无法用存档地图ID跳转）
            bool isSceneEvent = _selectedJumpEntry.map_id >= 8000;
            btnStoryJump.Enabled = hasJumpData;
            btnStoryJumpNoEvent.Enabled = hasJumpData;

            if (!hasJumpData)
            {
                if (isSceneEvent)
                {
                    lblStoryTargetInfo.Text = _selectedJumpEntry.DisplayName + "\n\n" +
                        LangText("（场景事件，需运行时触发，无法用存档跳转）", "（シーンイベント、ランタイム専用）");
                }
                else
                {
                    lblStoryTargetInfo.Text = _selectedJumpEntry.DisplayName + "\n\n" +
                        LangText("（此分支无跳转数据）", "（このシーンにジャンプデータなし）");
                }
                return;
            }

            string mapName = Lang.TContent(_selectedJumpEntry.map_name);
            if (string.IsNullOrEmpty(mapName))
                mapName = StoryJumpDatabase.GetMapName(_selectedJumpEntry.map_id);
            string eventDesc = _selectedJumpEntry.event_id == 0
                ? LangText("无事件（自定义画面）", "イベントなし")
                : StoryJumpDatabase.GetEventDescription(_selectedJumpEntry.event_id);

            bool hasCoord = _selectedJumpEntry.x != 0 || _selectedJumpEntry.y != 0
                || _selectedJumpEntry.z != 0 || _selectedJumpEntry.angle != 0;
            string coordText = hasCoord
                ? string.Format(LangText("坐标 X={0} Y={1} Z={2} 朝向={3}°", "座標 X={0} Y={1} Z={2} 向き={3}°"),
                    _selectedJumpEntry.x, _selectedJumpEntry.y, _selectedJumpEntry.z, _selectedJumpEntry.angle)
                : LangText("坐标：地图默认出生点", "座標：マップ初期位置");

            lblStoryTargetInfo.Text = string.Format(
                "{0}\n\n{1}: {2} ({3})\n{4}: {5} ({6})\n{7}",
                _selectedJumpEntry.DisplayName,
                LangText("目标地图", "目標マップ"), mapName, _selectedJumpEntry.map_id,
                LangText("目标事件", "目標イベント"), eventDesc, _selectedJumpEntry.event_id,
                coordText);
        }

        private void btnStoryJump_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedJumpEntry == null) return;

            ExecuteStoryJump(_selectedJumpEntry.map_id, _selectedJumpEntry.event_id, true,
                _selectedJumpEntry.x, _selectedJumpEntry.y, _selectedJumpEntry.z, _selectedJumpEntry.angle,
                _selectedJumpEntry.set_flags, _selectedJumpEntry.clear_flags);
        }

        private void btnStoryJumpNoEvent_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedJumpEntry == null) return;

            ExecuteStoryJump(_selectedJumpEntry.map_id, 0, false,
                _selectedJumpEntry.x, _selectedJumpEntry.y, _selectedJumpEntry.z, _selectedJumpEntry.angle,
                _selectedJumpEntry.set_flags, _selectedJumpEntry.clear_flags);
        }

        #region 自定义跳转标签页

        private void btnCustomLoadCurrent_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                statusLabel.Text = LangText("请先加载主存档", "先にメインセーブデータを読込してください");
                return;
            }
            txtCustomMap.Text = _saveData.ReadU32(SaveOffsets.BODY_MAP_ID).ToString();
            txtCustomEvent.Text = _saveData.ReadU32(SaveOffsets.BODY_EVENT_ID).ToString();
            txtCustomX.Text = _saveData.ReadFloat(SaveOffsets.BODY_PLAYER_X).ToString("0.###");
            txtCustomY.Text = _saveData.ReadFloat(SaveOffsets.BODY_PLAYER_Y).ToString("0.###");
            txtCustomZ.Text = _saveData.ReadFloat(SaveOffsets.BODY_PLAYER_Z).ToString("0.###");
            txtCustomAngle.Text = _saveData.ReadFloat(SaveOffsets.BODY_PLAYER_ANGLE).ToString("0.###");
            statusLabel.Text = LangText("已读入当前存档的地图/事件/坐标值", "現在のセーブデータの値を取込しました");
        }

        private void btnCustomJump_Click(object sender, EventArgs e)
        {
            CustomJump(true);
        }

        private void btnCustomJumpMapOnly_Click(object sender, EventArgs e)
        {
            CustomJump(false);
        }

        /// <summary>单击「搜索」弹出地图搜索窗口，选中后填入地图ID。</summary>
        private void btnCustomSearchMap_Click(object sender, EventArgs e)
        {
            using (var dlg = new JumpSearchForm(JumpSearchForm.SearchMode.Map))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtCustomMap.Text = dlg.SelectedId.ToString();
                    statusLabel.Text = string.Format(LangText("已填入地图ID: {0} ({1})", "マップIDを反映: {0} ({1})"),
                        dlg.SelectedId, dlg.SelectedName);
                }
            }
        }

        /// <summary>单击「搜索」弹出事件搜索窗口，选中后填入事件ID。</summary>
        private void btnCustomSearchEvent_Click(object sender, EventArgs e)
        {
            using (var dlg = new JumpSearchForm(JumpSearchForm.SearchMode.Event))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtCustomEvent.Text = dlg.SelectedId.ToString();
                    statusLabel.Text = string.Format(LangText("已填入事件ID: {0} ({1})", "イベントIDを反映: {0} ({1})"),
                        dlg.SelectedId, dlg.SelectedName);
                }
            }
        }

        /// <summary>解析自定义跳转输入框并执行跳转。坐标留空按 0 处理（X、Z 同 0 时游戏用默认出生点）。</summary>
        private void CustomJump(bool writeEvent)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            if (!uint.TryParse(txtCustomMap.Text.Trim(), out uint mapId) || mapId > 649)
            {
                MessageBox.Show(
                    LangText("地图ID 必须是 0~649 的十进制整数。", "マップIDは0～649の10進整数で入力してください。"),
                    LangText("输入错误", "入力エラー"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            uint eventId = 0;
            if (writeEvent && !uint.TryParse(txtCustomEvent.Text.Trim(), out eventId))
            {
                MessageBox.Show(
                    LangText("事件ID 必须是 0 以上的十进制整数（0 = 不触发事件）。", "イベントIDは0以上の10進整数で入力してください（0 = イベントなし）。"),
                    LangText("输入错误", "入力エラー"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            float x = ParseCustomFloat(txtCustomX.Text);
            float y = ParseCustomFloat(txtCustomY.Text);
            float z = ParseCustomFloat(txtCustomZ.Text);
            float angle = ParseCustomFloat(txtCustomAngle.Text);

            ExecuteStoryJump(mapId, eventId, writeEvent, x, y, z, angle, null, null);
        }

        private static float ParseCustomFloat(string text)
        {
            return float.TryParse((text ?? "").Trim(), out float v) ? v : 0f;
        }

        #endregion

        private void ExecuteStoryJump(uint mapId, uint eventId, bool writeEvent, float x, float y, float z, float angle,
            System.Collections.Generic.List<int> setFlags, System.Collections.Generic.List<int> clearFlags)
        {
            try
            {
                _loading = true;

                // 写地图ID
                _saveData.WriteU32(SaveOffsets.BODY_MAP_ID, mapId);

                // 同步头部地图信息（BuildToaSaveBuffer sub_37C948 每次存档都会重写这两处；
                // 游戏读档/存档界面显示的地图ID(0x34)和地名(0x4C)必须一起改，否则跳转后
                // 界面仍显示旧地图）。0x4C = maptable 显示名（TBL 编码，sub_2D8E14 原样 strcpy）。
                _saveData.HeadMapId = mapId;
                if (mapId >= 1 && mapId < 650)
                {
                    string mapDispName = StoryJumpDatabase.GetMapName(mapId);
                    if (!string.IsNullOrEmpty(mapDispName) && !mapDispName.StartsWith("<"))
                    {
                        // PS2 存档：DB 显示名为 3DS 中文译文，用 cp932 写入会产生大量 '?' 替换
                        // → 记忆卡列表显示会乱码；游戏下次内存档会按 JP 码表重写正确地名。
                        // PS2 跳过 0x4C 写入；3DS 仍按 TBL 编码写入（编码失败也只是跳过，不影响跳转本身）。
                        if (_saveData.Platform != Platform.Ps2)
                            _saveData.WriteLocationName(mapDispName, out string nameErr);
                    }
                }

                // 写坐标（入口点编号转 float，与 MapWarp 命令一致）
                // fallback 条件 = X==0 且 Z==0 时才用默认 X=0.01/Z=0.02（反汇编 sub_1A149C:
                //   VCMP X,0; VLDREQ Z; VCMPEQ Z,0 → 仅当 X 和 Z 都为 0 才 fallback，缺一不可）
                float fx = x;
                float fz = z;
                if (fx == 0.0f && fz == 0.0f)
                {
                    fx = 0.01f;
                    fz = 0.02f;
                }
                _saveData.WriteFloat(SaveOffsets.BODY_PLAYER_X, fx);
                _saveData.WriteFloat(SaveOffsets.BODY_PLAYER_Y, y);
                _saveData.WriteFloat(SaveOffsets.BODY_PLAYER_Z, fz);
                _saveData.WriteFloat(SaveOffsets.BODY_PLAYER_ANGLE, angle);

                // 写事件ID（关键：触发对应剧情脚本）
                if (writeEvent)
                {
                    _saveData.WriteU32(SaveOffsets.BODY_EVENT_ID, eventId);
                }

                // 写剧情 flag（SET_FLAG/CLEAR_FLAG，关键：部分分支依赖 flag 区分支线/状态）
                // flag N 存储在 file FLAG_BITMAP(0x218) + N/8 的 bit(N%8)
                if (setFlags != null)
                    foreach (int f in setFlags) SetStoryFlag(f, true);
                if (clearFlags != null)
                    foreach (int f in clearFlags) SetStoryFlag(f, false);

                // 重算双校验和（PS2/3DS 按平台分发）
                _saveData.FixChecksum();

                _loading = false;
                RefreshStoryJumpTab();

                string mode = writeEvent
                    ? LangText("地图+事件", "マップ+イベント")
                    : LangText("仅地图", "マップのみ");
                string mapName = StoryJumpDatabase.GetMapName(mapId);
                statusLabel.Text = string.Format(LangText("已跳转: {0} -> {1} ({2})", "ジャンプ完了: {0} → {1} ({2})"),
                    mode, mapName, mapId);
            }
            catch (Exception ex)
            {
                _loading = false;
                System.Windows.Forms.MessageBox.Show(
                    string.Format(LangText("跳转失败: {0}", "ジャンプ失敗: {0}"), ex.Message),
                    LangText("错误", "エラー"),
                    System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
            }
        }

        /// <summary>设置/清除剧情 flag。统一走 SaveData（内部经 MapOffset 适配 PS2），
        /// 不再直接下标 _saveData.Buffer，避免绕过平台偏移翻译。</summary>
        private void SetStoryFlag(int flagNum, bool set)
        {
            if (_saveData == null) return;
            _saveData.WriteGlobalFlag(flagNum, set);
        }

        #region 支线跳跃标签页

        private SideQuestJumpDatabase.SideEntry _selectedSideEntry;
        private List<SideQuestJumpDatabase.SideEntry> _sideEntriesForCurrentPage = new List<SideQuestJumpDatabase.SideEntry>();

        /// <summary>读取剧情 flag。flag N 位于 file FLAG_BITMAP(0x218) + N/8 字节的 bit(N%8)。越界返回 false。</summary>
        private bool IsFlagSet(int flagNum)
        {
            if (_saveData == null || flagNum <= 0) return false;
            return _saveData.ReadGlobalFlag(flagNum);
        }

        /// <summary>当前任务的完成状态文字。</summary>
        private string SideEntryStatus(SideQuestJumpDatabase.SideEntry ent)
        {
            if (ent.complete_flag <= 0)
                return LangText("—", "—");
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
                return LangText("未加载", "未読込");
            return IsFlagSet(ent.complete_flag)
                ? LangText("已完成", "完了")
                : LangText("未完成", "未完了");
        }

        private void PopulateSideQuestList()
        {
            lstSideQuests.Items.Clear();
            _sideEntriesForCurrentPage.Clear();
            _selectedSideEntry = null;
            btnSideJump.Enabled = false;
            btnSideToggleComplete.Enabled = false;
            lblSideTargetInfo.Text = "";

            string kw = txtSideSearch != null ? txtSideSearch.Text.Trim() : "";
            bool hasSave = _saveData != null && _saveData.Type == SaveType.ToaXxx;

            // 构建 (页前缀, entry) 显示列表
            var show = new List<KeyValuePair<string, SideQuestJumpDatabase.SideEntry>>();
            if (kw.Length == 0)
            {
                // 无搜索词：显示当前页
                int idx = cmbSidePage.SelectedIndex;
                if (idx < 0) return;
                var pages = new List<int>(SideQuestJumpDatabase.GetPages());
                if (idx >= pages.Count) return;
                var entries = SideQuestJumpDatabase.GetEntries(pages[idx]);
                if (entries == null) return;
                foreach (var ent in entries)
                    show.Add(new KeyValuePair<string, SideQuestJumpDatabase.SideEntry>("", ent));
            }
            else
            {
                // 全局搜索：跨所有页
                foreach (int pg in SideQuestJumpDatabase.GetPages())
                {
                    var entries = SideQuestJumpDatabase.GetEntries(pg);
                    if (entries == null) continue;
                    foreach (var ent in entries)
                        if (ent.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                            show.Add(new KeyValuePair<string, SideQuestJumpDatabase.SideEntry>(
                                string.Format(LangText("第{0}页 ", "第{0}ページ "), pg), ent));
                }
            }

            foreach (var kv in show)
            {
                var ent = kv.Value;
                _sideEntriesForCurrentPage.Add(ent);
                string marker, status;
                if (ent.complete_flag <= 0) { marker = "· "; status = LangText("—", "—"); }
                else if (!hasSave) { marker = "· "; status = LangText("未加载", "未読込"); }
                else if (IsFlagSet(ent.complete_flag)) { marker = "✔ "; status = LangText("已完成", "完了"); }
                else { marker = "✘ "; status = LangText("未完成", "未完了"); }
                lstSideQuests.Items.Add(string.Format("{0}{1}{2}　[{3}]", marker, kv.Key, ent.DisplayName, status));
            }
        }

        private void cmbSidePage_SelectedIndexChanged(object sender, EventArgs e)
        {
            PopulateSideQuestList();
        }

        private void txtSideSearch_TextChanged(object sender, EventArgs e)
        {
            PopulateSideQuestList();
        }

        private void lstSideQuests_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = lstSideQuests.SelectedIndex;
            if (idx < 0 || idx >= _sideEntriesForCurrentPage.Count)
            {
                _selectedSideEntry = null;
                btnSideJump.Enabled = false;
                btnSideToggleComplete.Enabled = false;
                lblSideTargetInfo.Text = "";
                try { LayoutStoryPanes(); } catch { }
                return;
            }
            _selectedSideEntry = _sideEntriesForCurrentPage[idx];
            btnSideJump.Enabled = true;
            btnSideToggleComplete.Enabled = _selectedSideEntry.complete_flag > 0;

            string mapName = StoryJumpDatabase.GetMapName(_selectedSideEntry.map_id);
            string evtDesc = StoryJumpDatabase.GetEventDescription(_selectedSideEntry.event_id);
            string status = SideEntryStatus(_selectedSideEntry);
            lblSideTargetInfo.Text = string.Format(
                LangText("任务：{0}\n状态：{1}\n事件：{2} ({3})\n地图：{4} ({5})\n坐标：X={6} Y={7} Z={8} 朝向={9}\nSET flag：{10}\nCLR flag：{11}",
                    "タスク：{0}\n状態：{1}\nイベント：{2} ({3})\nマップ：{4} ({5})\n座標：X={6} Y={7} Z={8} 向き={9}\nSET flag：{10}\nCLR flag：{11}"),
                _selectedSideEntry.DisplayName, status, evtDesc, _selectedSideEntry.event_id, mapName, _selectedSideEntry.map_id,
                _selectedSideEntry.x, _selectedSideEntry.y, _selectedSideEntry.z, _selectedSideEntry.angle,
                string.Join(",", _selectedSideEntry.set_flags), string.Join(",", _selectedSideEntry.clear_flags));
            try { LayoutStoryPanes(); } catch { }   // 详情文字行数随任务/语言变化，按实际高度重新分配
        }

        private void btnSideJump_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedSideEntry == null) return;

            ExecuteStoryJump(_selectedSideEntry.map_id, _selectedSideEntry.event_id, true,
                _selectedSideEntry.x, _selectedSideEntry.y, _selectedSideEntry.z, _selectedSideEntry.angle,
                _selectedSideEntry.set_flags, _selectedSideEntry.clear_flags);
        }

        /// <summary>切换所选支线任务的完成状态（set/clear complete_flag）。</summary>
        private void ToggleSideComplete()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedSideEntry == null) return;
            int flag = _selectedSideEntry.complete_flag;
            if (flag <= 0)
            {
                statusLabel.Text = LangText("该任务无独立完成标志，无法切换", "このタスクは個別完了フラグなし");
                return;
            }
            bool cur = IsFlagSet(flag);
            SetStoryFlag(flag, !cur);
            _saveData.FixChecksum();
            int sel = lstSideQuests.SelectedIndex;
            RefreshSideDoneStatus();
            if (sel >= 0 && sel < lstSideQuests.Items.Count)
            {
                lstSideQuests.SelectedIndex = sel;
            }
            statusLabel.Text = string.Format(LangText("「{0}」→ {1}", "「{0}」→ {1}"),
                _selectedSideEntry.DisplayName,
                !cur ? LangText("已完成", "完了") : LangText("未完成", "未完了"));
        }

        private void btnSideToggleComplete_Click(object sender, EventArgs e)
        {
            ToggleSideComplete();
        }

        private void lstSideQuests_DoubleClick(object sender, EventArgs e)
        {
            ToggleSideComplete();
        }

        #endregion

        #endregion
    }
}
