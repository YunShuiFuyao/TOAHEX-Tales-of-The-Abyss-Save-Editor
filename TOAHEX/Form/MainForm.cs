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
            // 开发自检：TOAHEX_SIZE=宽x高 指定窗口尺寸（验证最小尺寸布局）
            string sizeEnv = Environment.GetEnvironmentVariable("TOAHEX_SIZE");
            if (!string.IsNullOrEmpty(sizeEnv))
            {
                var parts = sizeEnv.ToLowerInvariant().Split('x');
                int sw, sh;
                if (parts.Length == 2 && int.TryParse(parts[0], out sw) && int.TryParse(parts[1], out sh))
                    this.Size = new Size(sw, sh);
            }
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
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_CHARSEL"), out idx)
                && cmbCharSelect != null && idx >= 0 && idx < cmbCharSelect.Items.Count)
                cmbCharSelect.SelectedIndex = idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_ITEMCAT"), out idx)
                && cmbItemCategory != null && idx >= 0 && idx < cmbItemCategory.Items.Count)
                cmbItemCategory.SelectedIndex = idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_STORYSUB"), out idx)
                && idx >= 0 && idx < subStoryTab.TabPages.Count)
                subStoryTab.SelectedIndex = idx;
            if (int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_SHOPSUB"), out idx)
                && _shopTabs != null && idx >= 0 && idx < 2)
                _shopTabs.SelectedIndex = idx;

            // 隐藏的子页模型没有原生句柄通知：手动同步自绘标签条与子页显示
            try
            {
                if (_cSubTabs != null) { _cSubTabs.RefreshView(); ShowCharSubPage(); }
                if (_stTabs != null) { _stTabs.RefreshView(); ShowStorySubPage(); }
                if (_shopTabs != null) { _shopTabs.RefreshView(); ShowShopSubPage(); }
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
                        // 2) 状态：读 Poison 样本 → 勾选应=中毒；再勾石化 → 位图叠加；取消中毒 → 仅剩石化(0x08)
                        LoadSaveFile(Path.Combine(root, @"角色状态\Poison\TOA_002"));
                        UiLog("NEWFEAT status poison checks=" + StatusCheckedMask() + " byte=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS));
                        _cStatusChk[3].Checked = true;
                        UiLog("NEWFEAT status +petrify checks=" + StatusCheckedMask() + " byte=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS));
                        _cStatusChk[1].Checked = false;
                        UiLog("NEWFEAT status petrify only checks=" + StatusCheckedMask() + " byte=" + _saveData.ReadU8(_saveData.GetCharBaseOffset(1) + SaveOffsets.CHAR_STATUS));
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
                        SetCharStatusIndex(2);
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
                                SetCharStatusIndex(ci % 7 + 1);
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
                            dlg = new EquipSelectForm(1, 0, cur, _saveData);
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
            // 自检：装备选择器真实构造/绑定（截图/日志核对候选列、背包数与穿戴者）
            if (dlgKind == "equipselftest" || dlgKind == "equipselftest4")
            {
                var te = new System.Windows.Forms.Timer { Interval = 1500 };
                te.Tick += (s3, e3) =>
                {
                    te.Stop();
                    try
                    {
                        int slot = dlgKind == "equipselftest4" ? 4 : 0;
                        int cur = _saveData != null ? EquipService.GetSlotId(_saveData, 1, slot) : 0;
                        var d = new EquipSelectForm(1, slot, cur, _saveData);
                        d.Show(this);
                        var t2 = new System.Windows.Forms.Timer { Interval = 700 };
                        t2.Tick += (s4, e4) =>
                        {
                            t2.Stop();
                            try { UiLog("EQDIALOG slot=" + slot + "\r\n" + d.DebugDump()); }
                            catch (Exception ex) { UiLog("EQDIALOG dump err " + ex); }
                            try { d.Close(); } catch { }
                            Close();
                        };
                        t2.Start();
                    }
                    catch (Exception ex) { UiLog("EQDIALOG err " + ex); Close(); }
                };
                te.Start();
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

#if DEBUG
            // 自检：maxlevel=全角色满级后字段一致性；growth=等级+1按成长值重算（只写内存不保存，日志见 TOAHEX_UI_DEBUG）
            string selfTest = Environment.GetEnvironmentVariable("TOAHEX_SELFTEST");
            if (selfTest == "maxlevel" || selfTest == "growth" || selfTest == "status" || selfTest == "toasysreset")
            {
                var ts = new System.Windows.Forms.Timer { Interval = 1400 };
                ts.Tick += (s5, e5) =>
                {
                    ts.Stop();
                    try
                    {
                        if (selfTest == "toasysreset")
                        {
                            // 验证「取消勾选」会先弹确认框且默认按“否”时不改档
                            if (_saveData != null && _saveData.Type == SaveType.Toasys)
                            {
                                uint before = _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT);
                                var killer = new System.Windows.Forms.Timer { Interval = 1200 };
                                killer.Tick += (a, b) =>
                                {
                                    killer.Stop();
                                    try { SendKeys.SendWait("{ESC}"); } catch { }
                                };
                                killer.Start();
                                chkSoundTest.Checked = false;
                                killer.Stop();
                                UiLog("SELFTEST toasysreset before=" + before
                                    + " after=" + _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT)
                                    + " checked=" + chkSoundTest.Checked);
                            }
                        }
                        else if (_saveData != null && _saveData.Type == SaveType.ToaXxx)
                        {
                            int b = _saveData.GetCharBaseOffset(1);
                            if (selfTest == "maxlevel")
                            {
                                ApplyMaxAllLevelsCore();
                                UiLog("SELFTEST maxlevel baseHP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_MAXHP)
                                    + " totalHP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_MAXHP_COPY)
                                    + " baseAtk10=" + _saveData.ReadU32(b + SaveOffsets.CHAR_PATK)
                                    + " sumAtk=" + _saveData.ReadU32(b + SaveOffsets.CHAR_EQUIP_SUM_ATK)
                                    + " totAtk=" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK)
                                    + " totDef=" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF)
                                    + " totSpAtk=" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK)
                                    + " totSpDef=" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FDEF)
                                    + " totAgi=" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_AGI)
                                    + " curHP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_HP)
                                    + " curTP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_TP)
                                    + " baseTP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_MAXTP)
                                    + " totTP=" + _saveData.ReadU32(b + SaveOffsets.CHAR_MAXTP_COPY)
                                    + " luck=" + _saveData.ReadU32(b + SaveOffsets.CHAR_LUCK_TOTAL)
                                    + " level=" + (_saveData.ReadU32(b + SaveOffsets.CHAR_LEVEL) & 0xFF));
                            }
                            else if (selfTest == "growth")
                            {
                                int tBefore = (int)_saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK);
                                int dBefore = (int)_saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF);
                                int sBefore = (int)_saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK);
                                chkLevelGrowth.Checked = true;
                                numGrowPATK.Value = 4; numGrowPDEF.Value = 3; numGrowFATK.Value = 5; numGrowFDEF.Value = 2; numGrowAGI.Value = 1;
                                numLevel.Value = 94; // +1 级触发 ApplyLevelGrowth
                                UiLog("SELFTEST growth atkTot " + tBefore + "→" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK)
                                    + " (期望 +4) defTot " + dBefore + "→" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF) + " (期望 +3)"
                                    + " spAtkTot " + sBefore + "→" + _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK) + " (期望 +5)"
                                    + " atkBase10=" + _saveData.ReadU32(b + SaveOffsets.CHAR_PATK)
                                    + " defBase10=" + _saveData.ReadU32(b + SaveOffsets.CHAR_FATK)
                                    + " spAtkBase10=" + _saveData.ReadU32(b + SaveOffsets.CHAR_PDEF)
                                    + " lv=" + _saveData.ReadU32(b + SaveOffsets.CHAR_LEVEL));
                            }
                            else
                            {
                                // 状态多选自检：勾选中毒 → 0x02；再加石化 → 0x0A（保留已有位）；取消中毒 → 0x08；全取消 → 0x00
                                int off = b + SaveOffsets.CHAR_STATUS;
                                int fxOff = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + SaveOffsets.SCRIPT_VAR_STATUS_FX * 8;
                                _cStatusChk[1].Checked = true;
                                UiLog("SELFTEST status poison byte=" + _saveData.ReadU8(off) + " fx=" + _saveData.ReadU16(fxOff)
                                    + "/" + _saveData.ReadU16(fxOff + 2) + "/" + _saveData.ReadU32(fxOff + 4));
                                _cStatusChk[3].Checked = true;
                                UiLog("SELFTEST status +petrify byte=" + _saveData.ReadU8(off) + " fxHigh=" + _saveData.ReadU16(fxOff + 2));
                                _cStatusChk[1].Checked = false;
                                UiLog("SELFTEST status petrify byte=" + _saveData.ReadU8(off));
                                foreach (Language lang in new[] { Language.EN, Language.JP, Language.CN })
                                {
                                    LanguageConfig.Current = lang;
                                    Application.DoEvents();
                                    var names = new System.Text.StringBuilder();
                                    for (int i = 0; i < _cStatusChk.Length; i++)
                                    {
                                        if (i > 0) names.Append('/');
                                        names.Append(_cStatusChk[i] != null ? _cStatusChk[i].Text : "");
                                    }
                                    UiLog("SELFTEST status lang=" + lang + " byte=" + _saveData.ReadU8(off)
                                        + " checks=" + StatusCheckedMask() + " text=" + names);
                                }
                                for (int i = 0; i < _cStatusChk.Length; i++)
                                    if (_cStatusChk[i] != null && _cStatusChk[i].Checked) _cStatusChk[i].Checked = false;
                                UiLog("SELFTEST status cleared byte=" + _saveData.ReadU8(off) + " fx=" + _saveData.ReadU16(fxOff)
                                    + "/" + _saveData.ReadU16(fxOff + 2) + "/" + _saveData.ReadU32(fxOff + 4));
                            }
                        }
                    }
                    catch (Exception ex) { UiLog("SELFTEST err " + ex); }
                    Close();
                };
                ts.Start();
            }
