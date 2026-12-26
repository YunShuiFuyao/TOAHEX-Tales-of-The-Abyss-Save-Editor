using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TOAHEX
{
    public partial class MainForm
    {
        // 角色页左卡/内容卡的布局用字段
        private Label _cCapLv, _cCapExp;
        private UiFieldPanel _cFldLevel, _cFldExp;
        private UiPager _cPager;
        private int _cPage = 2;
        private Panel _cContentHost;
        private readonly Panel[] _cPanes = new Panel[7];
        private Panel _cCookingPane, _cFsPane;
        private Panel _cRadarPane;
        private UiRadarChart _cRadarChart;
        private UiRadarInfoPanel _cRadarInfo;
        private UiButton _cRadarJumpBtn, _cRadarBackBtn;
        private bool _cRadarVisible;
        private Panel _cArteUsageScroll;
        private UiFieldPanel[] _cBaseFields = new UiFieldPanel[5];
        private Label[] _cBaseCaps = new Label[5];
        private Label[] _cGrowCapLabels = new Label[8];
        private UiFieldPanel[] _cGrowFlds = new UiFieldPanel[8];
        // 角色状态（状态异常位图 CHAR_STATUS：可同时存在多个异常，用 7 个独立勾选编辑）
        private Label _cStatusCap;
        private readonly UiSwitch[] _cStatusChk = new UiSwitch[7];
        private bool _suppressStatusWrite;   // 读档/切语言回填勾选时不能写回存档
        private static readonly int[] CHAR_STATUS_BITS = { 0x00, 0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x40 };
        private static readonly string[] CHAR_STATUS_NAMES_CN = { "正常", "死亡", "中毒", "麻痹", "石化", "封印", "虚弱", "生病" };
        private static readonly string[] CHAR_STATUS_NAMES_JP = { "正常", "戦闘不能", "毒", "麻痺", "石化", "封印", "虚弱", "病気" };
        // var774 状态特效：用户样本 正常=type0x0300/high0x0875/val0；有状态=type0x0200/val8
        // high 随状态族变化（死亡·生病=0x438C / 封印·虚弱=0x4356 / 中毒·麻痹·石化=0），取自 8 组样本
        private static readonly ushort[] CHAR_STATUS_FX_HIGH = { 0x0875, 0x438C, 0x0000, 0x0000, 0x0000, 0x4356, 0x4356, 0x438C };
        private Panel _cStatsBaseLine, _cStatsGrowthLine, _cArtesLine, _cArteLearnLine;
        private Label _cArteUsageCap, _cArteLearnCap, _cArteShortCap;
        private UiButton _cArteAll, _cArteNone, _cBtnPortrait;
        // 附加技能搜索
        private TextBox txtAdSkillSearch;
        private UiFieldPanel _adSearchHost;

        private static string TrimColon(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.TrimEnd(':', '：').Trim();
        }

        private static readonly string[][] CombatDefs =
        {
            // caption cn, caption jp, key cn, key jp (取既有词典键)
            new[] { "物攻(P.ATK)", "物攻(P.ATK)", "物攻(P.ATK):", "物攻(P.ATK):" },
            new[] { "物防(P.DEF)", "物防(P.DEF)", "物防(P.DEF):", "物防(P.DEF):" },
            new[] { "谱攻(F.ATK)", "譜攻(F.ATK)", "譜攻(F.ATK):", "譜攻(F.ATK):" },
            new[] { "谱防(F.DEF)", "譜防(F.DEF)", "譜防(F.DEF):", "譜防(F.DEF):" },
            new[] { "敏捷(AGI)", "敏捷(AGI)", "敏捷(AGI):", "敏捷(AGI):" },
            new[] { "幸运(LUCK)", "運(LUCK)", "幸运(LUCK):", "運(LUCK):" },
            new[] { "OVL", "OVL", "OVL", "OVLゲージ:" },
            new[] { "杀敌数(魔武器)", "撃破数(魔武器)", "杀敌数(魔武器):", "撃破数(魔武器):" },
        };

        private static readonly string[][] BaseDefs =
        {
            new[] { "当前HP", "現在HP", "当前HP:", "現在HP:" },
            new[] { "当前TP", "現在TP", "当前TP:", "現在TP:" },
            new[] { "最大HP", "最大HP", "最大HP:", "最大HP:" },
            new[] { "最大TP", "最大TP", "最大TP:", "最大TP:" },
            new[] { "成长点数", "成長ポイント", "成长点数:", "成長ポイント:" },
        };

        private static readonly string[][] GrowDefs =
        {
            new[] { "HP+", "HP+" }, new[] { "TP+", "TP+" }, new[] { "物攻+", "物攻+" }, new[] { "物防+", "物防+" },
            new[] { "谱攻+", "譜攻+" }, new[] { "谱防+", "譜防+" }, new[] { "敏捷+", "敏捷+" }, new[] { "幸运+", "運+" },
        };

        // ============================================================
        // 角色页构建
        // ============================================================
        private void BuildCharacterPage()
        {
            var page = tabCharacter;
            page.Controls.Clear();
            page.AutoScroll = false;

            // ---------- 左卡 ----------
            _cLeft = new UiCard();
            page.Controls.Add(_cLeft);
            _cHeader = new UiCharHeader { Radius = 14 };
            _cLeft.Controls.Add(_cHeader);
            _cBtnPortrait = new UiButton
            {
                Kind = UiButtonKind.Outline,
                Pill = true,
                IconName = "eye",
                Text = LangText("查看立绘", "立ち絵を表示"),
                Font = Ui.Font(11f, true),
                BackColor = Color.White,
                Visible = true
            };
            _cBtnPortrait.Click += (s, e) => ShowPortraitViewer();
            _cHeader.Controls.Add(_cBtnPortrait);

            _cLeftTabs = new UiTabStrip { BackColor = Color.White, PadLeft = 18, Gap = 22 };
            _cLeftTabs.SetManual(LangText("基础属性", "基本ステータス"), LangText("战斗属性", "戦闘ステータス"));
            _cLeftTabs.SelectedIndexChanged += (s, e) => ShowCharLeftTab();
            _cLeft.Controls.Add(_cLeftTabs);

            _cLeftBody = new Panel { BackColor = Color.White };
            _cLeft.Controls.Add(_cLeftBody);

            _cBasicPane = new Panel { BackColor = Color.White };
            _cCombatPane = new Panel { BackColor = Color.White, Visible = false };
            _cLeftBody.Controls.Add(_cBasicPane);
            _cLeftBody.Controls.Add(_cCombatPane);

            // 基础模式：等级 / 经验 + 实际能力
            _cCapLv = RLabel(LangText("等级", "レベル"), 12f, true, Ui.Label, Color.White);
            _cCapExp = RLabel(LangText("经验", "経験値"), 12f, true, Ui.Label, Color.White);
            _cBasicPane.Controls.Add(_cCapLv); _cBasicPane.Controls.Add(_cCapExp);
            _cFldLevel = HostNumber(numLevel, _cBasicPane, Color.White, 13.5f, true, true, HorizontalAlignment.Left, 8);
            _cFldExp = HostNumber(numExp, _cBasicPane, Color.White, 13.5f, true, true, HorizontalAlignment.Left, 8);
            _cAbility = new UiAbilityPanel { BackColor = Color.White };
            _cBasicPane.Controls.Add(_cAbility);

            // 当前称号行（底部）
            _cLineTitle = RLine(Ui.Hex("#F2EEE4"));
            _cLeftBody.Controls.Add(_cLineTitle);
            _cTitleCap = RLabel(LangText("当前称号", "現在称号"), 12f, true, Ui.Label, Color.White);
            _cLeftBody.Controls.Add(_cTitleCap);
            lblTitle.AutoSize = false;
            lblTitle.Font = Ui.Font(13.5f, true);
            lblTitle.ForeColor = Ui.Ink;
            lblTitle.BackColor = Color.White;
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblTitle.UseMnemonic = false;
            _cLeftBody.Controls.Add(lblTitle);
            btnTitleChange.Kind = UiButtonKind.Outline;
            btnTitleChange.BackColor = Color.White;
            btnTitleChange.Font = Ui.Font(12f, true);
            btnTitleChange.Visible = true;
            _cLeftBody.Controls.Add(btnTitleChange);
            lblTitle.TextChanged += (s, e) => { FitTitleFont(); if (_cHeader != null) RefreshCharacterSummary(); };
            // z-order：标题行必须压在基础/战斗面板之上（后添加的控件 z-order 更低）
            _cLineTitle.BringToFront(); _cTitleCap.BringToFront(); lblTitle.BringToFront(); btnTitleChange.BringToFront();

            // 战斗模式：8 个输入
            NumericUpDown[] combatNums = { numBasePATK, numBasePDEF, numBaseFATK, numBaseFDEF, numBaseAGI, numBaseLUCK, numOvlGauge, numKillCount };
            for (int i = 0; i < 8; i++)
            {
                var cap = RLabel(TrimColon(LangText(CombatDefs[i][0], CombatDefs[i][1])), 12f, true, Ui.Label, Color.White);
                _cCombatPane.Controls.Add(cap);
                _cCombatCaptions.Add(cap);
                var fld = HostNumber(combatNums[i], _cCombatPane, Color.White, 13.5f, true, true, HorizontalAlignment.Left, 8);
                _cCombatFields.Add(fld);
            }
            // 底部（放弃 / 保存存档）
            _cFoot = new Panel { BackColor = Color.White };
            _cLeft.Controls.Add(_cFoot);
            _cFootLine = RLine(Ui.Hex("#F2EEE4"));
            _cFoot.Controls.Add(_cFootLine);
            _cFootHint = RLabel(LangText("修改即时生效，按 Ctrl+S\n写入存档", "変更は即時反映。Ctrl+S で\nセーブに書き込み"), 11f, false, Ui.Hex("#8A9690"), Color.White);
            _cFoot.Controls.Add(_cFootHint);
            _cBtnDiscard = new UiButton { Kind = UiButtonKind.Outline, Text = LangText("放弃", "破棄"), Font = Ui.Font(12.5f, true), BackColor = Color.White };
            _cBtnDiscard.Click += (s, e) => DiscardChanges();
            _cBtnSave = new UiButton { Kind = UiButtonKind.Primary, Text = LangText("保存存档", "セーブ"), Kbd = "Ctrl+S", Font = Ui.Font(12.5f, true), BackColor = Color.White };
            _cBtnSave.Click += (s, e) => menuFileSave_Click(s, e);
            _cFoot.Controls.Add(_cBtnDiscard); _cFoot.Controls.Add(_cBtnSave);
            _cBtnDiscard.Enabled = false;

            // ---------- 右列：队伍成员 ----------
            _cRosterCard = new UiCard();
            page.Controls.Add(_cRosterCard);
            _cRosterTitle = RLabel(LangText("队伍成员", "パーティメンバー"), 14.5f, true, Ui.Ink, Color.White);
            _cRosterHint = RLabel(LangText("点击卡片切换编辑对象", "カードをクリックで編集対象を切替"), 11f, false, Ui.Faint2, Color.White);
            _cRosterHint.TextAlign = ContentAlignment.MiddleRight;
            _cRosterLine = RLine(Ui.Hex("#EFEBE1"));
            _cRosterCard.Controls.Add(_cRosterTitle); _cRosterCard.Controls.Add(_cRosterHint); _cRosterCard.Controls.Add(_cRosterLine);
            for (int i = 0; i < 7; i++)
            {
                int ci = i;
                var card = new UiCharacterCard { BackColor = Color.White };
                card.Click += (s, e) => SelectCharByRoster(ci);
                _cRosterCard.Controls.Add(card);
                _cCards[i] = card;
            }
            _cRosterInfo = new UiRosterInfoTile { BackColor = Color.White };
            _cRosterCard.Controls.Add(_cRosterInfo);

            // ---------- 右列：内容卡 ----------
            _cContentCard = new UiCard();
            page.Controls.Add(_cContentCard);
            _cSubTabs = new UiTabStrip { BackColor = Color.White, PadLeft = 18, Gap = 24 };
            _cSubTabs.Bind(charInnerTab);
            _cContentCard.Controls.Add(_cSubTabs);

            btnGetAllEquip.Kind = UiButtonKind.Soft;
            btnGetAllEquip.IconName = "check";
            btnGetAllEquip.BackColor = Color.White;
            btnGetAllEquip.Font = Ui.Font(12f, true);
            btnGetAllEquip.Visible = true;
            _cContentCard.Controls.Add(btnGetAllEquip);

            _cContentHost = new Panel { BackColor = Color.White };
            _cContentCard.Controls.Add(_cContentHost);
            for (int i = 0; i < _cPanes.Length; i++)
            {
                _cPanes[i] = new Panel { BackColor = Color.White, Visible = i == 0 };
                _cContentHost.Controls.Add(_cPanes[i]);
            }
            _cStatsPane = _cPanes[0]; _cEquipPane = _cPanes[1]; _cArtesPane = _cPanes[2]; _cAdPane = _cPanes[3]; _cTitlePane = _cPanes[4];
            _cCookingPane = _cPanes[5]; _cFsPane = _cPanes[6];

            BuildStatsPane();
            BuildEquipPane();
            BuildArtesPane();
            BuildAdPane();
            BuildTitlePane();
            BuildCookingPane();
            BuildFsPane();
            BuildRadarPane();

            // 子页切换由可见的 UiTabStrip 驱动（隐藏的 charInnerTab 作为数据模型，不依赖其原生通知）
            if (charInnerTab.SelectedIndex < 0 && charInnerTab.TabPages.Count > 0) charInnerTab.SelectedIndex = 0;
            _cSubTabs.SelectedIndexChanged += (s, e) => { ShowCharSubPage(); PlaySubTabFade(_cContentHost); };
            _cSubTabs.RefreshView();
            ShowCharSubPage();

            // 数值联动：编辑后刷新左卡摘要/装备等
            NumericUpDown[] live = { numLevel, numExp, numHP, numTP, numMaxHP, numMaxTP, numGrowthPoints, numBasePATK, numBasePDEF, numBaseFATK, numBaseFDEF, numBaseAGI, numBaseLUCK, numOvlGauge, numKillCount };
            foreach (var n in live)
            {
                n.ValueChanged += (s, e) => { if (!_loading && _cHeader != null) RefreshCharacterSummary(); };
            }
            // 隐藏数据源控件（cmbCharSelect）：留在控件树内，ApplyCombo 负责翻译下拉项
            page.Controls.Add(cmbCharSelect);
            cmbCharSelect.Visible = false;
            // 小窗口分区翻页：队伍成员 / 角色卡 / 详细编辑
            _cPager = new UiPager { Visible = false, BackColor = Ui.Paper };
            _cPager.PageChanged += (s, e) => { _cPage = _cPager.PageIndex; LayoutCharacterPage(); };
            page.Controls.Add(_cPager);
            _cPager.BringToFront();
            // 旧容器/隐藏控件保持脱离，不再显示
        }

        private void BuildStatsPane()
        {
            var pane = _cStatsPane;
            // 左：基础数值
            _cStatsBaseCap = RLabel(LangText("基础数值", "基本値"), 14.5f, true, Ui.Ink, Color.White);
            _cStatsBaseLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cStatsBaseCap); pane.Controls.Add(_cStatsBaseLine);
            NumericUpDown[] baseNums = { numHP, numTP, numMaxHP, numMaxTP, numGrowthPoints };
            for (int i = 0; i < 5; i++)
            {
                var cap = RLabel(TrimColon(LangText(BaseDefs[i][0], BaseDefs[i][1])), 12.5f, true, Ui.Hex("#4C5B53"), Color.White);
                pane.Controls.Add(cap);
                _cBaseCaps[i] = cap;
                _cBaseFields[i] = HostNumber(baseNums[i], pane, Color.White, 13.5f, true, true, HorizontalAlignment.Left, 8);
            }
            // 右：等级联动成长
            _cStatsGrowthCap = RLabel(LangText("等级联动成长", "レベル連動成長"), 14.5f, true, Ui.Ink, Color.White);
            _cStatsGrowthLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cStatsGrowthCap); pane.Controls.Add(_cStatsGrowthLine);
            chkLevelGrowth.BackColor = Color.White;
            chkLevelGrowth.Font = Ui.Font(12.5f, false);
            chkLevelGrowth.TextColor = Ui.Hex("#2A3346");
            pane.Controls.Add(chkLevelGrowth);
            NumericUpDown[] grows = { numGrowHP, numGrowTP, numGrowPATK, numGrowPDEF, numGrowFATK, numGrowFDEF, numGrowAGI, numGrowLUK };
            for (int i = 0; i < 8; i++)
            {
                var cap = RLabel(LangText(GrowDefs[i][0], GrowDefs[i][1]), 12f, true, Ui.Label, Color.White);
                pane.Controls.Add(cap);
                _cGrowCapLabels[i] = cap;
                _cGrowFlds[i] = HostNumber(grows[i], pane, Color.White, 12.5f, true, true, HorizontalAlignment.Left, 8);
            }
            _cStatsHint = new UiNote { BackColor = Color.White };
            _cStatsHint.Text = LangText("调整等级时按增量自动增减基础属性。增量为近似值；游戏读档时会按等级重算衍生属性(sub_3E1038)。",
                "レベル変更時に基礎ステータスを自動増減。近似値。ゲーム読込時に衍生値は再計算されます。");
            pane.Controls.Add(_cStatsHint);

            // 角色状态（CHAR_STATUS 位图：死亡/中毒/麻痹/石化/封印/虚弱/生病，可多选）
            _cStatusCap = RLabel(LangText("状态", "状態"), 12.5f, true, Ui.Hex("#4C5B53"), Color.White);
            pane.Controls.Add(_cStatusCap);
            for (int i = 0; i < _cStatusChk.Length; i++)
            {
                var chk = new UiSwitch
                {
                    CheckStyle = true,
                    BackColor = Color.White,
                    Font = Ui.Font(11.5f, false),
                    TextColor = Ui.Hex("#3B4A43"),
                    Text = LangText(CHAR_STATUS_NAMES_CN[i + 1], CHAR_STATUS_NAMES_JP[i + 1]),
                    Tag = i,
                    Visible = true,
                };
                chk.CheckedChanged += chkCharStatus_CheckedChanged;
                pane.Controls.Add(chk);
                _cStatusChk[i] = chk;
            }

            // 属性雷达跳转按钮（放在属性页标题行右侧）
            _cRadarJumpBtn = new UiButton
            {
                Text = LangText("属性雷达", "能力レーダー"),
                Kind = UiButtonKind.Outline,
                BackColor = Color.White,
                Font = Ui.Font(11.5f, true),
            };
            _cRadarJumpBtn.Click += (s, e) => ShowRadarView(true);
            pane.Controls.Add(_cRadarJumpBtn);
        }

        /// <summary>状态勾选变化：按位或写回 CHAR_STATUS（未勾选的位被清除，勾选项可叠加）。</summary>
        private void chkCharStatus_CheckedChanged(object sender, EventArgs e)
        {
            if (_loading || _suppressStatusWrite || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int ci = cmbCharSelect.SelectedIndex + 1;
            if (ci < 1 || ci > 7) return;
            WriteCharStatus(ci, StatusCheckedMask());
        }

        private byte StatusCheckedMask()
        {
            byte mask = 0;
            for (int i = 0; i < _cStatusChk.Length; i++)
                if (_cStatusChk[i] != null && _cStatusChk[i].Checked) mask |= (byte)CHAR_STATUS_BITS[i + 1];
            return mask;
        }

        /// <summary>
        /// 写角色状态位图 + var774 状态特效。
        /// 多状态并存时 var774 只能表达一族特效，这里取最低置位的状态族（游戏侧同一帧也只显示一种特效）。
        /// </summary>
        private void WriteCharStatus(int ci, byte mask)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _saveData.WriteU8(_saveData.GetCharBaseOffset(ci) + SaveOffsets.CHAR_STATUS, mask);
            int si = 0;
            for (int i = 1; i < CHAR_STATUS_BITS.Length; i++)
                if ((mask & CHAR_STATUS_BITS[i]) != 0) { si = i; break; }
            // var774：状态异常特效计数（8 组样本共同差异，缺它游戏里看不到状态）
            int fxOff = SaveOffsets.SCRIPT_VAR_ENTRY_BASE + SaveOffsets.SCRIPT_VAR_STATUS_FX * 8;
            bool on = mask != 0;
            _saveData.WriteU16(fxOff, (ushort)(on ? 0x0200 : 0x0300));
            _saveData.WriteU16(fxOff + 2, CHAR_STATUS_FX_HIGH[si]);
            _saveData.WriteU32(fxOff + 4, on ? 8u : 0u);
        }

        /// <summary>把存档里的状态位图逐位反映到勾选框（支持多状态并存）。</summary>
        private void SyncCharStatusU8()
        {
            if (_saveData == null || _cStatusChk[0] == null) return;
            int ci = cmbCharSelect.SelectedIndex + 1;
            if (ci < 1 || ci > 7) return;
            try { SyncStatusChecks(_saveData.ReadU8(_saveData.GetCharBaseOffset(ci) + SaveOffsets.CHAR_STATUS)); }
            catch { }
        }

        private void SyncStatusChecks(byte mask)
        {
            bool prev = _suppressStatusWrite;
            _suppressStatusWrite = true;
            try
            {
                for (int i = 0; i < _cStatusChk.Length; i++)
                {
                    var chk = _cStatusChk[i];
                    if (chk == null) continue;
                    bool on = (mask & CHAR_STATUS_BITS[i + 1]) != 0;
                    if (chk.Checked != on) chk.Checked = on;
                }
            }
            finally { _suppressStatusWrite = prev; }
        }

        /// <summary>自检用：把当前角色改成单一状态（会清掉其他状态位）。</summary>
        private void SetCharStatusIndex(int si)
        {
            int ci = cmbCharSelect.SelectedIndex + 1;
            if (ci < 1 || ci > 7 || si < 0 || si >= CHAR_STATUS_BITS.Length) return;
            SyncStatusChecks((byte)CHAR_STATUS_BITS[si]);
            WriteCharStatus(ci, (byte)CHAR_STATUS_BITS[si]);
        }

        private void BuildEquipPane()
        {
            var pane = _cEquipPane;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var row = new UiEquipRowView
                {
                    BackColor = Color.White,
                    IconName = EquipIcons[i],
                    IconBack = Ui.Hex(EquipTintBack[i]),
                    IconFore = Ui.Hex(EquipTintFore[i]),
                };
                pane.Controls.Add(row);
                _cEquipRows[i] = row;
                btnEquipChange[i].Kind = UiButtonKind.Outline;
                btnEquipChange[i].BackColor = Color.White;
                btnEquipChange[i].Font = Ui.Font(12f, true);
                btnEquipChange[i].Visible = true;
                pane.Controls.Add(btnEquipChange[i]);
                // 行视图先加入、层级靠前，会整条盖住后加入的按钮 → 必须提到最上层
                btnEquipChange[i].BringToFront();
                lblEquip[i].TextChanged += (s, e) => UpdateEquipRowFromLabel(idx);
            }
            for (int i = 0; i < 5; i++) UpdateEquipRowFromLabel(i);
            _cEquipNote = new UiNote { BackColor = Color.White };
            _cEquipNote.Text = LangText("「更改」按槽位打开装备选择器（候选按角色掩码过滤）；选定后旧装备退回背包、新装备从背包取出并重算属性；响律符不扣背包且全队唯一。「装备全开」为背包补 1 件全部可装备类型；已穿在身上的不占背包。保存前可用左下角「放弃」还原。",
                "「変更」でスロット別に装備を選択（キャラの装備可能マスクで絞込）。旧装備はバッグへ戻り、新装備はバッグから消費してステータス再計算。響律符はバッグを消費せず全体で1人まで。「全装備獲得」は全装備種をバッグへ1個補填（装備中はバッグを消費しません）。保存前は「破棄」で戻せます。");
            pane.Controls.Add(_cEquipNote);
        }

        private void UpdateEquipRowFromLabel(int i)
        {
            if (i < 0 || i >= 5 || _cEquipRows[i] == null || lblEquip == null || lblEquip[i] == null) return;
            string t = lblEquip[i].Text ?? "";
            int p = t.IndexOf(": ", StringComparison.Ordinal);
            string name = p >= 0 ? t.Substring(p + 2) : t;
            _cEquipRows[i].SetContent(EquipSelectForm.SlotName(i), EquipSlotEn[i], name);
        }

        private void BuildArtesPane()
        {
            var pane = _cArtesPane;
            _cArteShortCap = RLabel(LangText("快捷术技", "ショートカット"), 14.5f, true, Ui.Ink, Color.White);
            _cArtesLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cArteShortCap); pane.Controls.Add(_cArtesLine);
            for (int i = 0; i < 4; i++)
            {
                var l = lblArte[i];
                l.AutoSize = false; l.Font = Ui.Font(13f, true); l.ForeColor = Ui.Ink; l.BackColor = Color.White; l.TextAlign = ContentAlignment.MiddleLeft;
                l.UseMnemonic = false;
                pane.Controls.Add(l);
                btnArteChange[i].Kind = UiButtonKind.Outline;
                btnArteChange[i].BackColor = Color.White;
                btnArteChange[i].Font = Ui.Font(12f, true);
                pane.Controls.Add(btnArteChange[i]);
            }
            _cArteLearnCap = RLabel(LangText("已学习术技", "習得術技"), 14.5f, true, Ui.Ink, Color.White);
            _cArteLearnLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cArteLearnCap); pane.Controls.Add(_cArteLearnLine);
            clbArteLearned.BackColor = Color.White;
            clbArteLearned.Visible = true;
            pane.Controls.Add(clbArteLearned);
            _cArteAll = FindChildButton(subTabArtes, "全选");
            _cArteNone = FindChildButton(subTabArtes, "全不选");
            if (_cArteAll != null) { _cArteAll.Kind = UiButtonKind.Soft; _cArteAll.BackColor = Color.White; pane.Controls.Add(_cArteAll); }
            if (_cArteNone != null) { _cArteNone.Kind = UiButtonKind.Soft; _cArteNone.BackColor = Color.White; pane.Controls.Add(_cArteNone); }

            // 右：使用次数（放进自动滚动面板，窄/矮窗口下保留完整名称而不硬挤列）
            _cArteUsageCap = RLabel(LangText("使用次数", "使用回数"), 14.5f, true, Ui.Ink, Color.White);
            pane.Controls.Add(_cArteUsageCap);
            _cArteUsageScroll = new Panel { BackColor = Color.White, AutoScroll = true };
            pane.Controls.Add(_cArteUsageScroll);
            UiScrollSkin.Apply(_cArteUsageScroll);
            for (int i = 0; i < 25; i++)
            {
                var l = lblArteUsage[i];
                l.AutoSize = false; l.Font = Ui.Font(12f, false); l.ForeColor = Ui.Hex("#3A4942"); l.BackColor = Color.White;
                l.TextAlign = ContentAlignment.MiddleLeft; l.AutoEllipsis = true; l.UseMnemonic = false;
                _cArteUsageScroll.Controls.Add(l);
                var fld = HostNumber(numArteUsage[i], _cArteUsageScroll, Color.White, 12.5f, true, true, HorizontalAlignment.Left, 6);
                _cArteUsagePanels[i] = fld;
            }
        }

        private void BuildAdPane()
        {
            var pane = _cAdPane;
            _cAdCap = RLabel(LangText("附加技能（勾选即掌握）", "追加スキル（チェックで習得）"), 14.5f, true, Ui.Ink, Color.White);
            _cAdLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cAdCap); pane.Controls.Add(_cAdLine);
            clbADSkills.BackColor = Color.White;
            clbADSkills.Visible = true;
            pane.Controls.Add(clbADSkills);
            txtAdSkillSearch = new TextBox();
            txtAdSkillSearch.TextChanged += (s, e) =>
            {
                _adSkillFilter = txtAdSkillSearch.Text ?? "";
                RebuildADSkillList();
            };
            _adSearchHost = UiDialogKit.WrapSearch(txtAdSkillSearch);
            pane.Controls.Add(_adSearchHost);
            btnADSelectAll.Kind = UiButtonKind.Soft; btnADSelectAll.BackColor = Color.White; btnADSelectAll.Font = Ui.Font(12f, true);
            btnADDeselectAll.Kind = UiButtonKind.Soft; btnADDeselectAll.BackColor = Color.White; btnADDeselectAll.Font = Ui.Font(12f, true);
            btnADLearnAll.Kind = UiButtonKind.Primary; btnADLearnAll.BackColor = Color.White; btnADLearnAll.Font = Ui.Font(12f, true);
            pane.Controls.Add(btnADSelectAll); pane.Controls.Add(btnADDeselectAll); pane.Controls.Add(btnADLearnAll);
        }

        private void BuildTitlePane()
        {
            var pane = _cTitlePane;
            _cTitleCapPane = RLabel(LangText("称号（勾选表示已获得）", "称号（チェックで取得済み）"), 14.5f, true, Ui.Ink, Color.White);
            _cTitleLine = RLine(Ui.Hex("#EFEBE1"));
            pane.Controls.Add(_cTitleCapPane); pane.Controls.Add(_cTitleLine);
            btnTitleOpenAll.Kind = UiButtonKind.Soft; btnTitleOpenAll.BackColor = Color.White; btnTitleOpenAll.Font = Ui.Font(12f, true);
            pane.Controls.Add(btnTitleOpenAll);
            clbTitles.BackColor = Color.White;
            clbTitles.Visible = true;
            pane.Controls.Add(clbTitles);
        }

        /// <summary>按构建期中文文本从旧容器中找局部按钮（如 全选/全不选），改挂到新面板。</summary>
        private UiButton FindChildButton(Control container, string buildTimeText)
        {
            foreach (Control c in container.Controls)
            {
                var b = c as Button;
                if (b != null && b.Text == buildTimeText) return (UiButton)b;
            }
            return null;
        }

        private void SelectCharByRoster(int idx)
        {
            if (cmbCharSelect == null) return;
            if (cmbCharSelect.Items.Count == 0) return;
            if (idx < 0 || idx >= cmbCharSelect.Items.Count) return;
            if (cmbCharSelect.SelectedIndex != idx) cmbCharSelect.SelectedIndex = idx;
            else RefreshCharacterSummary();
        }

        /// <summary>查看当前角色大立绘：弹窗展示游戏原生立绘（随卢克发型切换）。</summary>
        private void ShowPortraitViewer()
        {
            int ci = cmbCharSelect != null ? cmbCharSelect.SelectedIndex : -1;
            if (ci < 0 || _charPortraits == null || ci >= _charPortraits.Length) return;
            Image img = _charPortraits[ci];
            if (img == null) return;
            string name = (cmbCharSelect != null && ci < cmbCharSelect.Items.Count) ? Convert.ToString(cmbCharSelect.Items[ci]) : "-";
            using (var dlg = new PortraitViewForm(
                LangText("角色立绘", "キャラ立ち絵") + " - " + name,
                img,
                LangText("关闭", "閉じる")))
            {
                dlg.ShowDialog(this);
            }
        }

        /// <summary>立绘查看弹窗：白卡内按比例缩放展示，Esc/关闭按钮退出。</summary>
        private sealed class PortraitViewForm : Form
        {
            public PortraitViewForm(string title, Image picture, string closeText)
            {
                Text = title ?? "";
                UiDialogKit.PrepareForm(this, 380, 540);

                var card = new UiCard();
                card.SetBounds(Ui.S(14), Ui.S(14), Ui.S(352), Ui.S(462));
                Controls.Add(card);

                var pic = new UiImageBox { Picture = picture, BackColor = Color.White };
                pic.SetBounds(Ui.S(12), Ui.S(12), card.Width - Ui.S(24), card.Height - Ui.S(24));
                card.Controls.Add(pic);

                var btnClose = new UiButton
                {
                    Kind = UiButtonKind.Primary,
                    Text = closeText ?? "",
                    Font = Ui.Font(12.5f, true),
                    BackColor = Ui.Paper,
                    DialogResult = DialogResult.OK
                };
                btnClose.SetBounds((ClientSize.Width - Ui.S(104)) / 2, Ui.S(490), Ui.S(104), Ui.S(34));
                Controls.Add(btnClose);
                AcceptButton = btnClose;
                CancelButton = btnClose;
            }
        }

        private void ShowCharLeftTab()
        {
            _showCombatStats = _cLeftTabs.SelectedIndex == 1;
            if (_cBasicPane != null) { _cBasicPane.Visible = !_showCombatStats; if (!_showCombatStats) _cBasicPane.BringToFront(); }
            if (_cCombatPane != null) { _cCombatPane.Visible = _showCombatStats; if (_showCombatStats) _cCombatPane.BringToFront(); }
            if (_cLineTitle != null) _cLineTitle.BringToFront();
            if (_cTitleCap != null) _cTitleCap.BringToFront();
            if (lblTitle != null) lblTitle.BringToFront();
            if (btnTitleChange != null) btnTitleChange.BringToFront();
        }

        private void ShowCharSubPage()
        {
            int idx = charInnerTab.SelectedIndex;
            if (idx < 0) { idx = 0; try { charInnerTab.SelectedIndex = 0; } catch { } }
            for (int i = 0; i < _cPanes.Length; i++)
            {
                if (_cPanes[i] == null) continue;
                _cPanes[i].Visible = i == idx;
                if (i == idx) _cPanes[i].BringToFront();
            }
            if (btnGetAllEquip != null) { btnGetAllEquip.Visible = idx == 1; btnGetAllEquip.BringToFront(); }
            if (idx != 0 && _cRadarPane != null && _cRadarPane.Visible) ShowRadarView(false);
            if (idx == 2) SyncArteUsageVisibility();
            if (idx == 5) { try { LoadCookingData(); } catch { } }
            if (idx == 6) { try { LoadFSChamberData(); } catch { } }
            if (_cSubTabs != null) _cSubTabs.RefreshView();
            UiLog("ShowCharSubPage idx=" + idx + " vis=" + string.Join(",", _cPanes.Select(p => p.Visible ? "1" : "0").ToArray()));
        }

        // ============================================================
        // 角色页布局
        // ============================================================
        private void LayoutCharacterPage()
        {
            if (_cLeft == null || tabCharacter == null) return;
            int W = tabCharacter.ClientSize.Width, H = tabCharacter.ClientSize.Height;
            UiLog("LayoutCharacterPage W=" + W + " H=" + H);
            if (W < 100 || H < 100) return;
            if (IsCompactLayout(W, H)) { LayoutCharacterCompact(W, H); return; }
            _cPager.Visible = false;
            _cLeft.Visible = _cRosterCard.Visible = _cContentCard.Visible = true;
            _cAbility.Visible = true;
            _cSubTabs.Gap = 24; _cSubTabs.PadLeft = 18; _cSubTabs.Invalidate();
            int padL = Ui.S(14), padT = Ui.S(12), padB = Ui.S(10), padR = Ui.S(14), gap = Ui.S(14);
            int leftW = Ui.S(384), leftH = H - padT - padB;
            _cLeft.SetBounds(padL, padT, leftW, leftH);

            // ---- 左卡 ----
            _cHeader.SetBounds(0, 0, leftW, Ui.S(88));
            if (_cBtnPortrait != null)
            {
                int pw = Math.Max(Ui.S(76), _cBtnPortrait.PreferredWidth(22));
                _cBtnPortrait.SetBounds(leftW - Ui.S(14) - pw, Ui.S(48), pw, Ui.S(25));
                _cHeader.ChipsRightPad = pw + Ui.S(22);
            }
            _cLeftTabs.SetBounds(0, Ui.S(88), leftW, Ui.S(42));
            int footH = Ui.S(58);
            int bodyY = Ui.S(88) + Ui.S(42);
            int bodyH = leftH - bodyY - footH;
            _cLeftBody.SetBounds(0, bodyY, leftW, bodyH);
            _cBasicPane.SetBounds(0, 0, leftW, bodyH);
            _cCombatPane.SetBounds(0, 0, leftW, bodyH);

            // 基础模式（高度自适应：标题行贴底，能力区占剩余高度）
            int rowY = Ui.S(6);
            int topRowH = Ui.S(34);
            int trH = Ui.S(42);
            int trY = bodyH - trH;
            int lvCapW = Math.Max(Ui.S(30), Ui.TextWidth(_cCapLv.Text, _cCapLv.Font) + Ui.S(4));
            _cCapLv.SetBounds(Ui.S(18), rowY, lvCapW, topRowH);
            int lvX = Ui.S(18) + lvCapW + Ui.S(4);
            _cFldLevel.SetBounds(lvX, rowY, Ui.S(78), topRowH);
            PlaceNumberInHost(_cFldLevel, numLevel, Ui.S(10), Ui.S(8));
            int expLabelX = lvX + Ui.S(78) + Ui.S(12);
            int expCapW = Math.Max(Ui.S(30), Ui.TextWidth(_cCapExp.Text, _cCapExp.Font) + Ui.S(4));
            _cCapExp.SetBounds(expLabelX, rowY, expCapW, topRowH);
            int expX = expLabelX + expCapW + Ui.S(4);
            int expW = Math.Max(Ui.S(60), leftW - expX - Ui.S(18));
            _cFldExp.SetBounds(expX, rowY, expW, topRowH);
            PlaceNumberInHost(_cFldExp, numExp, Ui.S(10), Ui.S(8));
            int abY = rowY + topRowH + Ui.S(2);
            int abH = Math.Max(Ui.S(150), trY - abY - Ui.S(2));
            _cAbility.SetBounds(Ui.S(18), abY, leftW - Ui.S(36), abH);
            // 称号行（贴底）：标题标签宽度按文字自适应（英文 Current Title 不再折行），称号文本自动缩字防截断
            _cLineTitle.SetBounds(0, trY, leftW, 1);
            int titleCapW = Math.Max(Ui.S(62), Ui.TextWidth(_cTitleCap.Text ?? "", _cTitleCap.Font) + Ui.S(4));
            _cTitleCap.SetBounds(Ui.S(18), trY + Ui.S(5), titleCapW, Ui.S(32));
            int chBtn = Math.Max(Ui.S(52), btnTitleChange.PreferredWidth(22));
            int titleX = Ui.S(18) + titleCapW + Ui.S(8);
            lblTitle.SetBounds(titleX, trY + Ui.S(5), Math.Max(Ui.S(40), leftW - titleX - Ui.S(18) - chBtn - Ui.S(8)), Ui.S(32));
            btnTitleChange.SetBounds(leftW - Ui.S(18) - chBtn, trY + Ui.S(7), chBtn, Ui.S(28));
            FitTitleFont();

            // 战斗模式：2 列 × 4 行
            int colW = (leftW - Ui.S(36) - Ui.S(12)) / 2;
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                int x = Ui.S(18) + col * (colW + Ui.S(12));
                int y = Ui.S(14) + row * Ui.S(60);
                _cCombatCaptions[i].SetBounds(x, y, colW, Ui.S(16));
                _cCombatFields[i].SetBounds(x, y + Ui.S(19), colW, Ui.S(34));
                PlaceNumberInHost(_cCombatFields[i], FindNumberInHost(_cCombatFields[i]), Ui.S(10), Ui.S(8));
            }

            // 底部（按钮宽度按当前语言文字自适应，保证文字居中完整显示）
            _cFoot.SetBounds(0, leftH - footH, leftW, footH);
            _cFootLine.SetBounds(0, 0, leftW, 1);
            int discW = Math.Max(Ui.S(56), _cBtnDiscard.PreferredWidth(26));
            int saveW = Math.Max(Ui.S(118), _cBtnSave.PreferredWidth(28));
            _cBtnSave.SetBounds(leftW - Ui.S(18) - saveW, Ui.S(12), saveW, Ui.S(34));
            _cBtnDiscard.SetBounds(leftW - Ui.S(18) - saveW - Ui.S(7) - discW, Ui.S(12), discW, Ui.S(34));
            int footHintW = Math.Max(Ui.S(70), _cBtnDiscard.Left - Ui.S(10) - Ui.S(18));
            _cFootHint.SetBounds(Ui.S(18), Ui.S(10), footHintW, Ui.S(38));

            // ---- 右列 ----
            int rx = padL + leftW + gap;
            int rw = W - rx - padR;
            int rosterH = Ui.S(185);
            _cRosterCard.SetBounds(rx, padT, rw, rosterH);
            _cRosterTitle.SetBounds(Ui.S(16), Ui.S(13), Ui.S(160), Ui.S(18));
            _cRosterHint.SetBounds(rw - Ui.S(16) - Ui.S(200), Ui.S(13), Ui.S(200), Ui.S(18));
            _cRosterLine.SetBounds(Ui.S(16) + Ui.S(104), Ui.S(22), Math.Max(10, rw - Ui.S(32) - Ui.S(104) - Ui.S(208)), 1);
            int cw = (rw - Ui.S(32) - Ui.S(27)) / 4;
            for (int i = 0; i < 7; i++)
            {
                int col = i % 4, row = i / 4;
                _cCards[i].SetBounds(Ui.S(16) + col * (cw + Ui.S(9)), Ui.S(46) + row * (Ui.S(60) + Ui.S(9)), cw, Ui.S(60));
            }
            _cRosterInfo.SetBounds(Ui.S(16) + 3 * (cw + Ui.S(9)), Ui.S(46) + (Ui.S(60) + Ui.S(9)), cw, Ui.S(60));

            int cy = padT + rosterH + gap;
            int ch = leftH - rosterH - gap;
            _cContentCard.SetBounds(rx, cy, rw, ch);
            _cSubTabs.SetBounds(0, 0, rw, Ui.S(46));
            int eqAllW = Math.Max(Ui.S(104), btnGetAllEquip.PreferredWidth(24));
            btnGetAllEquip.SetBounds(rw - Ui.S(18) - eqAllW, Ui.S(8), eqAllW, Ui.S(30));
            int hostH = ch - Ui.S(46);
            _cContentHost.SetBounds(0, Ui.S(46), rw, hostH);
            // 白色内容底铺满圆角卡片会盖掉四角 → 裁成圆角内区，露出卡片圆角与描边
            ClipToCardInterior(_cSubTabs, true);
            ClipToCardInterior(_cContentHost);
            int PW = rw, PH = hostH;
            for (int i = 0; i < _cPanes.Length; i++) _cPanes[i].SetBounds(0, 0, PW, PH);

            LayoutStatsPane(PW, PH);
            LayoutEquipPane(PW, PH);
            LayoutArtesPane(PW, PH);
            LayoutAdPane(PW, PH);
            LayoutTitlePane(PW, PH);
            LayoutCookingPane(PW, PH);
            LayoutFsPane(PW, PH);
            LayoutRadarPane(PW, PH);
        }

        /// <summary>小窗口：角色页拆为「队伍成员 / 角色卡 / 详细编辑」3 页；详细编辑占据整行宽度。</summary>
        private void LayoutCharacterCompact(int W, int H)
        {
            int pad = Ui.S(12);
            int pagerH = Ui.S(34);
            _cPager.Visible = true;
            _cPager.Labels = new[]
            {
                LangText("队伍成员", "パーティメンバー"),
                LangText("角色卡", "キャラカード"),
                LangText("详细编辑", "詳細編集"),
            };
            _cPager.PageCount = 3;
            _cPager.PageIndex = _cPage = Math.Max(0, Math.Min(2, _cPage));
            _cPager.SetBounds(pad, Ui.S(6), W - pad * 2, pagerH);
            _cPager.BringToFront();
            int top = Ui.S(6) + pagerH + Ui.S(6);
            int areaW = W - pad * 2;
            int areaH = Math.Max(Ui.S(120), H - top - Ui.S(8));
            int page = _cPage;
            _cRosterCard.Visible = page == 0;
            _cLeft.Visible = page == 1;
            _cContentCard.Visible = page == 2;
            if (page == 0)
            {
                int rh = Math.Min(areaH, Ui.S(198));
                _cRosterCard.SetBounds(pad, top, areaW, rh);
                LayoutCharacterRosterCompact(areaW);
            }
            else if (page == 1)
            {
                _cLeft.SetBounds(pad, top, areaW, areaH);
                LayoutCharacterLeftCompact(areaW, areaH);
            }
            else
            {
                _cContentCard.SetBounds(pad, top, areaW, areaH);
                LayoutCharacterContentCompact(areaW, areaH);
            }
        }

        private void LayoutCharacterRosterCompact(int w)
        {
            _cRosterTitle.SetBounds(Ui.S(16), Ui.S(11), Ui.S(160), Ui.S(18));
            _cRosterHint.SetBounds(Math.Max(Ui.S(40), w - Ui.S(16) - Ui.S(210)), Ui.S(11), Ui.S(210), Ui.S(18));
            _cRosterLine.SetBounds(Ui.S(16) + Ui.S(104), Ui.S(20), Math.Max(10, w - Ui.S(32) - Ui.S(104) - Ui.S(218)), 1);
            int cw = Math.Max(Ui.S(80), (w - Ui.S(32) - Ui.S(27)) / 4);
            for (int i = 0; i < 7; i++)
            {
                int col = i % 4, row = i / 4;
                _cCards[i].SetBounds(Ui.S(16) + col * (cw + Ui.S(9)), Ui.S(42) + row * (Ui.S(58) + Ui.S(8)), cw, Ui.S(58));
            }
            _cRosterInfo.SetBounds(Ui.S(16) + 3 * (cw + Ui.S(9)), Ui.S(42) + (Ui.S(58) + Ui.S(8)), cw, Ui.S(58));
            _cRosterCard.Height = Ui.S(42) + 2 * (Ui.S(58) + Ui.S(8)) + Ui.S(12);
        }

        private void LayoutCharacterLeftCompact(int w, int h)
        {
            _cHeader.SetBounds(0, 0, w, Ui.S(72));
            if (_cBtnPortrait != null)
            {
                int pw = Math.Max(Ui.S(76), _cBtnPortrait.PreferredWidth(22));
                _cBtnPortrait.SetBounds(w - Ui.S(14) - pw, Ui.S(40), pw, Ui.S(23));
                _cHeader.ChipsRightPad = pw + Ui.S(22);
            }
            _cLeftTabs.SetBounds(0, Ui.S(72), w, Ui.S(32));
            int footH = Ui.S(44);
            int bodyY = Ui.S(104);
            int bodyH = Math.Max(Ui.S(80), h - bodyY - footH);
            _cLeftBody.SetBounds(0, bodyY, w, bodyH);
            _cBasicPane.SetBounds(0, 0, w, bodyH);
            _cCombatPane.SetBounds(0, 0, w, bodyH);

            int rowY = Ui.S(4);
            int topRowH = Ui.S(28);
            int trH = Ui.S(34);
            int trY = bodyH - trH;
            int lvCapW = Math.Max(Ui.S(30), Ui.TextWidth(_cCapLv.Text ?? "", _cCapLv.Font) + Ui.S(4));
            _cCapLv.SetBounds(Ui.S(16), rowY, lvCapW, topRowH);
            int lvX = Ui.S(16) + lvCapW + Ui.S(4);
            _cFldLevel.SetBounds(lvX, rowY, Ui.S(78), topRowH);
            PlaceNumberInHost(_cFldLevel, numLevel, Ui.S(10), Ui.S(8));
            int expLabelX = lvX + Ui.S(78) + Ui.S(10);
            int expCapW = Math.Max(Ui.S(30), Ui.TextWidth(_cCapExp.Text ?? "", _cCapExp.Font) + Ui.S(4));
            _cCapExp.SetBounds(expLabelX, rowY, expCapW, topRowH);
            int expX = expLabelX + expCapW + Ui.S(4);
            int expW = Math.Max(Ui.S(60), w - expX - Ui.S(16));
            _cFldExp.SetBounds(expX, rowY, expW, topRowH);
            PlaceNumberInHost(_cFldExp, numExp, Ui.S(10), Ui.S(8));
            int abY = rowY + topRowH + Ui.S(2);
            int abH = Math.Max(0, trY - abY - Ui.S(2));
            if (abH >= Ui.S(176))
            {
                _cAbility.Visible = true;
                _cAbility.SetBounds(Ui.S(16), abY, w - Ui.S(32), abH);
            }
            else _cAbility.Visible = false;

            _cLineTitle.SetBounds(0, trY, w, 1);
            int titleCapW = Math.Max(Ui.S(54), Ui.TextWidth(_cTitleCap.Text ?? "", _cTitleCap.Font) + Ui.S(4));
            _cTitleCap.SetBounds(Ui.S(16), trY + Ui.S(4), titleCapW, Ui.S(28));
            int chBtn = Math.Max(Ui.S(52), btnTitleChange.PreferredWidth(18));
            int titleX = Ui.S(16) + titleCapW + Ui.S(6);
            lblTitle.SetBounds(titleX, trY + Ui.S(4), Math.Max(Ui.S(40), w - titleX - Ui.S(16) - chBtn - Ui.S(6)), Ui.S(28));
            btnTitleChange.SetBounds(w - Ui.S(16) - chBtn, trY + Ui.S(6), chBtn, Ui.S(26));
            FitTitleFont();

            int colW = (w - Ui.S(32) - Ui.S(10)) / 2;
            // 战斗属性 4 行必须停在底部「当前称号」行之上（trY），否则 OVL/杀敌数两行被标题行盖住无法编辑
            int combatAvail = Math.Max(Ui.S(120), trY - rowY - Ui.S(2));
            int rowStep = Math.Max(Ui.S(36), Math.Min(Ui.S(56), combatAvail / 4));
            int fieldH = Math.Max(Ui.S(22), Math.Min(Ui.S(34), rowStep - Ui.S(18)));
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                int x = Ui.S(16) + col * (colW + Ui.S(10));
                int y = rowY + row * rowStep;
                _cCombatCaptions[i].SetBounds(x, y, colW, Ui.S(15));
                _cCombatFields[i].SetBounds(x, y + Ui.S(16), colW, fieldH);
                PlaceNumberInHost(_cCombatFields[i], FindNumberInHost(_cCombatFields[i]), Ui.S(10), Ui.S(5));
            }

            _cFoot.SetBounds(0, h - footH, w, footH);
            _cFootLine.SetBounds(0, 0, w, 1);
            int discW = Math.Max(Ui.S(56), _cBtnDiscard.PreferredWidth(22));
            int saveW = Math.Max(Ui.S(112), _cBtnSave.PreferredWidth(24));
            _cBtnSave.SetBounds(w - Ui.S(16) - saveW, Ui.S(5), saveW, Ui.S(32));
            _cBtnDiscard.SetBounds(w - Ui.S(16) - saveW - Ui.S(7) - discW, Ui.S(5), discW, Ui.S(32));
            int hintW = Math.Max(0, _cBtnDiscard.Left - Ui.S(10) - Ui.S(16));
            _cFootHint.Visible = hintW >= Ui.S(120);
            if (_cFootHint.Visible) _cFootHint.SetBounds(Ui.S(16), Ui.S(3), hintW, Ui.S(36));
        }

        private void LayoutCharacterContentCompact(int w, int h)
        {
            _cSubTabs.Gap = 16; _cSubTabs.PadLeft = 14;
            _cSubTabs.SetBounds(0, 0, w, Ui.S(42));
            _cSubTabs.Invalidate();
            int eqAllW = Math.Max(Ui.S(96), btnGetAllEquip.PreferredWidth(20));
            btnGetAllEquip.SetBounds(w - Ui.S(14) - eqAllW, Ui.S(6), eqAllW, Ui.S(30));
            int hostH = Math.Max(Ui.S(80), h - Ui.S(42));
            _cContentHost.SetBounds(0, Ui.S(42), w, hostH);
            ClipToCardInterior(_cSubTabs, true);
            ClipToCardInterior(_cContentHost);
            int PW = w, PH = hostH;
            for (int i = 0; i < _cPanes.Length; i++) _cPanes[i].SetBounds(0, 0, PW, PH);
            LayoutStatsPane(PW, PH);
            LayoutEquipPane(PW, PH);
            LayoutArtesPane(PW, PH);
            LayoutAdPane(PW, PH);
            LayoutTitlePane(PW, PH);
            LayoutCookingPane(PW, PH);
            LayoutFsPane(PW, PH);
            LayoutRadarPane(PW, PH);
        }

        /// <summary>称号文本过长时逐步缩小字体，尽量完整显示英文长称号。</summary>
        private void FitTitleFont()
        {
            if (lblTitle == null) return;
            int w = Math.Max(Ui.S(30), lblTitle.Width - Ui.S(2));
            string t = lblTitle.Text ?? "";
            float[] sizes = { 13.5f, 13f, 12.5f, 12f, 11.5f, 11f, 10.5f, 10f, 9.5f };
            foreach (float sz in sizes)
            {
                var f = Ui.Font(sz, true);
                if (Ui.TextWidth(t, f) <= w) { lblTitle.Font = f; return; }
            }
            lblTitle.Font = Ui.Font(9.5f, true);
        }

        /// <summary>术技使用次数列表：按当前可见标签宽度统一选字号，避免英文长名被省略号截断。</summary>
        private void FitArteUsageLabels()
        {
            if (lblArteUsage == null) return;
            float[] sizes = { 12f, 11.5f, 11f, 10.5f, 10f, 9.5f };
            float best = 9.5f;
            foreach (float sz in sizes)
            {
                var f = Ui.Font(sz, false);
                bool ok = true;
                foreach (var lbl in lblArteUsage)
                {
                    if (lbl == null || string.IsNullOrEmpty(lbl.Text)) continue;
                    int w = Math.Max(Ui.S(20), lbl.Width - Ui.S(2));
                    if (Ui.TextWidth(lbl.Text, f) > w) { ok = false; break; }
                }
                if (ok) { best = sz; break; }
            }
            var lf = Ui.Font(best, false);
            var nf = Ui.Font(Math.Max(9.5f, best - 0.5f), true, true);
            for (int i = 0; i < 25; i++)
            {
                if (lblArteUsage[i] != null) lblArteUsage[i].Font = lf;
                if (_cArteUsagePanels[i] != null)
                {
                    var num = FindNumberInHost(_cArteUsagePanels[i]);
                    if (num != null) num.Font = nf;
                }
            }
        }

        private void LayoutStatsPane(int PW, int PH)
        {
            int leftW2 = Math.Min(Ui.S(398), PW / 2);
            int rightX = leftW2 + Ui.S(22);
            int rightW = PW - rightX - Ui.S(18);

            _cStatsBaseCap.SetBounds(Ui.S(18), Ui.S(14), Ui.S(140), Ui.S(18));
            int jumpW = Math.Max(Ui.S(82), _cRadarJumpBtn.PreferredWidth(18));
            int jumpX = leftW2 - jumpW;
            _cRadarJumpBtn.SetBounds(jumpX, Ui.S(6), jumpW, Ui.S(28));
            _cStatsBaseLine.SetBounds(Ui.S(18) + Ui.S(88), Ui.S(23),
                Math.Max(10, jumpX - Ui.S(8) - (Ui.S(18) + Ui.S(88))), 1);
            int baseCapW = Ui.S(90);
            for (int i = 0; i < 5; i++)
            {
                int w = Ui.TextWidth(_cBaseCaps[i].Text, _cBaseCaps[i].Font) + Ui.S(6);
                if (w > baseCapW) baseCapW = w;
            }
            // 5 行基础数值 + 状态（CHAR_STATUS 7 个勾选：按文字宽度流式排布，中/日 4+3、英文 3+4）
            // 状态区宽度与行数先算出来，再据此压缩上方行距，保证最小窗口高度下也不越界
            int stCapW = Math.Max(Ui.S(30), Ui.TextWidth(_cStatusCap.Text ?? "", _cStatusCap.Font) + Ui.S(6));
            int chipsX = Ui.S(18) + stCapW + Ui.S(8);
            int chipsW = Math.Max(Ui.S(160), leftW2 - chipsX);
            Font stFont;
            int[] stItemW, stSlotW;
            int stRows;
            PlanStatusChips(chipsW, out stFont, out stItemW, out stSlotW, out stRows);
            int stRowH = Ui.S(24);
            int statusH = Ui.S(4) + Math.Max(2, stRows) * stRowH;
            int rowStep = Ui.S(48);
            if (Ui.S(46) + 5 * rowStep + statusH > PH)
                rowStep = Math.Max(Ui.S(34), (PH - Ui.S(46) - statusH) / 5);
            int baseFx = Ui.S(18) + baseCapW + Ui.S(6);
            for (int i = 0; i < 5; i++)
            {
                int y = Ui.S(46) + i * rowStep;
                _cBaseCaps[i].SetBounds(Ui.S(18), y, baseCapW, Ui.S(34));
                _cBaseFields[i].SetBounds(baseFx, y, Math.Max(Ui.S(100), leftW2 - baseFx), Ui.S(34));
                PlaceNumberInHost(_cBaseFields[i], FindNumberInHost(_cBaseFields[i]), Ui.S(10), Ui.S(8));
            }
            int sy = Ui.S(46) + 5 * rowStep;
            _cStatusCap.SetBounds(Ui.S(18), sy + Ui.S(2), stCapW, Ui.S(22));
            int cx = chipsX, cy = sy + Ui.S(2);
            for (int i = 0; i < _cStatusChk.Length; i++)
            {
                var chk = _cStatusChk[i];
                if (chk == null) continue;
                if (cx > chipsX && cx - chipsX + stSlotW[i] > chipsW) { cx = chipsX; cy += stRowH; }
                chk.Font = stFont;
                chk.SetBounds(cx, cy, stItemW[i], Ui.S(22));
                cx += stSlotW[i];
            }

            _cStatsGrowthCap.SetBounds(rightX, Ui.S(14), Ui.S(200), Ui.S(18));
            _cStatsGrowthLine.SetBounds(rightX + Ui.S(116), Ui.S(23), Math.Max(10, rightW - Ui.S(116)), 1);
            chkLevelGrowth.SetBounds(rightX, Ui.S(38), rightW, Ui.S(34));
            int gw = (rightW - Ui.S(12)) / 2;
            int gp = PH < Ui.S(366) ? Ui.S(40) : Ui.S(46);
            for (int i = 0; i < 8; i++)
            {
                int col = i % 2, row = i / 2;
                int x = rightX + col * (gw + Ui.S(12));
                int y = Ui.S(82) + row * gp;
                _cGrowCapLabels[i].SetBounds(x, y, Ui.S(52), gp - Ui.S(6));
                _cGrowFlds[i].SetBounds(x + Ui.S(54), y, gw - Ui.S(54), Math.Min(Ui.S(32), gp - Ui.S(6)));
                PlaceNumberInHost(_cGrowFlds[i], FindNumberInHost(_cGrowFlds[i]), Ui.S(8), Ui.S(6));
            }
            int hintY = Ui.S(82) + 4 * gp + Ui.S(8);
            _cStatsHint.SetBounds(rightX, hintY, rightW, Math.Max(Ui.S(34), PH - hintY - Ui.S(6)));
        }

        /// <summary>
        /// 规划状态勾选框的流式排布（只计算不排版）：按文字宽度换行，优先 11.5px 两行；
        /// 英文长词放不下时逐级缩小字号，仍超过两行则返回最少行数方案（最多 3 行，布局侧据此压缩行距）。
        /// </summary>
        private void PlanStatusChips(int width, out Font font, out int[] itemW, out int[] slotW, out int rows)
        {
            int n = _cStatusChk.Length;
            int boxGap = Ui.S(24);   // 勾选框 2+16+7（与 UiSwitch.CheckStyle 绘制一致）
            int gap = Ui.S(6);
            int extra = Ui.S(2);
            float[] sizes = { 11.5f, 11f, 10.5f, 10f, 9.5f, 9f };

            Font bestFont = null;
            int[] bestItem = null, bestSlot = null;
            int bestRows = int.MaxValue;
            for (int s = 0; s < sizes.Length; s++)
            {
                var f = Ui.Font(sizes[s], false);
                var iw = new int[n];
                var sw = new int[n];
                int r = 1, cur = 0;
                bool fits = true;
                for (int i = 0; i < n; i++)
                {
                    string txt = _cStatusChk[i] != null ? (_cStatusChk[i].Text ?? "") : "";
                    iw[i] = boxGap + Ui.TextWidth(txt, f) + extra;
                    sw[i] = iw[i] + gap;
                    if (sw[i] > width) { fits = false; break; }
                    if (i > 0 && cur + sw[i] > width) { r++; cur = 0; }
                    cur += sw[i];
                }
                if (!fits) continue;
                if (r <= 2) { font = f; itemW = iw; slotW = sw; rows = r; return; }
                if (r < bestRows) { bestRows = r; bestFont = f; bestItem = iw; bestSlot = sw; }
            }
            if (bestFont != null)
            {
                font = bestFont; itemW = bestItem; slotW = bestSlot; rows = bestRows;
                return;
            }
            // 兜底（理论到不了）：最小字号逐项排，超宽项允许省略号
            var bf = Ui.Font(9f, false);
            font = bf; itemW = new int[n]; slotW = new int[n]; rows = 1;
            int c2 = 0;
            for (int i = 0; i < n; i++)
            {
                string txt = _cStatusChk[i] != null ? (_cStatusChk[i].Text ?? "") : "";
                itemW[i] = Math.Min(width, boxGap + Ui.TextWidth(txt, bf) + extra);
                slotW[i] = itemW[i] + gap;
                if (i > 0 && c2 + slotW[i] > width) { rows++; c2 = 0; }
                c2 += slotW[i];
            }
        }

        private void LayoutEquipPane(int PW, int PH)
        {
            // 提示条高度按当前语言文字实测算（英文提示折 3 行，固定 40/48px 会裁掉末行）
            int noteW = Math.Max(Ui.S(120), PW - Ui.S(24));
            int noteH = _cEquipNote != null ? _cEquipNote.PreferredHeight(noteW) : Ui.S(40);
            if (noteH < Ui.S(40)) noteH = Ui.S(40);
            // 至少为 5 行保留 44px；极端矮窗口下优先不压叠（正常最小窗口 640×301 下实测高度远小于上限）
            int maxNoteH = Math.Max(Ui.S(40), PH - Ui.S(4) - 5 * Ui.S(44) - Ui.S(8));
            if (noteH > maxNoteH) noteH = maxNoteH;
            int rowH = Math.Max(Ui.S(44), Math.Min(Ui.S(64), (PH - noteH - Ui.S(16) - Ui.S(4)) / 5));
            for (int i = 0; i < 5; i++)
            {
                int y = Ui.S(4) + i * rowH;
                int chW = Math.Max(Ui.S(54), btnEquipChange[i].PreferredWidth(18));
                _cEquipRows[i].DrawBottomLine = i < 4;
                // 行视图右侧留出「更改」按钮位置，长装备名不会压到按钮
                _cEquipRows[i].SetBounds(Ui.S(10), y, PW - Ui.S(36) - chW, rowH);
                btnEquipChange[i].SetBounds(PW - Ui.S(18) - chW, y + (rowH - Ui.S(28)) / 2, chW, Ui.S(28));
                btnEquipChange[i].BringToFront();
            }
            _cEquipNote.SetBounds(Ui.S(12), PH - Ui.S(8) - noteH, PW - Ui.S(24), noteH);
        }

        private void LayoutArtesPane(int PW, int PH)
        {
            int leftW2 = Math.Min(Ui.S(390), PW / 2);
            _cArteShortCap.SetBounds(Ui.S(18), Ui.S(12), Ui.S(140), Ui.S(18));
            _cArtesLine.SetBounds(Ui.S(18) + Ui.S(88), Ui.S(21), Math.Max(10, leftW2 - Ui.S(18) - Ui.S(88)), 1);
            int sp = PH < Ui.S(372) ? Ui.S(32) : Ui.S(38);
            for (int i = 0; i < 4; i++)
            {
                int y = Ui.S(36) + i * sp;
                lblArte[i].SetBounds(Ui.S(18), y, leftW2 - Ui.S(18) - Ui.S(60), sp - Ui.S(2));
                btnArteChange[i].SetBounds(leftW2 - Ui.S(56), y + (sp - Ui.S(28)) / 2, Ui.S(52), Ui.S(28));
            }
            int learnY = Ui.S(36) + 4 * sp + Ui.S(2);
            _cArteLearnCap.SetBounds(Ui.S(18), learnY, Ui.S(160), Ui.S(18));
            _cArteLearnLine.SetBounds(Ui.S(18) + Ui.S(100), learnY + Ui.S(9), Math.Max(10, leftW2 - Ui.S(18) - Ui.S(100)), 1);
            int listY = learnY + Ui.S(24);
            int btnRowH = Ui.S(42);
            int listH = Math.Max(Ui.S(56), PH - listY - btnRowH - Ui.S(4));
            clbArteLearned.SetBounds(Ui.S(14), listY, leftW2 - Ui.S(22), listH);
            int arteBtnY = PH - btnRowH + Ui.S(2);
            int abX = Ui.S(18);
            if (_cArteAll != null)
            {
                int w = Math.Max(Ui.S(62), _cArteAll.PreferredWidth(22));
                _cArteAll.SetBounds(abX, arteBtnY, w, Ui.S(28));
                abX += w + Ui.S(6);
            }
            if (_cArteNone != null)
            {
                int w = Math.Max(Ui.S(62), _cArteNone.PreferredWidth(22));
                _cArteNone.SetBounds(abX, arteBtnY, w, Ui.S(28));
            }

            // 右：使用次数（自适应 2 列/1 列，并放进可滚动面板，保证任何尺寸下名称完整）
            int rx = leftW2 + Ui.S(24);
            int rw2 = PW - rx - Ui.S(16);
            _cArteUsageCap.SetBounds(rx, Ui.S(12), Ui.S(140), Ui.S(18));
            if (_cArteUsageScroll != null)
            {
                int sy = Ui.S(38);
                _cArteUsageScroll.SetBounds(rx, sy, rw2, Math.Max(Ui.S(56), PH - sy - Ui.S(4)));
                _cArteUsageScroll.AutoScrollMinSize = Size.Empty;
                int viewH = _cArteUsageScroll.ClientSize.Height;
                int innerW = Math.Max(Ui.S(100), rw2 - Ui.S(22));   // 预留竖滚动条宽度，避免横向滚动
                int cols = innerW >= Ui.S(280) ? 2 : 1;
                int rows = (25 + cols - 1) / cols;
                int colGap = Ui.S(8);
                int colW = (innerW - colGap * (cols - 1)) / cols;
                int rowH = cols == 1
                    ? Ui.S(26)
                    : Math.Max(Ui.S(20), Math.Min(Ui.S(26), viewH / Math.Max(1, rows)));
                int contentH = rows * rowH + Ui.S(4);
                if (contentH > viewH) _cArteUsageScroll.AutoScrollMinSize = new Size(0, contentH);
                int fw = Math.Min(Ui.S(48), Math.Max(Ui.S(38), colW - Ui.S(56)));
                int fh = Math.Min(Ui.S(24), rowH - Ui.S(2));
                for (int i = 0; i < 25; i++)
                {
                    int col = i / rows, row = i % rows;
                    int x = col * (colW + colGap);
                    int y = row * rowH;
                    var lbl = lblArteUsage[i];
                    var pnl = _cArteUsagePanels[i];
                    lbl.SetBounds(x, y, colW - fw - Ui.S(3), rowH - Ui.S(1));
                    bool hasText = !string.IsNullOrEmpty(lbl.Text);
                    pnl.Visible = hasText;
                    pnl.SetBounds(x + colW - fw, y + Ui.S(1), fw, fh);
                    var num = FindNumberInHost(pnl);
                    PlaceNumberInHost(pnl, num, Ui.S(5), Ui.S(3));
                }
                FitArteUsageLabels();
            }
        }

        private void LayoutAdPane(int PW, int PH)
        {
            _cAdCap.SetBounds(Ui.S(18), Ui.S(14), Ui.S(280), Ui.S(18));
            int searchW = Math.Min(Ui.S(230), Math.Max(Ui.S(150), PW / 3));
            int searchX = PW - Ui.S(18) - searchW;
            _cAdLine.SetBounds(Ui.S(18) + Ui.S(164), Ui.S(23), Math.Max(10, searchX - Ui.S(12) - (Ui.S(18) + Ui.S(164))), 1);
            if (_adSearchHost != null)
            {
                _adSearchHost.SetBounds(searchX, Ui.S(8), searchW, Ui.S(32));
                UiDialogKit.PlaceSearchInHost(_adSearchHost, txtAdSkillSearch);
                _adSearchHost.BringToFront();
            }
            int top = Ui.S(46);
            int btnH = Ui.S(30);
            int listH = Math.Max(Ui.S(80), PH - top - btnH - Ui.S(18));
            clbADSkills.SetBounds(Ui.S(12), top, PW - Ui.S(24), listH);
            int by = PH - btnH - Ui.S(10);
            int adX = Ui.S(18);
            int adSelW = Math.Max(Ui.S(66), btnADSelectAll.PreferredWidth(22));
            int adDesW = Math.Max(Ui.S(66), btnADDeselectAll.PreferredWidth(22));
            int adLrnW = Math.Max(Ui.S(74), btnADLearnAll.PreferredWidth(22));
            btnADSelectAll.SetBounds(adX, by, adSelW, btnH); adX += adSelW + Ui.S(8);
            btnADDeselectAll.SetBounds(adX, by, adDesW, btnH); adX += adDesW + Ui.S(8);
            btnADLearnAll.SetBounds(adX, by, adLrnW, btnH);
        }

        private void LayoutTitlePane(int PW, int PH)
        {
            int titleAllW = Math.Max(Ui.S(104), btnTitleOpenAll.PreferredWidth(22));
            _cTitleCapPane.SetBounds(Ui.S(18), Ui.S(14), Ui.S(240), Ui.S(18));
            _cTitleLine.SetBounds(Ui.S(18) + Ui.S(152), Ui.S(23), Math.Max(10, PW - Ui.S(36) - Ui.S(152) - titleAllW - 8), 1);
            btnTitleOpenAll.SetBounds(PW - Ui.S(18) - titleAllW, Ui.S(8), titleAllW, Ui.S(30));
            clbTitles.SetBounds(Ui.S(12), Ui.S(44), PW - Ui.S(24), Math.Max(Ui.S(80), PH - Ui.S(44) - Ui.S(10)));
        }

        private void BuildRadarPane()
        {
            // 不再单独占一个选项卡：作为属性页内的覆盖层，从「属性雷达」按钮跳转进入
            _cRadarPane = new Panel { BackColor = Color.White, Visible = false };
            _cStatsPane.Controls.Add(_cRadarPane);
            _cRadarInfo = new UiRadarInfoPanel { BackColor = Color.White, CoreEditable = true };
            _cRadarInfo.CoreClicked += OnRadarCoreClicked;
            _cRadarPane.Controls.Add(_cRadarInfo);
            _cRadarChart = new UiRadarChart { BackColor = Color.White }; // 只读：显示当前响律符每级成长（同游戏响律符界面）
            _cRadarPane.Controls.Add(_cRadarChart);
            _cRadarBackBtn = new UiButton
            {
                Text = LangText("返回属性", "基本値に戻る"),
                Kind = UiButtonKind.Soft,
                BackColor = Color.White,
                Font = Ui.Font(11.5f, true),
            };
            _cRadarBackBtn.Click += (s, e) => ShowRadarView(false);
            _cRadarPane.Controls.Add(_cRadarBackBtn);
            _cRadarBackBtn.BringToFront();
            _cRadarPane.BringToFront();
        }

        private void ShowRadarView(bool show)
        {
            if (_cRadarPane == null) return;
            _cRadarVisible = show;
            _cRadarPane.Visible = show;
            if (show)
            {
                _cRadarPane.BringToFront();
                RefreshRadarPane();
            }
        }

        /// <summary>能力雷达页：点击「当前响律符」名称更换響律符（走 EquipService：不扣背包、全队唯一、自动补背包 1）。</summary>
        private void OnRadarCoreClicked()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = cmbCharSelect != null ? cmbCharSelect.SelectedIndex + 1 : 1;
            if (idx < 1 || idx > 7) return;
            int cur = EquipService.GetSlotId(_saveData, idx, EquipService.SlotCore);
            using (var dlg = new EquipSelectForm(idx, EquipService.SlotCore, cur, _saveData))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.SelectedEquipId < 0) return;
                var res = EquipService.ChangeEquipment(_saveData, idx, EquipService.SlotCore, dlg.SelectedEquipId, requireOwned: false);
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
                        default:
                            msg = LangText("装备修改失败。", "装備の変更に失敗しました。");
                            break;
                    }
                    MessageBox.Show(msg, LangText("提示", "情報"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                RefreshCharFields();          // 内含 RefreshCharacterSummary → RefreshRadarPane（刷新图表/名称/左列）
                try { RefreshRadarPane(); } catch { }
                try { RefreshItemsTab(); } catch { }
            }
        }

        private void LayoutRadarPane(int PW, int PH)
        {
            if (_cRadarPane != null) _cRadarPane.SetBounds(0, 0, PW, PH);
            int infoW = Math.Min(Ui.S(238), Math.Max(Ui.S(190), PW * 34 / 100));
            int padX = Ui.S(18);
            int padY = Ui.S(16);
            if (_cRadarInfo != null)
                _cRadarInfo.SetBounds(padX, padY, infoW, Math.Max(Ui.S(160), PH - padY - Ui.S(10)));
            if (_cRadarChart != null)
            {
                int cx = padX + infoW + Ui.S(12);
                int cw = Math.Max(Ui.S(200), PW - cx - padX);
                _cRadarChart.SetBounds(cx, Ui.S(22), cw, Math.Max(Ui.S(200), PH - Ui.S(28)));
            }
            if (_cRadarBackBtn != null)
            {
                int bw = Math.Max(Ui.S(82), _cRadarBackBtn.PreferredWidth(18));
                _cRadarBackBtn.SetBounds(PW - padX - bw, Ui.S(8), bw, Ui.S(30));
                _cRadarBackBtn.BringToFront();
            }
        }

        /// <summary>刷新能力雷达页：读取游戏状态界面同源的六项能力（物攻/物防/谱攻/谱防/敏捷/成长）与当前响律符。</summary>
        private void RefreshRadarPane()
        {
            if (_cRadarChart == null || _cRadarInfo == null) return;
            string[] names =
            {
                Lang.T("物攻", "物攻"), Lang.T("物防", "物防"), Lang.T("谱攻", "譜攻"),
                Lang.T("谱防", "譜防"), Lang.T("敏捷", "敏捷"), Lang.T("成长", "成長")
            };
            long[] totals = new long[6];
            long[] bases = new long[6];
            long[] bonuses = new long[6];
            int coreId = 0;
            bool has = _saveData != null && _saveData.Type == SaveType.ToaXxx;
            if (has)
            {
                int ci = cmbCharSelect != null ? cmbCharSelect.SelectedIndex + 1 : 1;
                if (ci < 1 || ci > 7) ci = 1;
                int b = _saveData.GetCharBaseOffset(ci);
                if (b != 0)
                {
                    try
                    {
                        long patk = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK);
                        long pdef = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF);
                        long fatk = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK);
                        long fdef = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FDEF);
                        long agi = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_AGI);
                        long growth = _saveData.ReadU16(b + SaveOffsets.CHAR_GROWTH_POINTS);
                        long bPatk = _saveData.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_PATK);
                        long bPdef = _saveData.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_PDEF);
                        long bFatk = _saveData.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_FATK);
                        long bFdef = _saveData.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_FDEF);
                        long bAgi = _saveData.ReadU16(b + SaveOffsets.CHAR_STAT_BONUS_AGI);
                        totals = new[] { patk, pdef, fatk, fdef, agi, growth };
                        bonuses = new[] { bPatk, bPdef, bFatk, bFdef, bAgi, 0L };
                        for (int i = 0; i < 5; i++) bases[i] = Math.Max(0, totals[i] - bonuses[i]);
                        bases[5] = growth;
                        coreId = _saveData.ReadKyouritsufu(ci);
                    }
                    catch { }
                }
            }
            string none = Lang.T("(无)", "(なし)");
            string coreName = coreId > 0 ? KyouritsufuDatabase.GetName(coreId) : none;
            if (string.IsNullOrEmpty(coreName)) coreName = none;
            int ringIdx = (coreId >= 92 && coreId <= 121) ? (coreId - 92) % 4 : 2;

            // 图形本身不是角色当前总值，而是"当前响律符"的六项每级成长值（游戏 sub_3D0F98 的响律符雷达）：
            // 轴序 物攻/物防/谱攻/谱防/敏捷/成长，半径=(v+1)*0.2，标签 +v；无核心时全 0 并显示 "--"。
            int[] coreGrowth = coreId > 0 ? CoreGrowthTable.GetVector(coreId) : new int[6];
            long[] chartVals = new long[6];
            for (int i = 0; i < 6; i++) chartVals[i] = coreGrowth[i];
            _cRadarChart.SetCoreGrowthData(names, chartVals, ringIdx, coreId <= 0);
            _cRadarInfo.SetData(Lang.T("能力雷达", "能力レーダー"), Lang.T("当前响律符", "現在の響律符"),
                coreName, names, bases, bonuses, has,
                LangText("点击响律符可更换；图为每级成长（+值）", "響律符をクリックで変更。図は成長値（＋）"));
        }

        // ============================================================
        // 角色页数据刷新
        // ============================================================
        /// <summary>切语言后重刷属性页那些从构建期文本复制出来的字段标题（战斗/基础/成长）。</summary>
        public void RefreshCharCaptions()
        {
            for (int i = 0; i < _cCombatCaptions.Count && i < CombatDefs.Length; i++)
            {
                _cCombatCaptions[i].Text = TrimColon(Lang.T(CombatDefs[i][2], CombatDefs[i][3]));
                _cCombatCaptions[i].Invalidate();
            }
            for (int i = 0; i < _cBaseCaps.Length && i < BaseDefs.Length; i++)
            {
                if (_cBaseCaps[i] == null) continue;
                _cBaseCaps[i].Text = TrimColon(Lang.T(BaseDefs[i][2], BaseDefs[i][3]));
                _cBaseCaps[i].Invalidate();
            }
            for (int i = 0; i < _cGrowCapLabels.Length && i < GrowDefs.Length; i++)
            {
                if (_cGrowCapLabels[i] == null) continue;
                _cGrowCapLabels[i].Text = Lang.T(GrowDefs[i][0], GrowDefs[i][1]);
                _cGrowCapLabels[i].Invalidate();
            }
            if (_cStatusCap != null)
            {
                _cStatusCap.Text = Lang.T("状态", "状態");
                _cStatusCap.Invalidate();
            }
            for (int i = 0; i < _cStatusChk.Length; i++)
            {
                var chk = _cStatusChk[i];
                if (chk == null) continue;
                chk.Text = Lang.T(CHAR_STATUS_NAMES_CN[i + 1], CHAR_STATUS_NAMES_JP[i + 1]);
                chk.Invalidate();
            }
        }

        private void RefreshCharacterSummary()
        {
            if (_cHeader == null) return;
            int ci = cmbCharSelect != null ? cmbCharSelect.SelectedIndex : 0;
            Image img = (_charPortraits != null && ci >= 0 && ci < 7) ? _charPortraits[ci] : null;
            string name = (cmbCharSelect != null && ci >= 0 && ci < cmbCharSelect.Items.Count) ? Convert.ToString(cmbCharSelect.Items[ci]) : "-";
            bool hasSave = _saveData != null && _saveData.Type == SaveType.ToaXxx;
            int charId = ci + 1;
            bool isLeader = false, inParty = false;
            if (hasSave)
            {
                try
                {
                    int ldr = _saveData.ReadU8(SaveOffsets.BODY_LEADER);
                    if (ldr < 1 || ldr > 7) ldr = 1;   // 0=默认卢克(1)
                    isLeader = ldr == charId;
                }
                catch { }
                try
                {
                    byte[] order = _saveData.ReadPartyOrder();
                    if (order != null) foreach (byte b in order) if (b == charId) inParty = true;
                }
                catch { }
            }
            var chips = new List<UiCharHeader.ChipInfo>();
            if (hasSave)
            {
                if (isLeader) chips.Add(new UiCharHeader.ChipInfo { Text = LangText("领队", "リーダー"), Bg = Ui.ChipLeadBg, Fg = Ui.ChipLeadFg });
                else if (inParty) chips.Add(new UiCharHeader.ChipInfo { Text = LangText("在队", "パーティ"), Bg = Ui.MintChip, Fg = Ui.MintChipText });
                chips.Add(new UiCharHeader.ChipInfo { Text = "Lv " + numLevel.Value.ToString("0"), Bg = Ui.ChipDarkBg, Fg = Color.White });
                string title = lblTitle != null ? lblTitle.Text : "";
                string none = LangText("(无)", "(なし)");
                if (!string.IsNullOrEmpty(title) && title != none)
                    chips.Add(new UiCharHeader.ChipInfo { Text = title, Bg = Ui.ChipPlainBg, Fg = Ui.ChipPlainFg });
            }
            int csState = ChecksumViewState();
            _cHeader.ValidState = csState;
            _cHeader.SetData(img, hasSave ? name : "-", ChecksumStateText(csState, false),
                hasSave, chips.ToArray());

            if (_cAbility != null)
            {
                long hp, tp, patk, pdef, fatk, fdef, agi, luck;
                ReadCharTotals(charId, out hp, out tp, out patk, out pdef, out fatk, out fdef, out agi, out luck);
                _cAbility.SetValues(hp, tp, patk, pdef, fatk, fdef, agi, luck);
            }
            try { RefreshRadarPane(); } catch { }
            if (_cArtesPane != null && _cArtesPane.Visible) SyncArteUsageVisibility();
            UpdateRosterCards();
        }

        /// <summary>「使用次数」的输入框宿主跟随对应标签的可见性（RefreshCharFields 会按角色术技数隐藏多余行）。</summary>
        private void SyncArteUsageVisibility()
        {
            if (lblArteUsage == null || _cArteUsagePanels == null) return;
            for (int i = 0; i < _cArteUsagePanels.Length && i < lblArteUsage.Length; i++)
            {
                var host = _cArteUsagePanels[i];
                if (host == null) continue;
                bool vis = lblArteUsage[i].Visible && !string.IsNullOrEmpty(lblArteUsage[i].Text);
                if (host.Visible != vis) host.Visible = vis;
                if (vis) host.BringToFront();
            }
        }

        /// <summary>
        /// 角色八项能力（合计值/最大值，与游戏状态画面同源）：
        /// HP=总HP(0x68) TP=总TP(0x6C) 物攻=0x70 物防=0x78 谱攻=0x74 谱防=0x7C 敏捷=0x80 幸运=0x84。
        /// ⚠旧实现误读 0x30..0x44（基础值×10）与 0x20/0x24（当前HP/TP），会把单位放大10倍且与雷达不一致。
        /// </summary>
        private void ReadCharTotals(int charId, out long hp, out long tp, out long patk, out long pdef, out long fatk, out long fdef, out long agi, out long luck)
        {
            hp = tp = patk = pdef = fatk = fdef = agi = luck = 0;
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx || charId < 1 || charId > 7) return;
            try
            {
                int b = _saveData.GetCharBaseOffset(charId);
                if (b == 0) return;
                hp = _saveData.ReadU32(b + SaveOffsets.CHAR_MAXHP_COPY);   // 总 HP
                tp = _saveData.ReadU32(b + SaveOffsets.CHAR_MAXTP_COPY);   // 总 TP
                patk = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PATK);  // 0x70 物攻总
                pdef = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_PDEF);  // 0x78 物防总
                fatk = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FATK);  // 0x74 谱攻总
                fdef = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_FDEF);  // 0x7C 谱防总
                agi = _saveData.ReadU32(b + SaveOffsets.CHAR_BASE_AGI);    // 0x80 敏捷总
                luck = _saveData.ReadU32(b + SaveOffsets.CHAR_LUCK_TOTAL); // 0x84 幸运总
            }
            catch { }
        }

        private void UpdateRosterCards()
        {
            if (_cCards == null || _cCards[0] == null) return;
            bool hasSave = _saveData != null && _saveData.Type == SaveType.ToaXxx;
            int leaderId = -1;
            bool[] inParty = new bool[8];
            if (hasSave)
            {
                try { leaderId = _saveData.ReadU8(SaveOffsets.BODY_LEADER); } catch { }
                if (leaderId < 1 || leaderId > 7) leaderId = 1;   // 0=默认卢克(1)
                try
                {
                    byte[] order = _saveData.ReadPartyOrder();
                    if (order != null) foreach (byte b in order) if (b >= 1 && b <= 7) inParty[b] = true;
                }
                catch { }
            }
            int selIdx = cmbCharSelect != null ? cmbCharSelect.SelectedIndex : -1;
            int partyCount = 0;
            for (int i = 1; i <= 7; i++) if (inParty[i]) partyCount++;
            for (int i = 0; i < 7; i++)
            {
                int charId = i + 1;
                int lv = 0;
                if (hasSave)
                {
                    try { lv = (int)(_saveData.ReadU32(_saveData.GetCharBaseOffset(charId) + SaveOffsets.CHAR_LEVEL) & 0xFF); } catch { }
                }
                string name = (cmbCharSelect != null && i < cmbCharSelect.Items.Count) ? Convert.ToString(cmbCharSelect.Items[i]) : "";
                Image img = (_charPortraits != null && i < _charPortraits.Length) ? _charPortraits[i] : null;
                string chip = ""; Color cbg = Ui.ChipMutedBg, cfg = Ui.ChipMutedFg;
                if (hasSave)
                {
                    if (leaderId == charId) { chip = LangText("领队", "リーダー"); cbg = Ui.ChipLeadBg; cfg = Ui.ChipLeadFg; }
                    else if (inParty[charId]) { chip = LangText("在队", "パーティ"); cbg = Ui.MintChip; cfg = Ui.MintChipText; }
                    else { chip = LangText("未入队", "未編成"); cbg = Ui.ChipMutedBg; cfg = Ui.ChipMutedFg; }
                }
                _cCards[i].SetData(img, name, lv, chip, cbg, cfg, i == selIdx);
            }
            if (_cRosterInfo != null)
            {
                if (hasSave)
                {
                    _cRosterInfo.SetText(
                        string.Format(LangText("队伍 {0} / 6", "パーティ {0} / 6"), partyCount),
                        string.Format(LangText("在队 {0} 人 · 未入队 {1} 人", "編成 {0} 人 · 未編成 {1} 人"), partyCount, Math.Max(0, 7 - partyCount)));
                }
                else _cRosterInfo.SetText(LangText("队伍 - / 6", "パーティ - / 6"), LangText("未加载存档", "セーブ未読み込み"));
            }
        }
    }
}