#endif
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

            // 界面截图（DEBUG 自检：TOAHEX_SHOT=输出png ][ TOAHEX_SHOT_MS=毫秒）
            {
                string shotTo = Environment.GetEnvironmentVariable("TOAHEX_SHOT");
                if (!string.IsNullOrEmpty(shotTo))
                {
                    int shotMs;
                    if (!int.TryParse(Environment.GetEnvironmentVariable("TOAHEX_SHOT_MS"), out shotMs)) shotMs = 2200;
                    var tShot = new System.Windows.Forms.Timer { Interval = shotMs };
                    tShot.Tick += (sS, eS) =>
                    {
                        tShot.Stop();
                        try
                        {
                            TopMost = true; Activate(); Application.DoEvents();
                            bool full = Environment.GetEnvironmentVariable("TOAHEX_SHOT_FULL") == "1";
                            var rect = full ? System.Windows.Forms.Screen.PrimaryScreen.Bounds : this.Bounds;
                            float dpiScale = 1f;
                            float ovScale;
                            if (float.TryParse(Environment.GetEnvironmentVariable("TOAHEX_SHOT_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ovScale) && ovScale > 0.1f)
                                dpiScale = ovScale;
                            else
                            { try { using (var g0 = CreateGraphics()) dpiScale = g0.DpiX / 96f; } catch { } }
                            if (dpiScale <= 0.1f) dpiScale = 1f;
                            var phys = new Rectangle((int)(rect.X * dpiScale), (int)(rect.Y * dpiScale),
                                (int)(rect.Width * dpiScale), (int)(rect.Height * dpiScale));
                            using (var bmp = new Bitmap(phys.Width, phys.Height))
                            using (var g = Graphics.FromImage(bmp))
                            {
                                // 注意：本进程是 DPI-unaware，CopyFromScreen 的源坐标会被系统再乘缩放系数，
                                // 而 blockRegionSize 按物理像素计——所以源点传逻辑坐标、位图用物理尺寸。
                                g.CopyFromScreen(rect.X, rect.Y, 0, 0, bmp.Size);
                                bmp.Save(shotTo, System.Drawing.Imaging.ImageFormat.Png);
                            }
                            TopMost = false;
                            UiLog("SHOT saved " + shotTo + " " + phys.Width + "x" + phys.Height + " scale=" + dpiScale
                                + " bounds=" + this.Bounds + " client=" + this.ClientSize
                                + " screen=" + System.Windows.Forms.Screen.PrimaryScreen.Bounds);
                            if (Environment.GetEnvironmentVariable("TOAHEX_DIN_DEBUG") == "1" && _dinPointNums[0] != null)
                            {
                                var n0 = _dinPointNums[0];
                                var sb = new System.Text.StringBuilder();
                                sb.Append("DIN LATE num=" + n0.Bounds + " parent=" + n0.Parent?.Bounds + " ctrls:");
                                DumpChildCtl(n0, sb, "num");
                                DumpChildCtl(n0.Parent, sb, "host");
                                UiLog(sb.ToString());
                            }
                        }
                        catch (Exception ex) { UiLog("SHOT err " + ex); }
                        if (Environment.GetEnvironmentVariable("TOAHEX_SHOT_EXIT") == "1") Close();
                    };
                    tShot.Start();
                }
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
            // 自检：改动 1 项后自动触发关闭，验证未保存提示（外部脚本点击 保存/不保存/取消）
            if (Environment.GetEnvironmentVariable("TOAHEX_CLOSE_TEST") == "1")
            {
                var tClose = new System.Windows.Forms.Timer { Interval = 1500 };
                tClose.Tick += (sC, eC) =>
                {
                    tClose.Stop();
                    try
                    {
                        if (_saveData != null && numGald.Value < numGald.Maximum) numGald.Value = numGald.Value + 1;
                        UiLog("CLOSETEST before close dirty=" + (_saveData != null && _saveData.Dirty));
                        Close();
                        UiLog("CLOSETEST after close dirty=" + (_saveData != null && _saveData.Dirty) + " visible=" + Visible);
                    }
                    catch (Exception ex) { UiLog("CLOSETEST err " + ex); }
                };
                tClose.Start();
            }
#endif
            LanguageConfig.LanguageChanged += OnLanguageChanged;
            // 全局捕获滚轮消息：悬停背包"数量"列滚动滚轮直接增减该道具数量
            _itemWheelFilter = new ItemWheelFilter(this);
            Application.AddMessageFilter(_itemWheelFilter);
        }

        /// <summary>
        /// 关闭窗口前若存档有未保存更改：弹出「保存 / 不保存 / 取消」三选一提示。
        /// 保存失败或选择取消则留在主窗口；选择不保存直接关闭（不写盘）。
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_saveData != null
                && e.CloseReason != CloseReason.WindowsShutDown
                && e.CloseReason != CloseReason.TaskManagerClosing)
            {
                // 全局页共享数值编辑器可能还有未提交输入，先提交再判断 Dirty
                if (_gEditingTile != null) CommitGlobalNumberEdit();
                if (_saveData.Dirty && !IsAutomatedCloseNoPrompt())
                {
                    string detail = "";
                    try
                    {
                        string path = _saveData.FilePath ?? "";
                        if (!string.IsNullOrEmpty(path))
                            detail = LangText("文件", "ファイル") + ": " + Path.GetFileName(path);
                    }
                    catch { }
                    var ans = UiMessageBox.ShowSavePrompt(this,
                        LangText("存档已修改但尚未保存。\n关闭前是否保存更改？", "セーブデータに未保存の変更があります。\n閉じる前に保存しますか？"),
                        LangText("未保存的更改", "未保存の変更"),
                        detail,
                        LangText("保存", "保存"),
                        LangText("不保存", "保存しない"),
                        LangText("取消", "キャンセル"));
                    if (ans == DialogResult.Cancel || ans == DialogResult.None)
                    {
                        e.Cancel = true;
                    }
                    else if (ans == DialogResult.Yes)
                    {
                        if (!TrySaveBeforeClose()) e.Cancel = true;
                    }
                    // DialogResult.No：不保存，直接关闭
                }
            }
            base.OnFormClosing(e);
        }

        /// <summary>自动化自检（巡游/自检脚本）收尾关闭时不弹交互提示，避免脚本挂起。</summary>
        private static bool IsAutomatedCloseNoPrompt()
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TOAHEX_SELFTEST"))) return true;
            if (Environment.GetEnvironmentVariable("TOAHEX_TOUR") == "1") return true;
            return false;
        }

        /// <summary>关闭前保存（不弹保存成功框；失败时弹错误并返回 false 取消关闭）。</summary>
        private bool TrySaveBeforeClose()
        {
            if (_saveData == null) return true;
            try
            {
                if (_gEditingTile != null) CommitGlobalNumberEdit();
                _saveData.Save();
                UpdateStatusBar();
                return true;
            }
            catch (Exception ex)
            {
                UiMessageBox.Show(this, string.Format(LangText("保存文件时出错：\n{0}", "保存ファイル時エラー：\n{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxIcon.Error);
                return false;
            }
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
            // ApplyTree 会重译所有 ComboBox 并把 SelectedIndex 先清 -1 再恢复，
            // 期间不得触发任何"写回存档"处理器（难度/领队/队伍槽/状态/商店委托等），也不得置 Dirty。
            bool prevLoading = _loading;
            _loading = true;
            _suppressStatusWrite = true;
            try { Lang.ApplyTree(this); }
            finally { _suppressStatusWrite = false; _loading = prevLoading; }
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
            // 成批刷新（首次开档 / 切换语言）时暂挂重绘，全部数据与文字写完后一次呈现，避免控件逐个刷新造成闪烁
            bool freeze = false;
            if (IsHandleCreated)
            {
                try
                {
                    SuspendLayout();
                    SendMessage(Handle, 0x000B, IntPtr.Zero, IntPtr.Zero); // WM_SETREDRAW = false
                    freeze = true;
                }
                catch { try { ResumeLayout(false); } catch { } }
            }
            try { RefreshAllUICore(); }
            finally
            {
                if (freeze)
                {
                    try
                    {
                        SendMessage(Handle, 0x000B, (IntPtr)1, IntPtr.Zero); // WM_SETREDRAW = true
                        ResumeLayout(true);
                        Invalidate(true);
                        Update();
                    }
                    catch { }
                }
            }
        }

        private void RefreshAllUICore()
        {
            this.Text = LangText("TOAHEX v1.2.1 - Tales of the Abyss Save Editor", "TOAHEX v1.2.1 - Tales of the Abyss Save Editor");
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
            menuToolsConvertPs2.Text = LangText("PS2 ↔ 3DS 存档转换…", "PS2 ↔ 3DS セーブ変換…");
            menuToolsBackupSave.Text = LangText("保存时备份存档（生成 .bak）", "保存時にバックアップ作成（.bak）");
            if (menuToolsCompactResize != null) menuToolsCompactResize.Text = LangText("允许小窗口紧凑布局", "小ウィンドウ表示を許可");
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
            btnAllItemsMax.Text = LangText("所有道具补至上限", "全アイテムを上限まで補充");
            ApplyGradeShopTexts();
            RelocalizeDynamicLists();

            if (_saveData != null)
            {
                try { LoadGlobalData(); } catch { }
                try { LoadCharacterData(); } catch { }   // 内部 RefreshCharFields 重新套用 AD 勾选/术技/称号
                try { BuildItemTable(); ApplyItemFilter(); } catch { }
                try { LoadCookingData(); } catch { }
                try { if (_saveData != null && _saveData.Type == SaveType.ToaXxx) LoadFSChamberData(); } catch { }
                try { LoadGradeShopData(); } catch { }   // 余额标签会被 ApplyTree 复位成占位符，必须重算
                try { LoadDinShopData(); } catch { }
                try { LoadToasysData(); } catch { }
                UpdateStatusBar();   // 切语言后恢复“平台/路径/校验和”状态栏
            }
            RefreshRedesignTexts();
            // 进度页动态文本（当前事件/推断章节/缪能力/发型/支线完成度/记录点）按新语言重建
            try { RefreshStoryJumpTab(); } catch { }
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
                lblInfo.Text = LangText("TOAHEX v1.2.1 · Tales of the Abyss Save Editor\n作者: 云水扶摇|passerby",
                    "TOAHEX v1.2.1 · Tales of the Abyss Save Editor\n作者: 云水扶摇|passerby");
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
            if (_charPortraits != null)
            {
                foreach (var old in _charPortraits) { try { old?.Dispose(); } catch { } }
            }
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
                    try { AdjustToasysButtonWidths(); } catch { }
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
                // 页签从 TOASYS 切回时重新挂载；挂载后补一次翻译（期间可能切过语言，脱离控件树的页签 ApplyTree 扫不到）
                Action<TabPage> reattach = page =>
                {
                    if (page == null || tabControl.TabPages.Contains(page)) return;
                    tabControl.TabPages.Add(page);
                    try { Lang.ApplyTree(page); } catch { }
                };
                reattach(tabGlobal);
                reattach(tabCharacter);
                reattach(tabItems);
                reattach(tabStoryJump);
                reattach(tabGradeShop);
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
                try { LoadDinShopData(); } catch { }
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
                if (_gEditingTile != null) CommitGlobalNumberEdit();   // Ctrl+S 等路径先提交正在编辑的全局数值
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
                if (_gEditingTile != null) CommitGlobalNumberEdit();
                string target = UiFileDialog.SaveAs(this, _saveData.FilePath);
                if (string.IsNullOrEmpty(target)) return;
                _saveData.Save(target);
                ShowSaveSuccess(_saveData.FilePath);
                UpdateStatusBar();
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

        /// <summary>新建初始存档：点击后先选择平台（3DS / PS2），再把对应内嵌初始模板写到用户指定路径并载入。</summary>
        private void menuToolsNewInitial_Click(object sender, EventArgs e)
        {
#if DEBUG
            string forcedTarget = Environment.GetEnvironmentVariable("TOAHEX_NEWINITIAL_TARGET");
#else
            string forcedTarget = null;   // 调试直写路径只在 DEBUG 构建开放
#endif
            bool ps2;
            if (!string.IsNullOrEmpty(forcedTarget))
            {
                // DEBUG 自检：指定目标路径时跳过类型/另存为对话框
                ps2 = string.Equals(Environment.GetEnvironmentVariable("TOAHEX_NEWINITIAL_KIND"), "ps2",
                    StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                bool? kind = ChooseNewSavePlatform(out bool withSys);
                if (kind == null) return;
                ps2 = kind.Value;
                CreateNewInitialSave(ps2, withSys);
                return;
            }
            CreateNewInitialSave(ps2, false);
        }

        /// <summary>新建初始存档的类型选择弹窗（不增加菜单项，点击「新建初始存档…」后弹出；可选同时新建系统存档）。</summary>
        private bool? ChooseNewSavePlatform(out bool withSys)
        {
            bool sysChecked = false;
            withSys = false;
            using (var dlg = new Form())
            {
                dlg.Text = LangText("新建初始存档", "初期セーブを新規作成");
                UiDialogKit.PrepareForm(dlg, 440, 212);
                int w = dlg.ClientSize.Width;

                var lbl = new Label
                {
                    Text = LangText("选择要新建的存档类型", "作成するセーブの種類を選択"),
                    AutoSize = false, Font = Ui.Font(14f, true), ForeColor = Ui.Ink, BackColor = Ui.Paper,
                    TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
                };
                lbl.SetBounds(Ui.S(20), Ui.S(18), w - Ui.S(40), Ui.S(24));
                dlg.Controls.Add(lbl);

                bool? result = null;
                int gap = Ui.S(12);
                int bw = (w - Ui.S(40) - gap) / 2;
                var btn3 = new UiButton
                {
                    Kind = UiButtonKind.Outline, Text = LangText("3DS 初始存档", "3DS 初期セーブ"),
                    Font = Ui.Font(13f, true), BackColor = Ui.Paper
                };
                btn3.SetBounds(Ui.S(20), Ui.S(58), bw, Ui.S(46));
                btn3.Click += (s, args) => { result = false; dlg.DialogResult = DialogResult.OK; };
                dlg.Controls.Add(btn3);

                var btn2 = new UiButton
                {
                    Kind = UiButtonKind.Outline, Text = LangText("PS2 初始存档", "PS2 初期セーブ"),
                    Font = Ui.Font(13f, true), BackColor = Ui.Paper
                };
                btn2.SetBounds(Ui.S(20) + bw + gap, Ui.S(58), bw, Ui.S(46));
                btn2.Click += (s, args) => { result = true; dlg.DialogResult = DialogResult.OK; };
                dlg.Controls.Add(btn2);

                var chkSys = new CheckBox
                {
                    Text = LangText("同时新建系统存档", "システムセーブも同時に作成"),
                    AutoSize = false, Font = Ui.Font(11.5f), ForeColor = Ui.Ink, BackColor = Ui.Paper,
                    Checked = false, UseMnemonic = false
                };
                chkSys.SetBounds(Ui.S(20), Ui.S(116), w - Ui.S(40), Ui.S(24));
                chkSys.CheckedChanged += (s, args) => { sysChecked = chkSys.Checked; };
                dlg.Controls.Add(chkSys);

                var btnCancel = new UiButton
                {
                    Kind = UiButtonKind.Soft, Text = LangText("取消", "キャンセル"),
                    Font = Ui.Font(11.5f, true), BackColor = Ui.Paper, DialogResult = DialogResult.Cancel
                };
                btnCancel.SetBounds(w - Ui.S(20) - Ui.S(92), Ui.S(158), Ui.S(92), Ui.S(32));
                dlg.Controls.Add(btnCancel);

                dlg.AcceptButton = btn3;
                dlg.CancelButton = btnCancel;
                dlg.ShowDialog(this);
                withSys = sysChecked;
                return result;
            }
        }

        /// <summary>根据主存档路径推导同套系统存档路径（3DS: TOASYS/TOASYS；PS2: &lt;区域&gt;_TOASYS）。</summary>
        private static string ResolveNewSysPath(string mainPath, bool ps2)
        {
            string full = Path.GetFullPath(mainPath);
            string parent = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(parent)) return null;
            string parentName = Path.GetFileName(parent);
            if (ps2)
            {
                string mainName = Path.GetFileName(full);
                string prefix = mainName.StartsWith("BASLUS-", StringComparison.OrdinalIgnoreCase)
                    ? "BASLUS-21386" : "BISLPS-25586";
                string sysName = prefix + "_TOASYS";
                if (parentName.StartsWith(prefix + "_TOA_", StringComparison.OrdinalIgnoreCase))
                {
                    // PCSX2 文件夹式记忆卡：.../<prefix>_TOA_000/<main> → 同级 <prefix>_TOASYS/<prefix>_TOASYS
                    string root = Path.GetDirectoryName(parent);
                    if (!string.IsNullOrEmpty(root))
                        return Path.Combine(root, sysName, sysName);
                }
                return Path.Combine(parent, sysName);
            }
            else
            {
                if (parentName.StartsWith("TOA_", StringComparison.OrdinalIgnoreCase) &&
                    !parentName.Equals("TOASYS", StringComparison.OrdinalIgnoreCase))
                {
                    // .../TOA_000/TOA_000 → 同级 TOASYS/TOASYS
                    string root = Path.GetDirectoryName(parent);
                    if (!string.IsNullOrEmpty(root))
                        return Path.Combine(root, "TOASYS", "TOASYS");
                }
                return Path.Combine(parent, "TOASYS", "TOASYS");
            }
        }

        /// <summary>从文件名解析 TOA 槽号（TOA_002 / BISLPS-25586_TOA_002 → 2；无法识别返回 -1）。</summary>
        private static int ParseSaveSlotFromPath(string path)
        {
            try
            {
                string name = Path.GetFileName(Path.GetFullPath(path ?? ""));
                int i = name.LastIndexOf("TOA_", StringComparison.OrdinalIgnoreCase);
                if (i >= 0 && name.Length > i + 4)
                {
                    int slot;
                    if (int.TryParse(name.Substring(i + 4), out slot) && slot >= 0 && slot <= 999) return slot;
                }
            }
            catch { }
            return -1;
        }

        /// <summary>新建初始存档建议路径：不覆盖当前打开的存档；3DS 用 TOA_xxx\TOA_xxx 目录式、PS2 用单文件。</summary>
        private string SuggestNewSavePath(bool ps2)
        {
            string dir = null;
            string root = null;
            if (_saveData != null && !string.IsNullOrEmpty(_saveData.FilePath))
            {
                try
                {
                    string curFull = Path.GetFullPath(_saveData.FilePath);
                    dir = Path.GetDirectoryName(curFull);
                    string dirName = Path.GetFileName(dir ?? "");
                    bool slotFolder = (dirName.StartsWith("TOA_", StringComparison.OrdinalIgnoreCase) && !dirName.Equals("TOASYS", StringComparison.OrdinalIgnoreCase))
                                   || dirName.StartsWith("BISLPS-25586_TOA_", StringComparison.OrdinalIgnoreCase)
                                   || dirName.StartsWith("BASLUS-21386_TOA_", StringComparison.OrdinalIgnoreCase);
                    if (slotFolder) root = Path.GetDirectoryName(dir ?? "");
                }
                catch { }
            }
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrEmpty(root) && Directory.Exists(root)) dir = root;

            for (int slot = 0; slot < 1000; slot++)
            {
                string cand = ps2
                    ? Path.Combine(dir, "BISLPS-25586_TOA_" + slot.ToString("D3"))
                    : Path.Combine(dir, "TOA_" + slot.ToString("D3"), "TOA_" + slot.ToString("D3"));
                if (File.Exists(cand) || Directory.Exists(cand)) continue;
                if (!ps2)
                {
                    // SaveFileDialog 需要 InitialDirectory 存在才能定位到新槽位文件夹
                    try { Directory.CreateDirectory(Path.GetDirectoryName(cand)); } catch { }
                }
                return cand;
            }
            return ps2 ? Path.Combine(dir, "BISLPS-25586_TOA_000") : Path.Combine(dir, "TOA_000", "TOA_000");
        }

        private void CreateNewInitialSave(bool ps2, bool withSys)
        {
            try
            {
                // DEBUG 自检：指定目标路径时跳过另存为对话框，便于自动化验证写入
#if DEBUG
                string target = Environment.GetEnvironmentVariable("TOAHEX_NEWINITIAL_TARGET");
#else
                string target = null;
#endif
                if (!string.IsNullOrEmpty(target))
                {
                    withSys = string.Equals(Environment.GetEnvironmentVariable("TOAHEX_NEWINITIAL_WITHSYS"), "1",
                        StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    string suggested = SuggestNewSavePath(ps2);
                    target = ps2
                        ? UiFileDialog.SaveAs(this, suggested, LangText("新建初始存档（PS2 格式）", "初期セーブを新規作成（PS2 形式）"))
                        : UiFileDialog.SaveAs(this, suggested, LangText("新建初始存档（3DS 格式）", "初期セーブを新規作成（3DS 形式）"));
                }
                if (string.IsNullOrEmpty(target)) return;

                byte[] bytes = ps2 ? Ds3dsToPs2Converter.LoadEmbeddedPs2Template() : Ps2To3dsConverter.LoadEmbeddedTemplate();
                // 头部 0x24 槽号跟随目标文件名（TOA_002/BISLPS-25586_TOA_002 → 2），并重算校验和
                int slot = ParseSaveSlotFromPath(target);
                if (slot >= 0)
                {
                    byte[] slotBytes = BitConverter.GetBytes((uint)slot);
                    Buffer.BlockCopy(slotBytes, 0, bytes, SaveOffsets.HEADER_SLOT_NUMBER, 4);
                    if (ps2) ChecksumHelper.FixPs2ToaChecksum(bytes); else ChecksumHelper.FixToaChecksum(bytes);
                }
                string targetDir = Path.GetDirectoryName(Path.GetFullPath(target));
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);
                File.WriteAllBytes(target, bytes);

                string sysPath = null;
                int sysLen = 0;
                if (withSys)
                {
                    sysPath = ResolveNewSysPath(target, ps2);
                    byte[] sysBytes = ps2 ? Ds3dsToPs2Converter.LoadEmbeddedPs2SysTemplate() : Ps2To3dsConverter.LoadEmbeddedSysTemplate();
                    string sysDir = Path.GetDirectoryName(sysPath);
                    if (!string.IsNullOrEmpty(sysDir)) Directory.CreateDirectory(sysDir);
                    File.WriteAllBytes(sysPath, sysBytes);
                    sysLen = sysBytes.Length;
                }

                LoadSaveFile(target);
                string msg = ps2
                    ? string.Format(LangText("已新建初始存档（PS2 格式）：\n{0}\n（{1:N0} 字节）", "初期セーブを作成しました（PS2 形式）：\n{0}\n（{1:N0} バイト）"),
                        target, bytes.Length)
                    : string.Format(LangText("已新建初始存档（3DS 格式）：\n{0}\n（{1:N0} 字节）", "初期セーブを作成しました（3DS 形式）：\n{0}\n（{1:N0} バイト）"),
                        target, bytes.Length);
                if (!string.IsNullOrEmpty(sysPath))
                    msg += "\n" + string.Format(LangText("系统存档：{0}（{1:N0} 字节）", "システムセーブ：{0}（{1:N0} バイト）"),
                        sysPath, sysLen);
                UiMessageBox.Show(this, msg, LangText("提示", "情報"), MessageBoxIcon.Information);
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
                // 难度读档生效值来自摘要块 0xABF3（0x7D0 会被其覆盖）；两者原生恒等，优先读摘要副本
                try
                {
                    int diffVal = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY_SUMMARY);
                    if (diffVal < 0 || diffVal > 3) diffVal = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY);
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
                        int diff = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY_SUMMARY);
                        if (diff < 0 || diff > 3) diff = _saveData.ReadU8(SaveOffsets.BODY_DIFFICULTY);
                        if (diff < 0 || diff > 3) diff = 0; // 非法值按普通处理
                        cmbDifficulty.SelectedIndex = diff;
                    }
                    catch { cmbDifficulty.SelectedIndex = 0; }
                }

                // 领队：0x7C3 单写即生效（摘要块只覆盖 runtime[0..115]，+1656 超出范围）。
                // 0 等同卢克(1)，界面直接映射到 1，避免显示"(空)"而游戏里实际是卢克。
                if (cmbLeader != null)
                {
                    try
                    {
                        int leader = _saveData.ReadU8(SaveOffsets.BODY_LEADER);
                        if (leader < 1 || leader > 7) leader = 1; // 0=默认卢克；1-7 合法（7=阿修）
                        cmbLeader.SelectedIndex = leader - 1;     // 下拉索引 0..6 ↔ 角色ID 1..7
                    }
                    catch { cmbLeader.SelectedIndex = 0; }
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
            RefreshGradeBalance();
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
            _saveData.WriteScriptVarInt(SaveOffsets.SCRIPT_VAR_LUKE_HAIR, shortHair ? 1u : 0u);   // 补齐 type(0x0200)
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
            // 输入框跟随存档当前余额回填，避免默认 0 导致直接点"写入余额"清空 Grade
            if (numGradeBalance != null) SetNumericSafe(numGradeBalance, _saveData.CasinoGradeDisplay);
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
            if (numGrade != null)
            {
                bool prev = _loading; _loading = true;
                try { SetNumericSafe(numGrade, _saveData.CasinoGradeDisplay); } finally { _loading = prev; }
            }
            try { RefreshGlobalSummary(); } catch { }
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
                _saveData.GradeShopFlags = _saveData.GradeShopFlags & ~0x0FFFFFFFu; // 清 bit0..27（与全选一致，bit28 不触碰）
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
                // 调试菜单「菜协全开放」(ICB 411) 同时发放 世界地图(道具 564)×1 —— 与地图全开配套
                _saveData.AddItemQuantity(564, 1);
                RefreshItemsTab();

                MessageBox.Show(
                    string.Format(LangText("地图已全开（新增 {0}/56 个地名 flag，当前 {1}/56；已补发世界地图 564）。",
                        "マップを全開放しました（新規{0}/56、現在{1}/56；ワールドマップ564付与）。"), set, _saveData.CountMapUnlockFlags()),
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
                // 全部可装备类型（5 武器 / 6 防具 / 7..12 饰品含人偶）各补 1 件；
                // 已装备份数在角色块里、不占背包，这里补的是"未装备库存"。
                int count = 0;
                for (int id = 1; id < ItemEquipMeta.Count; id++)
                {
                    if (!ItemEquipMeta.IsEquipType(id)) continue;
                    int offset = SaveOffsets.BODY_ITEM_ARRAY + id;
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
                MessageBox.Show(string.Format(LangText("已获得 {0} 件装备（各 1 件，存入背包未装备栏）。", "{0}件の装備を獲得しました（各1個、バッグへ）。"), count), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(string.Format(LangText("错误：{0}", "エラー：{0}"), ex.Message), LangText("错误", "エラー"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>可安全发放的道具 ID：有效表内(1..631)、有名、非占位(43-51等)、非关键/剧情(≥561 与罗蕾莱宝珠)。</summary>
        private static bool IsSafeObtainableItemId(int id)
        {
            if (id < 1 || id >= ItemEquipMeta.Count) return false;
            if (id >= 561) return false;
            if (SaveOffsets.BOOK_NO_ENTITY_IDS != null && Array.IndexOf(SaveOffsets.BOOK_NO_ENTITY_IDS, id) >= 0) return false;
            if (id == SaveOffsets.BOOK_STORY_KEEPSAKE_ID) return false;
            var it = ItemDatabase.GetById(id);
            return it != null && !string.IsNullOrEmpty(it.Name);
        }

        private void btnGetAllItems_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;

            try
            {
                int count = 0;
                for (int id = 1; id < ItemEquipMeta.Count; id++)
                {
                    if (!IsSafeObtainableItemId(id)) continue;
                    if (_saveData.ReadItemQty(id) != 0) continue;
                    _saveData.WriteItemQtyClamped(id, 1);
                    count++;
                }
                RefreshItemsTab();
                MessageBox.Show(string.Format(LangText("已获得 {0} 个道具（跳过占位/关键/剧情道具）。", "{0}個のアイテムを獲得しました（ダミー/重要/ストーリーアイテムは除外）。"), count), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                // 用中文类别键筛选（SelectedItem 是本地化显示文本，EN/JP 下匹配不到任何分类）
                string category = SelectedCategoryKey();
                if (string.IsNullOrEmpty(category)) return;
                var items = ItemDatabase.GetByFilterCategory(category);
                int count = 0;
                foreach (var item in items)
                {
                    if (!IsSafeObtainableItemId(item.Id)) continue; // 关键/占位/剧情道具不随分类一键发放
                    if (_saveData.ReadItemQty(item.Id) != 0) continue;
                    _saveData.WriteItemQtyClamped(item.Id, 1);
                    count++;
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
            int leader = cmbLeader.SelectedIndex + 1;   // 下拉索引 0..6 ↔ 角色ID 1..7
            if (leader < 1 || leader > 7) leader = 1;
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

        private void ApplyMaxAllLevelsCore()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            for (int i = 1; i <= 7; i++)
            {
                int baseOff = _saveData.GetCharBaseOffset(i);
                if (baseOff == 0) continue;
                uint packed = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LEVEL_FLAGS);
                packed = (packed & 0xFFFFFF00) | 200;
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LEVEL_FLAGS, packed);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_EXP, 0);
                // 只写"基础值"：HP/TP 基础直接=9999/999；五项能力基础×10=99990（基础9999）；基础幸运120。
                // 总值/装备合计/上限副本/当前值统一交给 RecomputeCharStats 按游戏公式生成，不再伪造装备合计 999/幸运装备120。
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP, 9999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP, 999);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PATK, 99990);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PDEF, 99990); // 谱攻基础×10
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FATK, 99990); // 物防基础×10
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FDEF, 99990);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_AGI, 99990);
                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK, 120);
                EquipService.RecomputeCharStats(_saveData, i);
            }
        }

        private void btnMaxAllLevel_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            ApplyMaxAllLevelsCore();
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
            try { if (_saveData.Type == SaveType.ToaXxx) LoadFSChamberData(); } catch { }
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
            try { LoadCookingData(); } catch { }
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
                // 逐道具按游戏规则钳制到各自上限（flags&0x100→99；flags&0x80 唯一→1；否则=cap 字节，3DS 20/PS2 16）。
                // 跳过占位/关键/剧情道具；不再写死 16 或把唯一道具写成 99。
                int count = 0;
                for (int id = 1; id < ItemEquipMeta.Count; id++)
                {
                    if (!IsSafeObtainableItemId(id)) continue;
                    _saveData.WriteItemQtyClamped(id, 99);
                    count++;
                }

                RefreshItemsTab();
                try { LoadFSChamberData(); } catch { }   // 谱石最大值(=122-125 道具数)同步刷新
                MessageBox.Show(string.Format(
                    LangText("已将 {0} 个道具补至各自上限（可堆叠99 / 装备{1} / 唯一1），关键与占位道具未改动。", "{0}個のアイテムを個別上限まで補充しました（スタック99 / 装備{1} / ユニーク1）。重要・ダミーは未変更。"),
                    count, _saveData.GetItemBagCap()), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            bool prevLoading = _loading;   // 保护外层 _loading（语言切换 ApplyTree 期间嵌套调用不得提前清除）
            _loading = true;
            try
            {
                try { SetNumericSafe(numLevel, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LEVEL) & 0xFF); } catch { numLevel.Value = numLevel.Minimum; }
                _lastCharLevel[idx] = (int)numLevel.Value;
                try { SetNumericSafe(numExp, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_EXP)); } catch { numExp.Value = numExp.Minimum; }
                try { SetNumericSafe(numHP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_HP)); } catch { numHP.Value = numHP.Minimum; }
                try { SetNumericSafe(numTP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TP)); } catch { numTP.Value = numTP.Minimum; }
                try { SetNumericSafe(numMaxHP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY)); } catch { numMaxHP.Value = numMaxHP.Minimum; }
                try { SetNumericSafe(numMaxTP, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY)); } catch { numMaxTP.Value = numMaxTP.Minimum; }

                try { SetNumericSafe(numBasePATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PATK)); } catch { numBasePATK.Value = numBasePATK.Minimum; }
                try { SetNumericSafe(numBasePDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_PDEF)); } catch { numBasePDEF.Value = numBasePDEF.Minimum; }
                try { SetNumericSafe(numBaseFATK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FATK)); } catch { numBaseFATK.Value = numBaseFATK.Minimum; }
                try { SetNumericSafe(numBaseFDEF, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_FDEF)); } catch { numBaseFDEF.Value = numBaseFDEF.Minimum; }
                try { SetNumericSafe(numBaseAGI, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_BASE_AGI)); } catch { numBaseAGI.Value = numBaseAGI.Minimum; }
                try { SetNumericSafe(numBaseLUCK, _saveData.ReadU32(baseOff + SaveOffsets.CHAR_LUCK_TOTAL)); } catch { numBaseLUCK.Value = numBaseLUCK.Minimum; }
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
                    lblTitle.Text = _currentTitleIndex == 0
                        ? LangText("(无)", "(なし)")
                        : TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);
                }
                catch { _currentTitleIndex = 0; lblTitle.Text = LangText("(无)", "(なし)"); }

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
                _loading = prevLoading;
            }
            if (prevLoading) return;   // 语言切换等外层挂起期间不做联动子页切换
            try { SyncCharLinkedPages(idx); } catch { }
            try { RefreshCharacterSummary(); } catch { }
        }

        /// <summary>料理/谱石子页跟随角色页当前选中角色（角色页统一选人，子页不再各自选人）。</summary>
        private void SyncCharLinkedPages(int charIdx)
        {
            if (cmbCookingChar != null && cmbCookingChar.Items.Count > 0)
            {
                int idx = Math.Max(0, Math.Min(cmbCookingChar.Items.Count - 1, charIdx - 1));
                if (cmbCookingChar.SelectedIndex != idx) cmbCookingChar.SelectedIndex = idx;
                else if (_saveData != null && _saveData.Type == SaveType.ToaXxx) LoadCookingMasteryForChar(charIdx);
            }
            if (cmbFSCharSelect != null && cmbFSCharSelect.Items.Count > 0)
            {
                int idx = Math.Max(0, Math.Min(cmbFSCharSelect.Items.Count - 1, charIdx - 1));
                if (cmbFSCharSelect.SelectedIndex != idx) cmbFSCharSelect.SelectedIndex = idx;
                else if (_saveData != null && _saveData.Type == SaveType.ToaXxx) LoadFSChamberData();
            }
        }

        // 装备页五行显示：槽位 0-3=装备（角色块 0x88 起 4×u16），4=响律符（0x94）
        private void UpdateEquipRows(int charIdx, int baseOff)
        {
            if (lblEquip == null) return;
            for (int i = 0; i < 4; i++)
            {
                int id = _saveData.ReadU16(baseOff + SaveOffsets.CHAR_EQUIP_ARRAY + i * 2);
                lblEquip[i].Image = ItemIcons.GetIcon(id);
                lblEquip[i].Text = EquipSelectForm.SlotName(i) + ": " + ResolveEquipName(i, id);
            }
            int kyId = _saveData.ReadKyouritsufu(charIdx);
            lblEquip[4].Image = ItemIcons.GetIcon(kyId);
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

        // 更改按钮：弹出装备选择器（按角色掩码+槽位类型过滤），确定后经 EquipService 统一处理
        // 背包增减（旧 +1 / 新 −1，響律符不扣包只查唯一与背包≥1）并重算派生属性。
        private void btnEquipChange_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = cmbCharSelect.SelectedIndex + 1;
            if (idx < 1 || idx > 7) return;
            int baseOff = _saveData.GetCharBaseOffset(idx);
            if (baseOff == 0) return;

            int slot = (int)((Button)sender).Tag;
            int currentId = EquipService.GetSlotId(_saveData, idx, slot);

            using (var dlg = new EquipSelectForm(idx, slot, currentId, _saveData))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedEquipId >= 0)
                {
                    int newId = dlg.SelectedEquipId;
                    var res = EquipService.ChangeEquipment(_saveData, idx, slot, newId, requireOwned: false);
                    if (res != EquipService.EquipChangeStatus.Ok)
                    {
                        string msg;
                        switch (res)
                        {
                            case EquipService.EquipChangeStatus.CoreInUse:
                                msg = LangText("该响律符已被其他角色佩戴，请先到对应角色处卸下后再装备。", "この響律符は他のキャラが装備中です。先に外してください。");
                                break;
                            case EquipService.EquipChangeStatus.InvalidItem:
                                msg = LangText("该道具不能装备到当前角色的此槽位。", "このアイテムはこのキャラ・スロットに装備できません。");
                                break;
                            case EquipService.EquipChangeStatus.NotInBag:
                                msg = LangText("背包中没有该装备。", "バッグにこの装備はありません。");
                                break;
                            default:
                                msg = LangText("装备修改失败。", "装備の変更に失敗しました。");
                                break;
                        }
                        MessageBox.Show(msg, LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    // 重算已写入总值/装备合计，刷新属性数字框与装备行、背包页
                    RefreshCharFields();
                    try { RefreshItemsTab(); } catch { }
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
                    ApplyLevelGrowth(idx, baseOff, delta);
                    RefreshCharFields(); // 重读以刷新 UI（同时更新 _lastCharLevel）
                    return;
                }
            }
            _lastCharLevel[idx] = (int)numLevel.Value;
        }

        private static long ClampL(long v, long lo, long hi) { return v < lo ? lo : (v > hi ? hi : v); }

        private void ApplyLevelGrowth(int charIdx, int baseOff, int delta)
        {
            int gHP = (int)numGrowHP.Value, gTP = (int)numGrowTP.Value;
            int gAtk = (int)numGrowPATK.Value;     // 物攻+
            int gDef = (int)numGrowPDEF.Value;     // 物防+
            int gSpAtk = (int)numGrowFATK.Value;   // 谱攻+
            int gSpDef = (int)numGrowFDEF.Value;   // 谱防+
            int gAgi = (int)numGrowAGI.Value;
            int gLuk = (int)numGrowLUK.Value;

            long curHp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_HP) + (long)delta * gHP;
            long curTp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TP) + (long)delta * gTP;
            long baseHp = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP) + (long)delta * gHP, 1, 99999);
            long baseTp = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP) + (long)delta * gTP, 1, 99999);
            // 五项基础值以 ×10 存储；成长输入按"实际点数/级"处理，需 ×10。
            // ⚠字段映射：CHAR_PDEF(0x34)=谱攻基础、CHAR_FATK(0x38)=物防基础（历史错名），不要按名字直接配。
            long atk10 = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_PATK) + (long)delta * gAtk * 10, 0, 999900);
            long spAtk10 = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_PDEF) + (long)delta * gSpAtk * 10, 0, 999900);
            long def10 = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_FATK) + (long)delta * gDef * 10, 0, 999900);
            long spDef10 = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_FDEF) + (long)delta * gSpDef * 10, 0, 999900);
            long agi10 = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_AGI) + (long)delta * gAgi * 10, 0, 999900);
            long luck = ClampL(_saveData.ReadU32(baseOff + SaveOffsets.CHAR_LUCK) + (long)delta * gLuk, 0, 120);

            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXHP, (uint)baseHp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_MAXTP, (uint)baseTp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PATK, (uint)atk10);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_PDEF, (uint)spAtk10);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FATK, (uint)def10);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_FDEF, (uint)spDef10);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_AGI, (uint)agi10);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_LUCK, (uint)luck);

            EquipService.RecomputeCharStats(_saveData, charIdx);

            uint totalHp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY);
            uint totalTp = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY);
            curHp = ClampL(curHp, 0, totalHp);
            curTp = ClampL(curTp, 0, totalTp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, (uint)curHp);
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, (uint)curTp);
        }

        private void numExp_ValueChanged(object sender, EventArgs e) { if (_loading || _saveData == null) return; int idx = cmbCharSelect.SelectedIndex + 1; if (idx < 1 || idx > 7) return; int baseOff = _saveData.GetCharBaseOffset(idx); _saveData.WriteU32(baseOff + SaveOffsets.CHAR_EXP, (uint)numExp.Value); }
        private void numHP_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (!TryGetCharContext(out int idx, out int baseOff)) return;
            uint max = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXHP_COPY);
            long v = Math.Min((long)numHP.Value, (long)max);
            if (v < 0) v = 0;
            if ((long)numHP.Value != v) { _loading = true; try { SetNumericSafe(numHP, (uint)v); } finally { _loading = false; } }
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_HP, (uint)v);
        }
        private void numTP_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (!TryGetCharContext(out int idx, out int baseOff)) return;
            uint max = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_MAXTP_COPY);
            long v = Math.Min((long)numTP.Value, (long)max);
            if (v < 0) v = 0;
            if ((long)numTP.Value != v) { _loading = true; try { SetNumericSafe(numTP, (uint)v); } finally { _loading = false; } }
            _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TP, (uint)v);
        }
        // 最大HP/最大TP 输入框显示的是"合计上限"（0x68/0x6C）；按游戏公式反解基础值(0x28/0x2C)后整组重算。
        private void numMaxHP_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (!TryGetCharContext(out int idx, out _)) return;
            EquipService.SetMaxHpTarget(_saveData, idx, (long)numMaxHP.Value);
            RefreshStatFieldsAfterFormulaEdit(idx);
        }
        private void numMaxTP_ValueChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null) return;
            if (!TryGetCharContext(out int idx, out _)) return;
            EquipService.SetMaxTpTarget(_saveData, idx, (long)numMaxTP.Value);
            RefreshStatFieldsAfterFormulaEdit(idx);
        }

        /// <summary>属性公式类编辑（最大HP/TP、战斗属性合计）写完存档后，重读六个数值框与左卡摘要，避免控件值/总值不同步。</summary>
        private void RefreshStatFieldsAfterFormulaEdit(int idx)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int b = _saveData.GetCharBaseOffset(idx);
            if (b == 0) return;
            bool prev = _loading;
            _loading = true;
            try
            {
                SetNumericSafe(numHP, _saveData.ReadU32(b + SaveOffsets.CHAR_HP));
                SetNumericSafe(numTP, _saveData.ReadU32(b + SaveOffsets.CHAR_TP));
                SetNumericSafe(numMaxHP, _saveData.ReadU32(b + SaveOffsets.CHAR_MAXHP_COPY));
                SetNumericSafe(numMaxTP, _saveData.ReadU32(b + SaveOffsets.CHAR_MAXTP_COPY));
                SetNumericSafe(numBasePATK, _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK));
                SetNumericSafe(numBasePDEF, _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF));
                SetNumericSafe(numBaseFATK, _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK));
                SetNumericSafe(numBaseFDEF, _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FDEF));
                SetNumericSafe(numBaseAGI, _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_AGI));
                SetNumericSafe(numBaseLUCK, _saveData.ReadU32(b + SaveOffsets.CHAR_LUCK_TOTAL));
            }
            finally { _loading = prev; }
            try { RefreshCharacterSummary(); } catch { }
        }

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
        /// 「战斗属性」面板（以及能力雷达）输入的是**合计值**（物攻/物防/谱攻/谱防/敏捷/幸运，与游戏状态画面一致）。
        /// 写入时按游戏公式反解基础值：总值 = 基础/10 + 装备合计 + 响律符成长加成（谱攻/谱防再乘装备百分比；幸运上限120），
        /// 再整组重算总值/合计，避免旧实现把"总值字段当基础写、把基础×10字段当总值写"造成存档字段互换损坏。
        /// 旧实现位置错位：numBasePATK 显示的是 0x70 总值，却写到 0x70 并把算出的"总值"写进 0x30（基础×10），
        /// 用户拖动雷达/改战斗属性后 0x70..0x80 归零、0x30..0x40 变成巨大数——即本次问题的根因。
        /// </summary>
        private void ApplyCombatStatEdit(NumericUpDown num, int statIndex)
        {
            if (_loading || _saveData == null) return;
            if (!TryGetCharContext(out int idx, out _)) return;
            EquipService.SetStatTotalTarget(_saveData, idx, statIndex, (long)num.Value);
            RefreshStatFieldsAfterFormulaEdit(idx);
        }

        private void numBasePATK_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBasePATK, EquipService.StatAtk); }
        private void numBasePDEF_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBasePDEF, EquipService.StatDef); }
        private void numBaseFATK_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBaseFATK, EquipService.StatSpAtk); }
        private void numBaseFDEF_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBaseFDEF, EquipService.StatSpDef); }
        private void numBaseAGI_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBaseAGI, EquipService.StatAgi); }
        private void numBaseLUCK_ValueChanged(object sender, EventArgs e) { ApplyCombatStatEdit(numBaseLUCK, EquipService.StatLuck); }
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
                if (charIdx < 1 || charIdx > 7 || slot < 0 || slot >= SaveOffsets.CHAR_ARTE_COUNT) return;
                using (var dlg = new ArteSelectForm(charIdx, _arteIds != null ? _arteIds[slot] : 0))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedArteId >= 0)
                    {
                        _arteIds[slot] = (ushort)dlg.SelectedArteId;
                        // 写入角色块快捷术技槽 0xA4+slot*2（之前只改内存/标签，保存后丢失）
                        if (_saveData != null && _saveData.Type == SaveType.ToaXxx)
                        {
                            int baseOff = _saveData.GetCharBaseOffset(charIdx);
                            if (baseOff != 0)
                            {
                                _saveData.WriteU16(baseOff + SaveOffsets.CHAR_ARTE_ARRAY + slot * 2, _arteIds[slot]);
                                _saveData.FixChecksum();
                            }
                        }
                        string arteName = ArteDatabase.GetName(_arteIds[slot]);
                        string prefix = LangText("快捷", "ショートカット");
                        string empty = LangText("(空)", "(空)");
                        lblArte[slot].Text = string.Format("{0}{1}: {2}", prefix, slot + 1, _arteIds[slot] == 0 ? empty : arteName);
                        try { RefreshCharacterSummary(); } catch { }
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

                using (var dlg = new TitleSelectForm(idx, (int)_currentTitleIndex))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedTitleIndex >= 0)
                    {
                        // 对话框返回存档索引：0=无称号，1..N=称号槽（与 CHAR_TITLE_INDEX 同位）
                        _currentTitleIndex = (uint)dlg.SelectedTitleIndex;
                        lblTitle.Text = _currentTitleIndex == 0
                            ? LangText("(无)", "(なし)")
                            : TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);

                        if (_saveData != null && _saveData.Type == SaveType.ToaXxx)
                        {
                            int baseOff = _saveData.GetCharBaseOffset(idx);
                            _saveData.WriteU8(baseOff + SaveOffsets.CHAR_TITLE_INDEX, (byte)_currentTitleIndex);

                            if (_currentTitleIndex > 0)
                            {
                                uint obtainedFlags = _saveData.ReadU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS);
                                obtainedFlags |= (1u << (int)_currentTitleIndex);
                                _saveData.WriteU32(baseOff + SaveOffsets.CHAR_TITLE_FLAGS, obtainedFlags);

                                int listIdx = (int)_currentTitleIndex - 1;
                                if (clbTitles != null && listIdx >= 0 && listIdx < clbTitles.Items.Count)
                                {
                                    clbTitles.SetItemChecked(listIdx, true);
                                    string name = TitleDatabase.GetTitleNameCn(idx, (int)_currentTitleIndex);
                                    clbTitles.Items[listIdx] = string.Format("{0}: {1}", listIdx + 1, name);
                                }
                            }
                            // 清除当前称号：只把 CHAR_TITLE_INDEX 写 0，不动已获得位图/勾选集
                        }
                        try { RefreshCharacterSummary(); } catch { }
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
            // 谱石上限是全局值（= 谱石道具持有数 122-125），与"所有道具全满"写同一批字节。
            // 上限 99（SaveData 再兜底夹取），并刷新背包表避免随后“保存当前背包”回写旧值。
            var num = (NumericUpDown)sender;
            int v = (int)num.Value;
            if (v > 99) v = 99;
            if (v != (int)num.Value) { _loading = true; try { num.Value = v; } finally { _loading = false; } }
            _saveData.WriteFSStoneMax((int)num.Tag, (byte)v);
            RefreshItemsTab();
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
        // 背包表列名固定用内部名（与语言无关），仅表头 HeaderText 本地化：
        // 避免切语言时旧表列名与新语言 RowFilter 不匹配（RowFilter 异常/分类下拉被清空）。
        private const string ItemColName = "Name";
        private const string ItemColQty = "Qty";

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
            _itemTable.Columns.Add("Icon", typeof(Image));
            _itemTable.Columns.Add("ID", typeof(int));
            _itemTable.Columns.Add("Hex", typeof(string));
            _itemTable.Columns.Add(ItemColName, typeof(string));
            _itemTable.Columns.Add(ItemColQty, typeof(int));

            byte[] quantities = _saveData.GetItemQuantities();

            for (int i = 0; i < SaveOffsets.BODY_ITEM_COUNT; i++)
            {
                var item = ItemDatabase.GetById(i);
                // 隐藏只有ID没有具体名称的道具（ID 0/631 空名及 632-639 数据库未定义）
                if (item == null || string.IsNullOrEmpty(item.Name)) continue;
                string name = item.Name;
                int qty = quantities[i];
                _itemTable.Rows.Add(ItemIcons.GetIcon(i), i, $"0x{i:X3}", name, qty);
            }

            // 图标列是 Image 类型，若交给 AutoGenerateColumns 会生成文本列（显示 System.Drawing.Bitmap），
            // 因此关闭自动生成、手工构建列（图标列必须是 DataGridViewImageColumn）
            dgvItems.AutoGenerateColumns = false;
            dgvItems.DataSource = null;
            dgvItems.Columns.Clear();
            dgvItems.Columns.Add(ItemIcons.CreateIconColumn());
            dgvItems.Columns.Add(ItemTextColumn("ID", "ID", 50, true));
            dgvItems.Columns.Add(ItemTextColumn("Hex", "Hex", 60, true));
            dgvItems.Columns.Add(ItemTextColumn(ItemColName, LangText("名称", "名称"), 200, true));
            dgvItems.Columns.Add(ItemTextColumn(ItemColQty, LangText("数量", "数量"), 60, false));
            dgvItems.DataSource = _itemTable;
        }

        private static DataGridViewTextBoxColumn ItemTextColumn(string colName, string headerText, int width, bool readOnly)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = colName,
                DataPropertyName = colName,
                HeaderText = headerText,
                Width = Ui.S(width),
                ReadOnly = readOnly,
                SortMode = DataGridViewColumnSortMode.Automatic,
            };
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
            UpdateCategoryButtonState();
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

        /// <summary>类别=「全部」时「补齐本类缺失」与「补齐缺失道具」完全等价，禁用前者避免重复操作。</summary>
        private void UpdateCategoryButtonState()
        {
            if (btnGetCategoryItems == null) return;
            try { btnGetCategoryItems.Enabled = SelectedCategoryKey() != "全部"; } catch { }
        }

        private void ApplyItemFilter()
        {
            UpdateCategoryButtonState();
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
                // DataView LIKE 特殊字符转义：单引号、[、%、_（否则输入 [ 直接抛异常 / 通配符误匹配）
                string like = search.Replace("'", "''").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
                string cond = $"{ItemColName} LIKE '%{like}%'";
                int id;
                if (int.TryParse(search, out id))
                    cond += $" OR ID = {id}";
                conds.Add($"({cond})");
            }

            try { _itemTable.DefaultView.RowFilter = string.Join(" AND ", conds); }
            catch { _itemTable.DefaultView.RowFilter = ""; }
        }

        private void dgvItems_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (_loading || _saveData == null || _itemTable == null) return;
            if (e.RowIndex < 0) return;
            try
            {
                // 必须通过 DataBoundItem 取实际数据行：
                // e.RowIndex 是筛选/排序后视图的行号，直接索引 _itemTable.Rows 会写错道具
                DataRowView drv = dgvItems.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (drv == null) return;
                DataRow row = drv.Row;
                int id = (int)row["ID"];
                int qty = Convert.ToInt32(row[ItemColQty]);
                if (qty < 0) qty = 0;
                if (qty > 99) qty = 99;
                int actual = _saveData.WriteItemQtyClamped(id, qty);
                if (actual != qty)
                {
                    // 超过该道具实际上限（装备 cap 字节 / 唯一1 / 可叠99）：回显生效值
                    bool prev = _loading;
                    _loading = true;
                    try { row[ItemColQty] = actual; }
                    finally { _loading = prev; }
                }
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
            if (!dgvItems.Columns.Contains(ItemColQty)) return;
            if (e.ColumnIndex != dgvItems.Columns[ItemColQty].Index) return;
            int maxQty = 99;
            if (_saveData != null && _saveData.Type == SaveType.ToaXxx && e.RowIndex >= 0)
            {
                try
                {
                    DataRowView drv = dgvItems.Rows[e.RowIndex].DataBoundItem as DataRowView;
                    if (drv != null)
                    {
                        int rowId = (int)drv.Row["ID"];
                        maxQty = ItemEquipMeta.ClampBagQty(rowId, 99, _saveData.GetItemBagCap());
                    }
                }
                catch { }
            }
            if (!int.TryParse(e.FormattedValue.ToString(), out int val) || val < 0 || val > maxQty)
            {
                e.Cancel = true;
                MessageBox.Show(string.Format(LangText("数量必须在 0~{0} 之间（该道具上限）。", "数量は 0～{0} の間で入力してください（そのアイテムの上限）。"), maxQty), LangText("输入错误", "入力エラー"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnSaveBagState_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx || _itemTable == null) return;

            try
            {
                int applied = 0;
                foreach (DataRow row in _itemTable.Rows)
                {
                    int id = (int)row["ID"];
                    int qty = Convert.ToInt32(row[ItemColQty]);
                    if (qty < 0) qty = 0;
                    if (qty > 99) qty = 99;
                    int actual = _saveData.WriteItemQtyClamped(id, qty);
                    if (actual != qty)
                    {
                        bool prev = _loading;
                        _loading = true;
                        try { row[ItemColQty] = actual; }
                        finally { _loading = prev; }
                    }
                    applied++;
                }
                MessageBox.Show(string.Format(LangText("已应用当前背包修改（{0} 项道具）——还需点「保存存档」或 Ctrl+S 写入文件。", "バッグ変更を適用しました（{0}アイテム）。「セーブ」または Ctrl+S でファイルに保存してください。"), applied), LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Information);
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

            if (!dgvItems.Columns.Contains(ItemColQty)) return false;

            // WM_MOUSEWHEEL：lParam 为鼠标屏幕坐标（需转客户区再 HitTest），wParam 高16位为滚轮增量
            long lp = m.LParam.ToInt64();
            var screenPt = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
            if (!dgvItems.RectangleToScreen(dgvItems.ClientRectangle).Contains(screenPt)) return false;

            Point clientPt = dgvItems.PointToClient(screenPt);
            DataGridView.HitTestInfo hit = dgvItems.HitTest(clientPt.X, clientPt.Y);
            if (hit.Type != DataGridViewHitTestType.Cell) return false;
            if (hit.ColumnIndex != dgvItems.Columns[ItemColQty].Index) return false;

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
                int rollId = Convert.ToInt32(row["ID"]);
                int qty = Convert.ToInt32(row[ItemColQty]);
                qty += delta > 0 ? step : -step;
                if (qty < 0) qty = 0;
                // 直接写存档并回显生效值：改 DataTable 不会触发 DataGridView.CellValueChanged
                int actual = _saveData.WriteItemQtyClamped(rollId, qty);
                bool prev = _loading;
                _loading = true;
                try { row[ItemColQty] = actual; }
                finally { _loading = prev; }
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
        // 勾选时若原值为 0 则写 1（保留已有更高值）；取消勾选会把累计次数清零，必须二次确认（防误点丢历史次数）。
        private bool _suppressSoundTestWrite;

        private void chkSoundTest_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _suppressSoundTestWrite || _saveData == null) return;
            uint cur = _saveData.ReadU32(SaveOffsets.TOASYS_CLEAR_COUNT);
            if (chkSoundTest.Checked)
            {
                if (cur == 0)
                {
                    _saveData.WriteU32(SaveOffsets.TOASYS_CLEAR_COUNT, 1);
                    SetNumericSafe(numToasysClearCount, 1);
                }
                return;
            }
            if (cur == 0) return;
            var ans = MessageBox.Show(this,
                string.Format(LangText("取消勾选会把「累计通关次数（系统）」从 {0} 清为 0，且无法撤销。\n\n如果只是想让菜单重新锁定，可以保留勾选；要精确调整次数请直接改右侧「累计通关次数（系统）」数值。\n\n确定要清零吗？", "チェックを外すと「累計クリア回数（システム）」が {0} から 0 になり、元に戻せません。\n\nメニューを再ロックしたいだけならチェックを残し、回数を変える場合は右の「累計クリア回数（システム）」を直接編集してください。\n\n0 にしてもよろしいですか？"), cur),
                LangText("确认清零", "リセット確認"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (ans != DialogResult.Yes)
            {
                _suppressSoundTestWrite = true;
                try { chkSoundTest.Checked = true; }
                finally { _suppressSoundTestWrite = false; }
                return;
            }
            _saveData.WriteU32(SaveOffsets.TOASYS_CLEAR_COUNT, 0);
            SetNumericSafe(numToasysClearCount, 0);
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
                try { PopulateRecordList(); } catch { }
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
            try { PopulateRecordList(); } catch { }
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
            // 新档/早期档 var149..151 的 type=0x0000（未初始化），必须走带 type(0x0200) 补齐的写入接口
            _saveData.WriteScriptVarInt(149 + i, (uint)v);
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
            // 注意：系统档(TOASYS)缓冲区远小于主档，不能在 hasSave=false 时读取脚本变量偏移
            int fire = hasSave ? GetAbilityValue(0) : 0;  // var149 火焰等级
            int bump = hasSave ? GetAbilityValue(1) : 0;  // var150 撞击
            int fly = hasSave ? GetAbilityValue(2) : 0;   // var151 飞天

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
                else if (i == 1)  // 缪火焰等级看 var149（0=未习得 / 1=一级 / 2=二级）
                {
                    st = fire <= 0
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

            string state = LangText(ABILITY_LEVEL_NAMES_CN[nlv], ABILITY_LEVEL_NAMES_JP[nlv]);
            statusLabel.Text = string.Format(LangText("缪能力：{0}", "ミュウ能力：{0}"), state);
        }

        /// <summary>支线完成状态：按任务级完成位统计（complete_flags 非空的任务中，已完成数；完成位来自分支 CLEAR）。</summary>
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
                    if (!SideEntryTracked(ent)) continue;
                    tracked++;
                    if (SideEntryDone(ent)) done++;
                }
            }
            lblSideDoneStatus.Text = string.Format(
                LangText("支线任务完成情况：{0} / {1} 个已达成（按独立完成 flag 判定；其余任务无独立完成标志）",
                    "サブクエスト完了：{0} / {1}（個別完了フラグ判定）"),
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

            // quest_name -> 该任务全部步骤条目（含无完成位的步骤，分母取 n/m 的 m，不能缩水）
            var questSteps = new Dictionary<string, List<SideQuestJumpDatabase.SideEntry>>();
            var questTotals = new Dictionary<string, int>();
            foreach (int pg in SideQuestJumpDatabase.GetPages())
            {
                var entries = SideQuestJumpDatabase.GetEntries(pg);
                if (entries == null) continue;
                foreach (var ent in entries)
                {
                    if (ent.quest_total <= 1) continue;
                    if (!questSteps.ContainsKey(ent.quest_name))
                    {
                        questSteps[ent.quest_name] = new List<SideQuestJumpDatabase.SideEntry>();
                        questTotals[ent.quest_name] = ent.quest_total;
                    }
                    questSteps[ent.quest_name].Add(ent);
                    if (ent.quest_total > questTotals[ent.quest_name]) questTotals[ent.quest_name] = ent.quest_total;
                }
            }

            foreach (var kv in questSteps.OrderBy(k => k.Key))
            {
                int total = Math.Max(questTotals[kv.Key], kv.Value.Count);
                if (total == 0) continue;
                int done = 0;
                if (hasSave)
                    foreach (var ent in kv.Value)
                        if (SideEntryTracked(ent) && SideEntryDone(ent)) done++;
                string bar = done >= total ? "✔" : (done > 0 ? "◐" : "✘");
                lstQuestSummary.Items.Add(string.Format("{0} {1}{2}", bar, Lang.TContent(kv.Key),
                    Lang.TFormat("（{0}/{1}）", done, total)));
            }
        }

        /// <summary>批量设置/清除所有支线任务的完成位（分支 CLEAR 里的完成判据 flag）。</summary>
        private void SetAllSideComplete(bool set)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            foreach (int pg in SideQuestJumpDatabase.GetPages())
            {
                var entries = SideQuestJumpDatabase.GetEntries(pg);
                if (entries == null) continue;
                foreach (var ent in entries)
                    foreach (int f in SideCompleteFlags(ent))
                        SetStoryFlag(f, set);
            }
            _saveData.FixChecksum();
            try { RefreshSideDoneStatus(); } catch { }   // 立即刷新计数/列表，避免看起来没生效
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

            bool hasJumpData = _selectedJumpEntry.map_id >= 1 && _selectedJumpEntry.map_id < 650;
            bool isSceneEvent = _selectedJumpEntry.map_id >= 8000;
            bool eventOnly = _selectedJumpEntry.map_id == 0 && _selectedJumpEntry.event_id != 0;
            btnStoryJump.Enabled = hasJumpData;
            btnStoryJumpNoEvent.Enabled = hasJumpData;

            if (!hasJumpData)
            {
                if (isSceneEvent)
                {
                    lblStoryTargetInfo.Text = _selectedJumpEntry.DisplayName + "\n\n" +
                        LangText("（场景事件，需运行时触发，无法用存档跳转）", "（シーンイベント、ランタイム専用）");
                }
                else if (eventOnly)
                {
                    lblStoryTargetInfo.Text = _selectedJumpEntry.DisplayName + "\n\n" +
                        LangText("（仅事件，无地图跳转数据）", "（イベントのみ、マップジャンプなし）");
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
                coordText) + DescribeJumpEffects(_selectedJumpEntry.extras);
        }

        private void btnStoryJump_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedJumpEntry == null) return;

            ExecuteStoryJump(_selectedJumpEntry.map_id, _selectedJumpEntry.event_id, true,
                _selectedJumpEntry.x, _selectedJumpEntry.y, _selectedJumpEntry.z, _selectedJumpEntry.angle,
                _selectedJumpEntry.set_flags, _selectedJumpEntry.clear_flags, _selectedJumpEntry.extras);
        }

        private void btnStoryJumpNoEvent_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedJumpEntry == null) return;

            // 仅跳地图：不触发事件，也不套用该分支的 SET/CLEAR flag 与附加副作用（只改地图/坐标/头部信息并清事件ID）
            ExecuteStoryJump(_selectedJumpEntry.map_id, 0, false,
                _selectedJumpEntry.x, _selectedJumpEntry.y, _selectedJumpEntry.z, _selectedJumpEntry.angle,
                null, null, null);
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
            System.Collections.Generic.List<int> setFlags, System.Collections.Generic.List<int> clearFlags,
            JumpEffects extras = null)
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
                    // 写头部地名必须用中文原始键（不受界面语言影响；写盘编码按平台处理）
                    string mapDispName = StoryJumpDatabase.GetMapNameRaw(mapId);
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

                // 写事件ID：写事件=触发对应剧情脚本；"仅跳地图"显式写 0（不触发事件，等价于自定义页事件填 0）
                _saveData.WriteU32(SaveOffsets.BODY_EVENT_ID, writeEvent ? eventId : 0u);

                // 写剧情 flag（SET_FLAG/CLEAR_FLAG，关键：部分分支依赖 flag 区分支线/状态）
                // flag N 存储在 file FLAG_BITMAP(0x218) + N/8 的 bit(N%8)
                if (setFlags != null)
                    foreach (int f in setFlags) SetStoryFlag(f, true);
                if (clearFlags != null)
                    foreach (int f in clearFlags) SetStoryFlag(f, false);

                // 写附加副作用（道具/Gald/脚本变量/队伍/称号/料理/日记），与 XX0_EVENT 调试分支 Inst 一致
                if (extras != null) ApplyJumpExtras(extras);

                // 重算双校验和（PS2/3DS 按平台分发）
                _saveData.FixChecksum();

                _loading = false;
                // 跳跃可能附带道具/队伍/称号/料理/变量等副作用，整页数据统一重载
                try { RefreshAllUI(); } catch { }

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

        /// <summary>应用跳跃分支附加副作用（对应 XX0_EVENT 调试分支 Inst：ADD_ITEM/ADD_GALD/变量/队伍/称号/料理/日记）。</summary>
        private int ApplyJumpExtras(JumpEffects extras)
        {
            if (extras == null || _saveData == null) return 0;
            int n = 0;
            if (extras.items != null)
                foreach (var it in extras.items)
                    if (it != null && it.id > 0 && it.qty > 0) { _saveData.AddItemQuantity(it.id, it.qty); n++; }
            if (extras.gald != 0) { _saveData.AddGald(extras.gald); n++; }
            if (extras.vars != null)
                foreach (var v in extras.vars)
                    if (v != null && v.index >= 0) { _saveData.WriteScriptVarInt(v.index, v.value); n++; }
            if (extras.party_add != null)
                foreach (int c in extras.party_add) { _saveData.AddPartyMember(c); n++; }
            if (extras.party_remove != null)
                foreach (int c in extras.party_remove) { _saveData.RemovePartyMember(c); n++; }
            if (extras.fill_party) { _saveData.FillParty(); n++; }
            if (extras.titles != null)
                foreach (var t in extras.titles)
                {
                    if (t == null) continue;
                    if (t.op == "add") _saveData.SetCharTitleObtained(t.charId, t.titleIdx, true);
                    else if (t.op == "remove") _saveData.SetCharTitleObtained(t.charId, t.titleIdx, false);
                    else if (t.op == "set")
                    {
                        _saveData.SetCharTitleObtained(t.charId, t.titleIdx, true);
                        _saveData.SetCharCurrentTitle(t.charId, t.titleIdx);
                    }
                    n++;
                }
            if (extras.cook != null)
                foreach (var ck in extras.cook)
                {
                    if (ck == null) continue;
                    if (ck.op == "set") _saveData.SetCookBit(ck.a, true);
                    else if (ck.op == "clr") _saveData.SetCookBit(ck.a, false);
                    else if (ck.op == "mastery") _saveData.SetCookingMasteryLevel(ck.a, ck.b, ck.c);
                    n++;
                }
            if (extras.diary != null)
                foreach (var d in extras.diary)
                    if (d != null) { _saveData.SetDiaryEntry(d.index, d.value); n++; }
            return n;
        }

        /// <summary>把附加副作用格式化为详情文本的追加行（无副作用时返回空串）。</summary>
        private string DescribeJumpEffects(JumpEffects eff)
        {
            if (eff == null || !eff.HasAny) return "";
            var sb = new System.Text.StringBuilder();
            if (eff.items != null && eff.items.Count > 0)
            {
                var parts = new List<string>();
                foreach (var it in eff.items)
                {
                    string nm = null;
                    ItemData idata;
                    if (ItemDatabase.Items != null && ItemDatabase.Items.TryGetValue(it.id, out idata) && !string.IsNullOrEmpty(idata.Name))
                        nm = idata.Name;
                    parts.Add(string.Format("{0}{1}×{2}", it.id, string.IsNullOrEmpty(nm) ? "" : " " + nm, it.qty));
                }
                sb.Append("\n").Append(LangText("道具：", "アイテム：")).Append(string.Join(", ", parts));
            }
            if (eff.gald != 0)
                sb.Append("\n").Append(LangText("Gald：", "ガルド：")).Append(eff.gald > 0 ? "+" : "").Append(eff.gald);
            if (eff.vars != null && eff.vars.Count > 0)
            {
                var parts = new List<string>();
                foreach (var v in eff.vars) parts.Add(string.Format("var{0}={1}", v.index, v.value));
                sb.Append("\n").Append(LangText("变量：", "変数：")).Append(string.Join(", ", parts));
            }
            if (eff.party_add != null && eff.party_add.Count > 0)
                sb.Append("\n").Append(LangText("加入队员：", "パーティ加入：")).Append(string.Join(",", eff.party_add));
            if (eff.party_remove != null && eff.party_remove.Count > 0)
                sb.Append("\n").Append(LangText("移除队员：", "パーティ離脱：")).Append(string.Join(",", eff.party_remove));
            if (eff.fill_party)
                sb.Append("\n").Append(LangText("队伍补满 1~6 人", "パーティを1~6人に補完"));
            if (eff.titles != null && eff.titles.Count > 0)
            {
                var parts = new List<string>();
                foreach (var t in eff.titles) parts.Add(string.Format("{0} {1}/{2}", t.op, t.charId, t.titleIdx));
                sb.Append("\n").Append(LangText("称号：", "称号：")).Append(string.Join(", ", parts));
            }
            if (eff.cook != null && eff.cook.Count > 0)
            {
                var parts = new List<string>();
                foreach (var ck in eff.cook)
                    parts.Add(ck.op == "mastery" ? string.Format("mastery({0},{1},{2})", ck.a, ck.b, ck.c) : string.Format("{0}({1})", ck.op, ck.a));
                sb.Append("\n").Append(LangText("料理：", "料理：")).Append(string.Join(", ", parts));
            }
            if (eff.diary != null && eff.diary.Count > 0)
            {
                var parts = new List<string>();
                foreach (var d in eff.diary) parts.Add(string.Format("{0}={1}", d.index, d.value));
                sb.Append("\n").Append(LangText("日记：", "日記：")).Append(string.Join(", ", parts));
            }
            if (eff.extra_ops != null && eff.extra_ops.Count > 0)
                sb.Append("\n").Append(LangText("其他命令：", "その他：")).Append(string.Join(", ", eff.extra_ops));
            return sb.ToString();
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

        /// <summary>不可作为"任务已完成"判据的公共/系统/剧情 flag：
        /// 1000/1001/1002/1003/1028/1504 = 初始常置或主线剧情进度；
        /// 2005/2007/2009/2013/2014/2032/2033 = 发型/教程/NG+/掉落率等系统开关；
        /// 1914/1915 = 初始存档常置系统位。
        /// 这些位图被置位不代表对应支线完成，误用会把初始档/新周目档大量误判完成；
        /// 生成 SideQuestJumpDatabase 时已剔除，这里在运行期再兜底过滤一次。</summary>
        private static readonly HashSet<int> SideSystemFlags = new HashSet<int>
        {
            1000, 1001, 1002, 1003, 1028, 1504,
            2005, 2007, 2009, 2013, 2014, 2032, 2033,
            1914, 1915
        };

        /// <summary>条目的完成判据 flag 列表（来自分支 CLEAR：事件完成时由游戏置位，重放前由调试分支清除；
        /// 任一置位=已完成）。剔除公共/系统 flag 兜底；旧数据库无 complete_flags 时回退 complete_flag。</summary>
        private static List<int> SideCompleteFlags(SideQuestJumpDatabase.SideEntry ent)
        {
            var list = new List<int>();
            if (ent == null) return list;
            if (ent.complete_flags != null && ent.complete_flags.Count > 0)
            {
                foreach (int f in ent.complete_flags)
                    if (f > 0 && !SideSystemFlags.Contains(f)) list.Add(f);
                if (list.Count > 0) return list;
            }
            if (ent.complete_flag > 0 && !SideSystemFlags.Contains(ent.complete_flag)) list.Add(ent.complete_flag);
            return list;
        }

        /// <summary>任务是否具备完成判据（无独立完成位的任务只显示"—"）。
        /// 注意：完成位取自分支 CLEAR 而非 SET —— 分支 SET 是"让事件能触发的前置状态"，
        /// 旧版误把 SET 当完成位导致完成状态/切换完全相反。</summary>
        private static bool SideEntryTracked(SideQuestJumpDatabase.SideEntry ent)
        {
            return SideCompleteFlags(ent).Count > 0;
        }

        /// <summary>任务完成判定：完成判据 flag（来自分支 CLEAR）任一置位即已完成。
        /// 初始存档仅常置系统位(1000/1914/1915)，均不在完成判据内，因此全部显示未完成。</summary>
        private bool SideEntryDone(SideQuestJumpDatabase.SideEntry ent)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx || ent == null) return false;
            var cfs = SideCompleteFlags(ent);
            if (cfs.Count == 0) return false;
            foreach (int f in cfs)
                if (IsFlagSet(f)) return true;
            return false;
        }

        /// <summary>当前任务的完成状态文字。</summary>
        private string SideEntryStatus(SideQuestJumpDatabase.SideEntry ent)
        {
            if (!SideEntryTracked(ent))
                return LangText("—", "—");
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
                return LangText("未加载", "未読込");
            return SideEntryDone(ent)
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
            if (cmbSideOption != null)
            {
                cmbSideOption.Items.Clear();
                cmbSideOption.Enabled = false;
            }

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
                if (!SideEntryTracked(ent)) { marker = "· "; status = LangText("—", "—"); }
                else if (!hasSave) { marker = "· "; status = LangText("未加载", "未読込"); }
                else if (SideEntryDone(ent)) { marker = "✔ "; status = LangText("已完成", "完了"); }
                else { marker = "✘ "; status = LangText("未完成", "未完了"); }
                lstSideQuests.Items.Add(string.Format("{0}{1}{2}　[{3}]", marker, kv.Key, ent.DisplayName, status));
            }
        }

        /// <summary>当前选中的子菜单选项（无子菜单或未选择时返回 null）。</summary>
        private SideQuestJumpDatabase.SideOption SelectedSideOption()
        {
            if (_selectedSideEntry == null || !_selectedSideEntry.HasOptions) return null;
            int idx = cmbSideOption != null ? cmbSideOption.SelectedIndex : -1;
            if (idx < 0 || idx >= _selectedSideEntry.options.Count) return null;
            return _selectedSideEntry.options[idx];
        }

        private void cmbSideOption_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSideDetails();
        }

        /// <summary>刷新支线详情文本（含子菜单选项数据与附加副作用）。</summary>
        private void UpdateSideDetails()
        {
            if (_selectedSideEntry == null)
            {
                lblSideTargetInfo.Text = "";
                try { LayoutStoryPanes(); } catch { }
                return;
            }
            var ent = _selectedSideEntry;
            var opt = SelectedSideOption();
            uint evt = opt != null ? opt.event_id : ent.event_id;
            uint map = opt != null ? opt.map_id : ent.map_id;
            float x = opt != null ? opt.x : ent.x, y = opt != null ? opt.y : ent.y;
            float z = opt != null ? opt.z : ent.z, ang = opt != null ? opt.angle : ent.angle;
            var sets = opt != null ? opt.set_flags : ent.set_flags;
            var clears = opt != null ? opt.clear_flags : ent.clear_flags;
            var extras = opt != null ? opt.extras : ent.extras;

            string mapName = StoryJumpDatabase.GetMapName(map);
            string evtDesc = StoryJumpDatabase.GetEventDescription(evt);
            string status = SideEntryStatus(ent);
            string text = string.Format(
                LangText("任务：{0}\n状态：{1}\n事件：{2} ({3})\n地图：{4} ({5})\n坐标：X={6} Y={7} Z={8} 朝向={9}\nSET flag：{10}\nCLR flag：{11}",
                    "タスク：{0}\n状態：{1}\nイベント：{2} ({3})\nマップ：{4} ({5})\n座標：X={6} Y={7} Z={8} 向き={9}\nSET flag：{10}\nCLR flag：{11}"),
                ent.DisplayName, status, evtDesc, evt, mapName, map,
                x, y, z, ang,
                string.Join(",", sets), string.Join(",", clears));
            if (opt != null)
                text = string.Format(LangText("选项：{0}\n", "選択肢：{0}\n"), Lang.TContent(opt.label)) + text;
            text += DescribeJumpEffects(extras);
            lblSideTargetInfo.Text = text;
            // map=0 的条目（纯说明/无跳转数据，如「内比利姆13/20 各地图」「全情节概述设置」）禁止跳转，
            // 否则会把存档地图写成 0；切换子选项时也要重算按钮可用性。
            if (btnSideJump != null) btnSideJump.Enabled = map >= 1 && map < 650;
            try { LayoutStoryPanes(); } catch { }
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
            btnSideToggleComplete.Enabled = SideEntryTracked(_selectedSideEntry);

            // 子菜单任务：填充选项下拉（每个选项有独立地图/flags/副作用）
            if (cmbSideOption != null)
            {
                cmbSideOption.Items.Clear();
                if (_selectedSideEntry.HasOptions)
                {
                    foreach (var o in _selectedSideEntry.options)
                        cmbSideOption.Items.Add(string.Format("{0}. {1}", o.index, Lang.TContent(o.label)));
                    cmbSideOption.Enabled = true;
                    cmbSideOption.SelectedIndex = 0;
                }
                else
                {
                    cmbSideOption.Enabled = false;
                }
            }
            UpdateSideDetails();
        }

        private void btnSideJump_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedSideEntry == null) return;

            var ent = _selectedSideEntry;
            var opt = SelectedSideOption();
            uint evt = opt != null ? opt.event_id : ent.event_id;
            uint map = opt != null ? opt.map_id : ent.map_id;
            float x = opt != null ? opt.x : ent.x, y = opt != null ? opt.y : ent.y;
            float z = opt != null ? opt.z : ent.z, ang = opt != null ? opt.angle : ent.angle;
            var sets = opt != null ? opt.set_flags : ent.set_flags;
            var clears = opt != null ? opt.clear_flags : ent.clear_flags;
            var extras = (chkSideExtras == null || chkSideExtras.Checked)
                ? (opt != null ? opt.extras : ent.extras) : null;
            if (map < 1 || map >= 650)
            {
                statusLabel.Text = LangText("该条目无地图跳转数据（map=0），无法跳转", "この項目はマップデータなし（map=0）");
                return;
            }

            ExecuteStoryJump(map, evt, true, x, y, z, ang, sets, clears, extras);
        }

        /// <summary>切换所选支线任务的完成状态：
        /// 先应用分支快照（SET=事件前置状态置位，CLEAR=完成位/互斥位清零 → 事件可触发=未完成），
        /// 再按目标状态写完成位（已完成=置位 CLEAR 中的完成位；未完成=清除完成位）。
        /// 这样"已完成"不再把事件变成可触发状态（修复旧版把 SET 当完成位导致的正反颠倒）。</summary>
        private void ToggleSideComplete()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedSideEntry == null) return;
            var ent = _selectedSideEntry;
            var cfs = SideCompleteFlags(ent);
            if (cfs.Count == 0)
            {
                statusLabel.Text = LangText("该任务无独立完成标志，无法切换", "このタスクは個別完了フラグなし");
                return;
            }
            bool cur = SideEntryDone(ent);
            // 分支快照：SET 置位 / CLEAR 清零（= 调试菜单选中该事件时的初始状态，事件可触发）
            foreach (int f in ent.set_flags) SetStoryFlag(f, true);
            foreach (int f in ent.clear_flags) SetStoryFlag(f, false);
            // 完成位：已完成→置位；未完成→清理（兼容完成位同时在 SET 里的兜底条目）
            foreach (int f in cfs) SetStoryFlag(f, !cur);
            _saveData.FixChecksum();
            int sel = lstSideQuests.SelectedIndex;
            RefreshSideDoneStatus();
            if (sel >= 0 && sel < lstSideQuests.Items.Count)
            {
                lstSideQuests.SelectedIndex = sel;
            }
            statusLabel.Text = string.Format(LangText("「{0}」→ {1}", "「{0}」→ {1}"),
                ent.DisplayName,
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

        #region 记录点（ICB395 城市记录 / ICB396 迷宫记录）

        private RecordJumpDatabase.RecordEntry _selectedRecord;

        private void PopulateRecordList()
        {
            if (lstRecords == null) return;
            lstRecords.Items.Clear();
            _selectedRecord = null;
            if (btnRecordJump != null) btnRecordJump.Enabled = false;
            if (lblRecordInfo != null) lblRecordInfo.Text = "";
            foreach (var r in RecordJumpDatabase.GetEntries())
            {
                string mapName = !string.IsNullOrEmpty(r.map_name) ? r.map_name : StoryJumpDatabase.GetMapName(r.map_id);
                lstRecords.Items.Add(string.Format("[{0}] {1}　→ {2} ({3})", r.DisplayGroup, r.DisplayName, Lang.TContent(mapName), r.map_id));
            }
        }

        private void lstRecords_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = lstRecords != null ? lstRecords.SelectedIndex : -1;
            var all = RecordJumpDatabase.GetEntries();
            if (idx < 0 || idx >= all.Count)
            {
                _selectedRecord = null;
                if (btnRecordJump != null) btnRecordJump.Enabled = false;
                if (lblRecordInfo != null) lblRecordInfo.Text = "";
                return;
            }
            _selectedRecord = all[idx];
            if (btnRecordJump != null) btnRecordJump.Enabled = _selectedRecord.map_id >= 1 && _selectedRecord.map_id < 650;
            string mapName = !string.IsNullOrEmpty(_selectedRecord.map_name) ? _selectedRecord.map_name : StoryJumpDatabase.GetMapName(_selectedRecord.map_id);
            string evtDesc = StoryJumpDatabase.GetEventDescription(_selectedRecord.event_id);
            if (lblRecordInfo != null)
            {
                lblRecordInfo.Text = string.Format(
                    LangText("分组：{0}\n名称：{1}\n事件：{2} ({3})\n地图：{4} ({5})\n坐标：X={6} Y={7} Z={8} 朝向={9}\nSET flag：{10}\nCLR flag：{11}",
                        "グループ：{0}\n名称：{1}\nイベント：{2} ({3})\nマップ：{4} ({5})\n座標：X={6} Y={7} Z={8} 向き={9}\nSET flag：{10}\nCLR flag：{11}"),
                    _selectedRecord.DisplayGroup, _selectedRecord.DisplayName, evtDesc, _selectedRecord.event_id,
                    Lang.TContent(mapName), _selectedRecord.map_id,
                    _selectedRecord.x, _selectedRecord.y, _selectedRecord.z, _selectedRecord.angle,
                    string.Join(",", _selectedRecord.set_flags), string.Join(",", _selectedRecord.clear_flags));
            }
        }

        private void btnRecordJump_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_selectedRecord == null) return;
            ExecuteStoryJump(_selectedRecord.map_id, _selectedRecord.event_id, true,
                _selectedRecord.x, _selectedRecord.y, _selectedRecord.z, _selectedRecord.angle,
                _selectedRecord.set_flags, _selectedRecord.clear_flags, null);
        }

        #endregion

        #endregion

        #endregion
    }
}
