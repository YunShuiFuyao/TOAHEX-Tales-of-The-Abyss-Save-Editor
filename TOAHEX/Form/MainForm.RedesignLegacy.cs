using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TOAHEX
{
    // 其余页面（背包/谱石/料理/剧情/Grade/TOASYS）的主题化：同一套令牌与控件，布局与已渲染的全局/角色页一致
    public partial class MainForm
    {
        private readonly List<UiSelect> _legacySelects = new List<UiSelect>();

        // 背包
        private UiCard _itToolCard, _itGridCard;
        private UiSelect _itCatSelect;
        private UiFieldPanel _itSearchField;
        private Label _itCatCap, _itSearchCap;
        // 谱石
        private Panel _fsGridCard, _fsMaxCard;
        private Label _fsMaxTitle;
        private readonly Label[] _fsMaxCaps = new Label[4];
        private readonly UiFieldPanel[] _fsMaxFields = new UiFieldPanel[4];
        // 料理
        private Panel _ckLeftCard, _ckRightCard;
        private Panel _ckMasteryScroll;
        private UiSelect _ckCharSelect;
        private Label _ckLeftTitle, _ckRightTitle, _ckCharCap;
        private readonly UiFieldPanel[] _ckFields = new UiFieldPanel[20];
        private readonly UiStarRating[] _ckStars = new UiStarRating[20];
        private readonly UiImageBox[] _ckIcons = new UiImageBox[20];
        private const int CookRowIconPx = 28;
        // 剧情
        private UiCard _stInfoCard1, _stInfoCard2, _stInfoCard3, _stAbilityCard, _stContentCard;
        private Label _stCap1, _stCap2, _stCap3, _stAbilTitle, _stHairItem;
        private UiTabStrip _stTabs;
        private Panel _stHost;
        private UiPager _stPager;
        private int _stPage;
        private UiPager _grPager;
        private int _grPage;
        private UiPager _sysPager;
        private int _sysPage;
        private readonly Panel[] _stPanes = new Panel[4];
        private UiSelect _stChapterSel, _stSidePageSel, _stSideOptionSel;
        private UiFieldPanel _stSearchField, _stSideSearchField;
        private Label _stChapterCap, _stSearchCap, _stBranchCap, _stSideSummaryCap, _stCustomCap;
        private Panel _stSideInfoHost;
        private readonly Label[] _stCustomCaps = new Label[6];
        private readonly UiFieldPanel[] _stCustomFields = new UiFieldPanel[6];
        // 商店（迪恩的店 + Grade商店）
        private UiTabStrip _shopTabs;
        private Panel _shopHost, _shopPaneDin, _shopPaneGrade;
        // Grade
        private UiCard _grBalanceCard, _grEffectCard;
        private Label _grBalCap, _grBalEditCap, _grEffTitle;
        private UiFieldPanel _grBalField;
        private Label _grNote;
        // TOASYS
        private readonly List<UiCard> _sysCards = new List<UiCard>();
        private UiCard _killsCard;
        private readonly List<UiSelect> _sysSelects = new List<UiSelect>();
        private readonly Dictionary<TextBox, UiFieldPanel> _legacyTextBoxes = new Dictionary<TextBox, UiFieldPanel>();

        private void BuildLegacyPages()
        {
            BuildItemsPage();
            BuildStoryPage();
            BuildShopPage();
            BuildToasysPages();
            // 料理/谱石已迁移到角色页子选项卡，不再作为顶层页签
            if (tabCooking != null) tabControl.TabPages.Remove(tabCooking);
            if (tabFSChamber != null) tabControl.TabPages.Remove(tabFSChamber);
        }

        // ============================================================
        // 公共小工具
        // ============================================================
        private UiSelect OverlayCombo(Control page, ComboBox cb, bool drawFrame = true, float fontPx = 12.5f, bool bold = true)
        {
            var sel = new UiSelect { DrawFrame = drawFrame, BackColor = Color.White, FontPx = fontPx, BoldFont = bold, Radius = 8 };
            sel.Bind(cb);
            page.Controls.Add(cb);
            cb.Visible = false;
            cb.TabStop = false;
            page.Controls.Add(sel);
            _legacySelects.Add(sel);
            return sel;
        }

        private UiFieldPanel WrapTextBox(TextBox tb, TabPage page, float fontPx = 12.5f)
        {
            var host = new UiFieldPanel { Radius = 8, FillColor = Color.White, BackColor = Color.White };
            host.Controls.Add(tb);
            tb.BorderStyle = BorderStyle.None;
            tb.Font = Ui.Font(fontPx, false);
            tb.ForeColor = Ui.Ink;
            tb.BackColor = Color.White;
            host.TrackFocus();
            page.Controls.Add(host);
            _legacyTextBoxes[tb] = host;
            return host;
        }

        private void PlaceTextInHost(UiFieldPanel host, TextBox tb, int padLeft, int padRight)
        {
            int nh = tb.PreferredHeight > 0 ? tb.PreferredHeight : Ui.S(22);
            tb.SetBounds(padLeft, Math.Max(Ui.S(2), (host.Height - nh) / 2), Math.Max(Ui.S(20), host.Width - padLeft - padRight), nh);
        }

        private static void UiListSkin(ListBox lb)
        {
            lb.BorderStyle = BorderStyle.None;
            lb.DrawMode = DrawMode.OwnerDrawFixed;
            lb.ItemHeight = Ui.S(30);
            lb.IntegralHeight = false;
            lb.BackColor = Color.White;
            lb.ForeColor = Ui.Ink;
            lb.Font = Ui.Font(12f);
            lb.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(lb.BackColor)) g.FillRectangle(b, e.Bounds);
                bool sel = (e.State & DrawItemState.Selected) != 0;
                if (sel) Ui.FillRound(g, new RectangleF(e.Bounds.X + 2, e.Bounds.Y + 1, e.Bounds.Width - 4, e.Bounds.Height - 2), Ui.SF(7), Ui.Hex("#EAF4EF"));
                string txt = Convert.ToString(lb.Items[e.Index]) ?? "";
                Ui.DrawTextEllipsis(g, txt, lb.Font, sel ? Ui.Ink : Ui.Hex("#2C3A33"),
                    new RectangleF(e.Bounds.X + Ui.SF(10), e.Bounds.Y, e.Bounds.Width - Ui.SF(16), e.Bounds.Height), Ui.LeftMid);
            };
            UiScrollSkin.Apply(lb);
        }

        private static Label FindLabelByBuildText(Control container, string buildText)
        {
            foreach (Control c in container.Controls)
            {
                var l = c as Label;
                if (l != null && l.Text == buildText) return l;
            }
            return null;
        }

        // ============================================================
        // 背包
        // ============================================================
        private void BuildItemsPage()
        {
            var page = tabItems;
            page.Controls.Clear();
            page.AutoScroll = false;

            _itToolCard = new UiCard(); page.Controls.Add(_itToolCard);
            _itGridCard = new UiCard(); page.Controls.Add(_itGridCard);

            _itCatCap = RLabel(LangText("类别筛选:", "カテゴリ:"), 12f, true, Ui.Label, Color.White);
            _itToolCard.Controls.Add(_itCatCap);
            _itCatSelect = OverlayCombo(page, cmbItemCategory, true, 12.5f, true);
            _itToolCard.Controls.Add(_itCatSelect);

            btnGetAllItems.Kind = UiButtonKind.Soft; btnGetAllItems.BackColor = Color.White; btnGetAllItems.Font = Ui.Font(12f, true);
            btnGetCategoryItems.Kind = UiButtonKind.Soft; btnGetCategoryItems.BackColor = Color.White; btnGetCategoryItems.Font = Ui.Font(12f, true);
            btnSaveBagState.Kind = UiButtonKind.Outline; btnSaveBagState.BackColor = Color.White; btnSaveBagState.Font = Ui.Font(12f, true);
            btnGetAllItems.Visible = btnGetCategoryItems.Visible = btnSaveBagState.Visible = true;
            _itToolCard.Controls.Add(btnGetAllItems); _itToolCard.Controls.Add(btnGetCategoryItems); _itToolCard.Controls.Add(btnSaveBagState);

            lblItemWheelHint.AutoSize = false; lblItemWheelHint.Font = Ui.Font(11f, false); lblItemWheelHint.ForeColor = Ui.Faint2; lblItemWheelHint.BackColor = Color.White;
            lblItemWheelHint.TextAlign = ContentAlignment.MiddleLeft;
            _itToolCard.Controls.Add(lblItemWheelHint);

            _itSearchCap = RLabel(LangText("搜索:", "検索:"), 12f, true, Ui.Label, Color.White);
            _itSearchCap.TextAlign = ContentAlignment.MiddleRight;
            _itToolCard.Controls.Add(_itSearchCap);
            _itSearchField = WrapTextBox(txtItemSearch, page, 12.5f);
            _itToolCard.Controls.Add(_itSearchField);

            dgvItems.Visible = true;
            UiGridSkin.Apply(dgvItems);
            UiScrollSkin.Apply(dgvItems);
            _itGridCard.Controls.Add(dgvItems);
        }

        private void LayoutItemsPage()
        {
            int W = tabItems.ClientSize.Width, H = tabItems.ClientSize.Height;
            if (W < 100) return;
            if (IsCompactLayout(W, H)) { LayoutItemsCompact(W, H); return; }
            lblItemWheelHint.Visible = true;
            int pad = Ui.S(14);
            int toolH = Ui.S(102);
            _itToolCard.SetBounds(pad, Ui.S(12), W - pad * 2, toolH);
            int gy = Ui.S(12) + toolH + Ui.S(14);
            _itGridCard.SetBounds(pad, gy, W - pad * 2, H - gy - Ui.S(10));

            int cx = Ui.S(16);
            int itCatW = Math.Max(Ui.S(64), Ui.TextWidth(_itCatCap.Text ?? "", _itCatCap.Font) + Ui.S(8));
            _itCatCap.SetBounds(cx, Ui.S(14), itCatW, Ui.S(34));
            _itCatSelect.SetBounds(cx + itCatW + Ui.S(4), Ui.S(14), Ui.S(170), Ui.S(34));
            int bw1 = Math.Max(Ui.S(116), btnGetAllItems.PreferredWidth(22));
            int bw2 = Math.Max(Ui.S(128), btnGetCategoryItems.PreferredWidth(22));
            int bw3 = Math.Max(Ui.S(116), btnSaveBagState.PreferredWidth(22));
            int bh = Ui.S(32);
            int bx = _itToolCard.Width - Ui.S(16);
            bx -= bw3; btnSaveBagState.SetBounds(bx, Ui.S(15), bw3, bh);
            bx -= Ui.S(8) + bw2; btnGetCategoryItems.SetBounds(bx, Ui.S(15), bw2, bh);
            bx -= Ui.S(8) + bw1; btnGetAllItems.SetBounds(bx, Ui.S(15), bw1, bh);
            lblItemWheelHint.SetBounds(Ui.S(16), Ui.S(60), Ui.S(460), Ui.S(28));
            int sfw = Ui.S(240);
            int itSearchW = Math.Max(Ui.S(40), Ui.TextWidth(_itSearchCap.Text ?? "", _itSearchCap.Font) + Ui.S(8));
            int sfX = _itToolCard.Width - Ui.S(16) - sfw;
            _itSearchCap.SetBounds(sfX - itSearchW - Ui.S(4), Ui.S(58), itSearchW, Ui.S(32));
            _itSearchField.SetBounds(sfX, Ui.S(58), sfw, Ui.S(32));
            PlaceTextInHost(_itSearchField, txtItemSearch, Ui.S(10), Ui.S(8));
            dgvItems.SetBounds(Ui.S(10), Ui.S(8), _itGridCard.Width - Ui.S(14), _itGridCard.Height - Ui.S(18));
        }

        /// <summary>小窗口：背包工具条改为三行（分类 / 操作按钮 / 搜索），表格占其余高度。</summary>
        private void LayoutItemsCompact(int W, int H)
        {
            int pad = Ui.S(10), toolH = Ui.S(138);
            _itToolCard.SetBounds(pad, Ui.S(6), W - pad * 2, toolH);
            int gy = Ui.S(6) + toolH + Ui.S(8);
            _itGridCard.SetBounds(pad, gy, W - pad * 2, Math.Max(Ui.S(80), H - gy - Ui.S(8)));
            int cx = Ui.S(14);
            int itCatW = Math.Max(Ui.S(56), Ui.TextWidth(_itCatCap.Text ?? "", _itCatCap.Font) + Ui.S(6));
            _itCatCap.SetBounds(cx, Ui.S(8), itCatW, Ui.S(32));
            _itCatSelect.SetBounds(cx + itCatW + Ui.S(4), Ui.S(8), Ui.S(160), Ui.S(32));
            int bh = Ui.S(30);
            int bw1 = Math.Max(Ui.S(100), btnGetAllItems.PreferredWidth(16));
            int bw2 = Math.Max(Ui.S(110), btnGetCategoryItems.PreferredWidth(16));
            int bw3 = Math.Max(Ui.S(100), btnSaveBagState.PreferredWidth(16));
            int bx = Ui.S(14);
            btnGetAllItems.SetBounds(bx, Ui.S(46), bw1, bh); bx += bw1 + Ui.S(6);
            btnGetCategoryItems.SetBounds(bx, Ui.S(46), bw2, bh); bx += bw2 + Ui.S(6);
            btnSaveBagState.SetBounds(bx, Ui.S(46), bw3, bh);
            lblItemWheelHint.Visible = false;
            int sfw = Math.Max(Ui.S(140), Math.Min(Ui.S(240), _itToolCard.Width - Ui.S(230)));
            int sfX = _itToolCard.Width - Ui.S(14) - sfw;
            int itSearchW = Math.Max(Ui.S(36), Ui.TextWidth(_itSearchCap.Text ?? "", _itSearchCap.Font) + Ui.S(8));
            _itSearchCap.SetBounds(sfX - itSearchW - Ui.S(4), Ui.S(84), itSearchW, Ui.S(30));
            _itSearchField.SetBounds(sfX, Ui.S(84), sfw, Ui.S(30));
            PlaceTextInHost(_itSearchField, txtItemSearch, Ui.S(10), Ui.S(8));
            dgvItems.SetBounds(Ui.S(8), Ui.S(8), _itGridCard.Width - Ui.S(16), _itGridCard.Height - Ui.S(16));
        }

        // ============================================================
        // 谱石（角色页子选项卡；角色跟随角色页当前选中角色）
        // ============================================================
        private void BuildFsPane()
        {
            var page = _cFsPane;
            if (page == null) return;
            page.Controls.Clear();

            _fsGridCard = new Panel { BackColor = Color.White }; page.Controls.Add(_fsGridCard);
            _fsMaxCard = new Panel { BackColor = Color.White }; page.Controls.Add(_fsMaxCard);

            UiGridSkin.Apply(dgvFSChamber);
            dgvFSChamber.Visible = true;
            _fsGridCard.Controls.Add(dgvFSChamber);
            UiScrollSkin.Apply(dgvFSChamber);

            _fsMaxTitle = RLabel(LangText("谱石最大值", "FSチャンバー最大値"), 14.5f, true, Ui.Ink, Color.White);
            _fsMaxCard.Controls.Add(_fsMaxTitle);
            string[] colorCn = { "赤", "青", "緑", "黄" };
            string[] colorJp = { "赤", "青", "緑", "黄" };
            for (int i = 0; i < 4; i++)
            {
                _fsMaxCaps[i] = RLabel(LangText(colorCn[i], colorJp[i]), 12f, true, Ui.Label, Color.White);
                _fsMaxCard.Controls.Add(_fsMaxCaps[i]);
                numFSChamberMax[i].Visible = true;
                _fsMaxFields[i] = HostNumber(numFSChamberMax[i], _fsMaxCard, Color.White, 13f, true, true, HorizontalAlignment.Left, 8);
            }
            btnFSAllMax.Kind = UiButtonKind.Primary; btnFSAllMax.BackColor = Color.White; btnFSAllMax.Font = Ui.Font(12.5f, true);
            btnFSAllReset.Kind = UiButtonKind.Outline; btnFSAllReset.BackColor = Color.White; btnFSAllReset.Font = Ui.Font(12.5f, true);
            btnFSAllMax.Visible = btnFSAllReset.Visible = true;
            _fsMaxCard.Controls.Add(btnFSAllMax); _fsMaxCard.Controls.Add(btnFSAllReset);
        }

        private void LayoutFsPane(int W, int H)
        {
            if (W < 100 || _fsGridCard == null) return;
            int pad = Ui.S(12);
            int cardW = W - pad * 2;
            int leftPad = Ui.S(14), rightPad = Ui.S(14);
            int groupGap = Ui.S(12), minGroupGap = Ui.S(6);
            int fieldNatW = Ui.S(66), fieldMinW = Ui.S(44);
            int ctrlH = Ui.S(32);

            // 按当前语言文字量取颜色标签宽度（英文 Yellow/Green 明显更宽）
            var capW = new int[4];
            int sumCap = 0;
            for (int i = 0; i < 4; i++)
            {
                capW[i] = Math.Max(Ui.S(28), Ui.TextWidth(_fsMaxCaps[i].Text ?? "", _fsMaxCaps[i].Font) + Ui.S(4));
                sumCap += capW[i];
            }
            int bwReset = Math.Max(Ui.S(92), btnFSAllReset.PreferredWidth(22));
            int bwMax = Math.Max(Ui.S(92), btnFSAllMax.PreferredWidth(22));
            int btnGap = Ui.S(8);
            int btnsW = bwMax + btnGap + bwReset;

            // 先给右侧按钮预留宽度，剩余空间排 4 组「标签+数字框」：
            // 空间足够保持 66px 数字框 + 12px 组间距；不足时依次压缩组间距（≥6px）与数字框宽度（≥44px）。
            int availForFields = cardW - leftPad - rightPad - btnsW - groupGap;
            int baseFields = sumCap + 4 * Ui.S(2);
            int fieldW = fieldNatW;
            int gap = groupGap;
            bool twoRows = false;
            if (baseFields + 4 * fieldW + 3 * gap > availForFields)
            {
                gap = minGroupGap;
                fieldW = Math.Max(fieldMinW, (availForFields - baseFields - 3 * gap) / 4);
                if (baseFields + 4 * fieldW + 3 * gap > availForFields)
                {
                    // 极窄窗口：单行放不下 → 字段与按钮分两行，卡片增高，避免任何遮叠
                    twoRows = true;
                    fieldW = fieldNatW;
                    gap = minGroupGap;
                    int availFull = cardW - leftPad - rightPad;
                    if (baseFields + 4 * fieldW + 3 * gap > availFull)
                        fieldW = Math.Max(Ui.S(30), (availFull - baseFields - 3 * gap) / 4);
                }
                else
                {
                    int rest = availForFields - baseFields - 4 * fieldW;
                    gap = Math.Max(minGroupGap, Math.Min(groupGap, rest / 3));
                }
            }

            int maxH = twoRows ? Ui.S(82 + 40) : Ui.S(82);
            int maxY = H - Ui.S(4) - maxH;
            int gy = Ui.S(4);
            _fsGridCard.SetBounds(pad, gy, cardW, Math.Max(Ui.S(40), maxY - gy - Ui.S(8)));
            _fsMaxCard.SetBounds(pad, maxY, cardW, maxH);

            dgvFSChamber.SetBounds(Ui.S(8), Ui.S(8), _fsGridCard.Width - Ui.S(16), _fsGridCard.Height - Ui.S(16));

            _fsMaxTitle.SetBounds(Ui.S(14), Ui.S(8), Ui.S(200), Ui.S(18));
            int fsX = leftPad;
            for (int i = 0; i < 4; i++)
            {
                _fsMaxCaps[i].SetBounds(fsX, Ui.S(36), capW[i], ctrlH);
                _fsMaxFields[i].SetBounds(fsX + capW[i] + Ui.S(2), Ui.S(36), fieldW, ctrlH);
                PlaceNumberInHost(_fsMaxFields[i], numFSChamberMax[i], Ui.S(9), Ui.S(6));
                fsX += capW[i] + Ui.S(2) + fieldW + gap;
            }
            int btnY = twoRows ? Ui.S(36) + ctrlH + Ui.S(8) : Ui.S(28);
            int btnX = twoRows ? leftPad : cardW - rightPad - btnsW;
            btnFSAllMax.SetBounds(btnX, btnY, bwMax, ctrlH);
            btnFSAllReset.SetBounds(btnX + bwMax + btnGap, btnY, bwReset, ctrlH);
        }

        // ============================================================
        // 料理（角色页子选项卡；角色跟随角色页当前选中角色）
        // ============================================================
        private void BuildCookingPane()
        {
            var page = _cCookingPane;
            if (page == null) return;
            var oldTitle = FindLabelByBuildText(tabCooking, LangText("料理列表（勾选表示已习得）:", "料理一覧（チェックで習得済み）:"));
            var oldMastery = FindLabelByBuildText(tabCooking, LangText("熟练度", "熟練度"));
            var oldCharCap = FindLabelByBuildText(tabCooking, LangText("角色:", "キャラ:"));
            page.Controls.Clear();

            _ckLeftCard = new Panel { BackColor = Color.White }; page.Controls.Add(_ckLeftCard);
            _ckRightCard = new Panel { BackColor = Color.White }; page.Controls.Add(_ckRightCard);
            _ckLeftTitle = RLabel(oldTitle != null ? oldTitle.Text : LangText("料理列表（勾选表示已习得）:", "料理一覧（チェックで習得済み）:"), 14.5f, true, Ui.Ink, Color.White);
            _ckLeftCard.Controls.Add(_ckLeftTitle);

            clbCooking.BackColor = Color.White; clbCooking.Visible = true;
            clbCooking.ItemIcons = EnsureCookIcons();
            _ckLeftCard.Controls.Add(clbCooking);
            btnCookingSelectAll.Kind = UiButtonKind.Soft; btnCookingSelectAll.BackColor = Color.White; btnCookingSelectAll.Font = Ui.Font(12f, true);
            btnCookingDeselectAll.Kind = UiButtonKind.Soft; btnCookingDeselectAll.BackColor = Color.White; btnCookingDeselectAll.Font = Ui.Font(12f, true);
            btnCookingSelectAll.Visible = btnCookingDeselectAll.Visible = true;
            _ckLeftCard.Controls.Add(btnCookingSelectAll); _ckLeftCard.Controls.Add(btnCookingDeselectAll);

            _ckRightTitle = RLabel(oldMastery != null ? oldMastery.Text : LangText("熟练度", "熟練度"), 14.5f, true, Ui.Ink, Color.White);
            _ckRightCard.Controls.Add(_ckRightTitle);
            // 角色由角色页统一选择，子页不再显示第二个角色下拉
            _ckCharCap = RLabel(oldCharCap != null ? oldCharCap.Text : LangText("角色:", "キャラ:"), 12f, true, Ui.Label, Color.White);
            _ckCharCap.Visible = false;
            _ckCharSelect = OverlayCombo(page, cmbCookingChar, true, 12.5f, true);
            _ckCharSelect.Visible = false;

            // 熟练度列表放进自动滚动面板，适配角色页右侧较矮的内容区
            _ckMasteryScroll = new Panel { BackColor = Color.White, AutoScroll = true };
            _ckRightCard.Controls.Add(_ckMasteryScroll);
            UiScrollSkin.Apply(_ckMasteryScroll);

            for (int i = 0; i < 20; i++)
            {
                if (lblCookingMasteryName[i] != null)
                {
                    lblCookingMasteryName[i].AutoSize = false;
                    lblCookingMasteryName[i].Font = Ui.Font(12f, false);
                    lblCookingMasteryName[i].ForeColor = Ui.Hex("#2A3831");
                    lblCookingMasteryName[i].BackColor = Color.White;
                    lblCookingMasteryName[i].TextAlign = ContentAlignment.MiddleLeft;
                    lblCookingMasteryName[i].AutoEllipsis = true;
                    lblCookingMasteryName[i].UseMnemonic = false;
                    _ckMasteryScroll.Controls.Add(lblCookingMasteryName[i]);
                }
                if (numCookingMastery[i] != null)
                {
                    numCookingMastery[i].Visible = true;
                    _ckFields[i] = HostNumber(numCookingMastery[i], _ckMasteryScroll, Color.White, 12.5f, true, true, HorizontalAlignment.Left, 8);
                }
                // 星级改用矢量自绘（原 ⭐ emoji Label 在 12px 下碎裂且多颗换行堆叠）
                if (lblCookingMasteryStar[i] != null)
                {
                    lblCookingMasteryStar[i].Visible = false;   // 保留原控件，仅不再显示
                    lblCookingMasteryStar[i].Text = "";
                }
                _ckStars[i] = new UiStarRating { Max = 3, BackColor = Color.White };
                _ckMasteryScroll.Controls.Add(_ckStars[i]);
                var cookIcons = EnsureCookIcons();
                if (cookIcons != null && i < cookIcons.Length && cookIcons[i] != null)
                {
                    _ckIcons[i] = new UiImageBox { Picture = cookIcons[i], BackColor = Color.White };
                    _ckMasteryScroll.Controls.Add(_ckIcons[i]);
                }
            }
        }

        private void LayoutCookingPane(int W, int H)
        {
            if (W < 100 || _ckLeftCard == null || _ckRightCard == null) return;
            int pad = Ui.S(10);
            int gap = Ui.S(10);
            int leftW = Math.Min(Ui.S(330), Math.Max(Ui.S(210), W * 38 / 100));
            _ckLeftCard.SetBounds(pad, Ui.S(4), leftW, H - Ui.S(8));
            _ckRightCard.SetBounds(pad + leftW + gap, Ui.S(4), W - pad * 2 - leftW - gap, H - Ui.S(8));

            _ckLeftTitle.SetBounds(Ui.S(14), Ui.S(10), leftW - Ui.S(28), Ui.S(18));
            int btnH = Ui.S(28);
            int listTop = Ui.S(36);
            clbCooking.SetBounds(Ui.S(10), listTop, leftW - Ui.S(20), Math.Max(Ui.S(40), _ckLeftCard.Height - listTop - btnH - Ui.S(16)));
            int ckSelW = Math.Max(Ui.S(58), btnCookingSelectAll.PreferredWidth(18));
            int ckDesW = Math.Max(Ui.S(58), btnCookingDeselectAll.PreferredWidth(18));
            btnCookingSelectAll.SetBounds(Ui.S(12), _ckLeftCard.Height - btnH - Ui.S(8), ckSelW, btnH);
            btnCookingDeselectAll.SetBounds(Ui.S(12) + ckSelW + Ui.S(6), _ckLeftCard.Height - btnH - Ui.S(8), ckDesW, btnH);

            int rw = _ckRightCard.Width;
            _ckRightTitle.SetBounds(Ui.S(14), Ui.S(10), Math.Max(Ui.S(80), rw - Ui.S(28)), Ui.S(18));
            int top = Ui.S(36);
            int viewH = Math.Max(Ui.S(40), _ckRightCard.Height - top - Ui.S(8));
            _ckMasteryScroll.SetBounds(Ui.S(6), top, rw - Ui.S(12), viewH);
            _ckMasteryScroll.AutoScrollMinSize = Size.Empty;
            int viewW = _ckMasteryScroll.ClientSize.Width;
            int innerW = Math.Max(Ui.S(120), viewW - Ui.S(18)); // 预留滚动条宽度
            int rowH = Ui.S(28);
            int contentH = 20 * rowH + Ui.S(4);
            if (contentH > viewH) _ckMasteryScroll.AutoScrollMinSize = new Size(0, contentH);
            int fw = Ui.S(52), sw = Ui.S(44);
            int iconW = Ui.S(CookRowIconPx);
            int nameX = Ui.S(2) + iconW + Ui.S(4);
            for (int i = 0; i < 20; i++)
            {
                int y = i * rowH;
                if (_ckIcons[i] != null)
                {
                    int ih = Math.Max(Ui.S(16), Math.Min(iconW, rowH - Ui.S(4)));
                    _ckIcons[i].SetBounds(Ui.S(2) + (iconW - ih) / 2, y + (rowH - ih) / 2, ih, ih);
                }
                if (lblCookingMasteryName[i] != null)
                    lblCookingMasteryName[i].SetBounds(nameX, y, Math.Max(Ui.S(30), innerW - nameX - fw - sw - Ui.S(8)), rowH - Ui.S(2));
                if (_ckFields[i] != null)
                {
                    _ckFields[i].SetBounds(innerW - fw - sw - Ui.S(2), y + Ui.S(1), fw, rowH - Ui.S(4));
                    PlaceNumberInHost(_ckFields[i], numCookingMastery[i], Ui.S(8), Ui.S(6));
                }
                if (_ckStars[i] != null)
                    _ckStars[i].SetBounds(innerW - sw, y, sw, rowH - Ui.S(2));
            }
        }

        // ============================================================
        // 剧情跳跃
        // ============================================================
        private void BuildStoryPage()
        {
            var page = tabStoryJump;
            TabPage mainPg = subStoryTab.TabPages.Count > 0 ? subStoryTab.TabPages[0] : null;
            TabPage sidePg = subStoryTab.TabPages.Count > 1 ? subStoryTab.TabPages[1] : null;
            TabPage customPg = subStoryTab.TabPages.Count > 2 ? subStoryTab.TabPages[2] : null;
            TabPage recordPg = subStoryTab.TabPages.Count > 3 ? subStoryTab.TabPages[3] : null;
            Label oldSideSummaryCap = sidePg != null ? FindLabelByBuildText(sidePg, "聚合完成度（多步任务）：") : null;

            page.Controls.Clear();
            page.AutoScroll = false;

            _stInfoCard1 = new UiCard(); _stInfoCard2 = new UiCard(); _stInfoCard3 = new UiCard(); _stAbilityCard = new UiCard(); _stContentCard = new UiCard();
            page.Controls.Add(_stInfoCard1); page.Controls.Add(_stInfoCard2); page.Controls.Add(_stInfoCard3); page.Controls.Add(_stAbilityCard); page.Controls.Add(_stContentCard);

            _stCap1 = MakeStatCard(_stInfoCard1, lblStoryCurrentEvent, lblStoryCurrentEventVal);
            _stCap2 = MakeStatCard(_stInfoCard2, lblStoryCurrentMap, lblStoryCurrentMapVal);
            _stCap3 = MakeStatCard(_stInfoCard3, lblStoryCurrentChapter, lblStoryCurrentChapterVal);

            _stAbilTitle = RLabel(LangText("缪能力（双击切换档位）", "ミュウ能力（ダブルクリック）"), 12.5f, true, Ui.Ink, Color.White);
            _stAbilityCard.Controls.Add(_stAbilTitle);
            for (int i = 0; i < 3; i++)
            {
                var l = lblAbilityItems[i];
                l.AutoSize = false; l.Font = Ui.Font(11.5f, false); l.ForeColor = Ui.Hex("#2A3831"); l.BackColor = Color.White; l.TextAlign = ContentAlignment.MiddleLeft;
                l.Cursor = Cursors.Hand;
                _stAbilityCard.Controls.Add(l);
            }
            // 卢克发型（长/短切换）—— 与缪能力行同样式、同样双击切换
            _stHairItem = new Label();
            _stHairItem.AutoSize = false; _stHairItem.Font = Ui.Font(11.5f, false); _stHairItem.ForeColor = Ui.Hex("#2A3831");
            _stHairItem.BackColor = Color.White; _stHairItem.TextAlign = ContentAlignment.MiddleLeft; _stHairItem.Cursor = Cursors.Hand;
            _stHairItem.DoubleClick += lblHair_DoubleClick;
            _stAbilityCard.Controls.Add(_stHairItem);

            _stTabs = new UiTabStrip { BackColor = Color.White, PadLeft = 18, Gap = 24 };
            _stTabs.Bind(subStoryTab);
            _stContentCard.Controls.Add(_stTabs);
            _stHost = new Panel { BackColor = Color.White };
            _stContentCard.Controls.Add(_stHost);
            for (int i = 0; i < 4; i++)
            {
                _stPanes[i] = new Panel { BackColor = Color.White, Visible = i == 0 };
                _stHost.Controls.Add(_stPanes[i]);
            }
            if (subStoryTab.SelectedIndex < 0 && subStoryTab.TabPages.Count > 0) subStoryTab.SelectedIndex = 0;
            _stTabs.SelectedIndexChanged += (s, e) => { ShowStorySubPage(); PlaySubTabFade(_stHost); };
            BuildStoryMainPane(mainPg);
            BuildStorySidePane(sidePg, oldSideSummaryCap);
            BuildStoryCustomPane(customPg);
            BuildStoryRecordPane(recordPg);
            _stPager = new UiPager { Visible = false, BackColor = Ui.Paper };
            _stPager.PageChanged += (s, e) => { _stPage = _stPager.PageIndex; LayoutStoryPage(); };
            page.Controls.Add(_stPager);
            _stPager.BringToFront();
        }

        private Label MakeStatCard(UiCard card, Label capOld, Label valOld)
        {
            string cn = capOld != null ? capOld.Text.TrimEnd(':', '：') : "";
            var cap = RLabel(cn, 11f, true, Ui.Faint, Color.White);
            card.Controls.Add(cap);
            if (valOld != null)
            {
                valOld.AutoSize = false;
                valOld.Font = Ui.Font(14f, true);
                valOld.ForeColor = Ui.Ink;
                valOld.BackColor = Color.White;
                valOld.TextAlign = ContentAlignment.MiddleLeft;
                valOld.AutoEllipsis = true;
                valOld.UseMnemonic = false;
                card.Controls.Add(valOld);
            }
            if (capOld != null) capOld.Visible = false;
            return cap;
        }

        private void BuildStoryMainPane(TabPage mainPg)
        {
            var pane = _stPanes[0];
            if (mainPg == null) return;
            var oldSearchCap = FindLabelByBuildText(mainPg, LangText("搜索:", "検索:"));
            mainPg.Controls.Clear();

            _stChapterCap = RLabel(LangText("章节:", "章:"), 12f, true, Ui.Label, Color.White);
            _stSearchCap = RLabel(oldSearchCap != null ? oldSearchCap.Text.TrimEnd(':', '：') : LangText("搜索", "検索"), 12f, true, Ui.Label, Color.White);
            _stBranchCap = RLabel(lblStoryBranchSelect != null ? lblStoryBranchSelect.Text.TrimEnd(':', '：') : LangText("分支", "シーン"), 12f, true, Ui.Label, Color.White);
            pane.Controls.Add(_stChapterCap); pane.Controls.Add(_stSearchCap); pane.Controls.Add(_stBranchCap);

            _stChapterSel = new UiSelect { DrawFrame = true, BackColor = Color.White, FontPx = 12.5f, BoldFont = true };
            _stChapterSel.Bind(cmbStoryChapter);
            pane.Controls.Add(_stChapterSel);
            _legacySelects.Add(_stChapterSel);
            _stSearchField = WrapTextBox(txtStorySearch, tabStoryJump, 12.5f);
            pane.Controls.Add(_stSearchField);

            lstStoryBranches.BackColor = Color.White;
            UiListSkin(lstStoryBranches);
            pane.Controls.Add(lstStoryBranches);

            lblStoryTargetInfo.AutoSize = false; lblStoryTargetInfo.Font = Ui.Font(12f, false); lblStoryTargetInfo.ForeColor = Ui.Hex("#3A4942");
            lblStoryTargetInfo.BackColor = Color.White;
            pane.Controls.Add(lblStoryTargetInfo);

            btnStoryJump.Kind = UiButtonKind.Primary; btnStoryJump.BackColor = Color.White; btnStoryJump.Font = Ui.Font(12.5f, true);
            btnStoryJumpNoEvent.Kind = UiButtonKind.Outline; btnStoryJumpNoEvent.BackColor = Color.White; btnStoryJumpNoEvent.Font = Ui.Font(12.5f, true);
            btnStoryJump.Visible = btnStoryJumpNoEvent.Visible = true;
            pane.Controls.Add(btnStoryJump); pane.Controls.Add(btnStoryJumpNoEvent);
        }

        private void BuildStorySidePane(TabPage sidePg, Label oldSummaryCap)
        {
            var pane = _stPanes[1];
            if (sidePg == null) return;
            string sumCn = oldSummaryCap != null ? oldSummaryCap.Text : "聚合完成度（多步任务）：";
            sidePg.Controls.Clear();

            lblSideDoneStatus.AutoSize = false; lblSideDoneStatus.Font = Ui.Font(12f, true); lblSideDoneStatus.ForeColor = Ui.Hex("#2A3831");
            lblSideDoneStatus.BackColor = Color.White; lblSideDoneStatus.TextAlign = ContentAlignment.MiddleLeft;
            pane.Controls.Add(lblSideDoneStatus);

            _stSidePageSel = new UiSelect { DrawFrame = true, BackColor = Color.White, FontPx = 12f, BoldFont = true };
            _stSidePageSel.Bind(cmbSidePage);
            pane.Controls.Add(_stSidePageSel);
            _legacySelects.Add(_stSidePageSel);
            _stSideSearchField = WrapTextBox(txtSideSearch, tabStoryJump, 12.5f);
            pane.Controls.Add(_stSideSearchField);

            // 子菜单任务选项下拉（仅选中含选项的任务时显示）
            _stSideOptionSel = new UiSelect { DrawFrame = true, BackColor = Color.White, FontPx = 12f, BoldFont = false };
            _stSideOptionSel.Bind(cmbSideOption);
            _stSideOptionSel.Visible = false;
            pane.Controls.Add(_stSideOptionSel);
            _legacySelects.Add(_stSideOptionSel);
            // 附加效果（道具/Gald/变量/队伍等）写入开关
            chkSideExtras.BackColor = Color.White;
            chkSideExtras.Font = Ui.Font(11.5f, false);
            chkSideExtras.ForeColor = Ui.Hex("#2A3831");
            chkSideExtras.Visible = true;
            pane.Controls.Add(chkSideExtras);

            btnSideAllDone.Kind = UiButtonKind.Soft; btnSideAllDone.BackColor = Color.White; btnSideAllDone.Font = Ui.Font(12f, true);
            btnSideAllReset.Kind = UiButtonKind.Soft; btnSideAllReset.BackColor = Color.White; btnSideAllReset.Font = Ui.Font(12f, true);
            btnSideToggleComplete.Kind = UiButtonKind.Soft; btnSideToggleComplete.BackColor = Color.White; btnSideToggleComplete.Font = Ui.Font(12f, true);
            btnSideJump.Kind = UiButtonKind.Primary; btnSideJump.BackColor = Color.White; btnSideJump.Font = Ui.Font(12.5f, true);
            btnSideAllDone.Visible = btnSideAllReset.Visible = btnSideToggleComplete.Visible = btnSideJump.Visible = true;
            pane.Controls.Add(btnSideAllDone); pane.Controls.Add(btnSideAllReset); pane.Controls.Add(btnSideToggleComplete); pane.Controls.Add(btnSideJump);

            lstSideQuests.BackColor = Color.White; UiListSkin(lstSideQuests); pane.Controls.Add(lstSideQuests);
            // 任务详情可能有多行（中/英/日行数不同），放入可自动滚动宿主，按文本实际高度自适应
            _stSideInfoHost = new Panel { BackColor = Color.White, AutoScroll = true };
            pane.Controls.Add(_stSideInfoHost);
            UiScrollSkin.Apply(_stSideInfoHost);
            lblSideTargetInfo.AutoSize = false; lblSideTargetInfo.Font = Ui.Font(12f, false); lblSideTargetInfo.ForeColor = Ui.Hex("#3A4942");
            lblSideTargetInfo.BackColor = Color.White;
            _stSideInfoHost.Controls.Add(lblSideTargetInfo);
            _stSideSummaryCap = RLabel(sumCn, 12f, true, Ui.Label, Color.White);
            pane.Controls.Add(_stSideSummaryCap);
            lstQuestSummary.BackColor = Color.White; UiListSkin(lstQuestSummary); pane.Controls.Add(lstQuestSummary);
        }

        private void BuildStoryCustomPane(TabPage customPg)
        {
            var pane = _stPanes[2];
            if (customPg == null) return;
            customPg.Controls.Clear();

            _stCustomCap = RLabel(LangText("跳转参数（十进制）", "ジャンプパラメータ（10進数）"), 14.5f, true, Ui.Ink, Color.White);
            pane.Controls.Add(_stCustomCap);
            string[] capsCn = { "地图ID:", "事件ID:", "X:", "Y:", "Z:", "朝向:" };
            string[] capsJp = { "マップID:", "イベントID:", "X:", "Y:", "Z:", "向き:" };
            for (int i = 0; i < 6; i++)
            {
                _stCustomCaps[i] = RLabel(LangText(capsCn[i], capsJp[i]).TrimEnd(':', '：'), 12f, true, Ui.Label, Color.White);
                pane.Controls.Add(_stCustomCaps[i]);
            }
            TextBox[] tbs = { txtCustomMap, txtCustomEvent, txtCustomX, txtCustomY, txtCustomZ, txtCustomAngle };
            for (int i = 0; i < 6; i++)
            {
                _stCustomFields[i] = WrapTextBox(tbs[i], tabStoryJump, 12.5f);
                pane.Controls.Add(_stCustomFields[i]);
            }
            btnCustomSearchMap.Kind = UiButtonKind.Soft; btnCustomSearchMap.BackColor = Color.White; btnCustomSearchMap.Font = Ui.Font(11.5f, true);
            btnCustomSearchEvent.Kind = UiButtonKind.Soft; btnCustomSearchEvent.BackColor = Color.White; btnCustomSearchEvent.Font = Ui.Font(11.5f, true);
            btnCustomLoadCurrent.Kind = UiButtonKind.Soft; btnCustomLoadCurrent.BackColor = Color.White; btnCustomLoadCurrent.Font = Ui.Font(12f, true);
            btnCustomJump.Kind = UiButtonKind.Primary; btnCustomJump.BackColor = Color.White; btnCustomJump.Font = Ui.Font(12.5f, true);
            btnCustomJumpMapOnly.Kind = UiButtonKind.Outline; btnCustomJumpMapOnly.BackColor = Color.White; btnCustomJumpMapOnly.Font = Ui.Font(12f, true);
            btnCustomSearchMap.Visible = btnCustomSearchEvent.Visible = btnCustomLoadCurrent.Visible = btnCustomJump.Visible = btnCustomJumpMapOnly.Visible = true;
            pane.Controls.Add(btnCustomSearchMap); pane.Controls.Add(btnCustomSearchEvent);
            pane.Controls.Add(btnCustomLoadCurrent); pane.Controls.Add(btnCustomJump); pane.Controls.Add(btnCustomJumpMapOnly);

            lblCustomHelp.AutoSize = false; lblCustomHelp.Font = Ui.Font(12f, false); lblCustomHelp.ForeColor = Ui.Hex("#3A4942");
            lblCustomHelp.BackColor = Color.White;
            pane.Controls.Add(lblCustomHelp);
        }

        /// <summary>记录点页（ICB395 城市记录 / ICB396 迷宫记录）：列表 + 详情 + 跳转。</summary>
        private void BuildStoryRecordPane(TabPage recordPg)
        {
            var pane = _stPanes[3];
            if (recordPg == null) return;
            recordPg.Controls.Clear();
            lstRecords.BackColor = Color.White; UiListSkin(lstRecords); pane.Controls.Add(lstRecords);
            lblRecordInfo.AutoSize = false; lblRecordInfo.Font = Ui.Font(12f, false); lblRecordInfo.ForeColor = Ui.Hex("#3A4942");
            lblRecordInfo.BackColor = Color.White;
            pane.Controls.Add(lblRecordInfo);
            btnRecordJump.Kind = UiButtonKind.Primary; btnRecordJump.BackColor = Color.White; btnRecordJump.Font = Ui.Font(12.5f, true);
            btnRecordJump.Visible = true;
            pane.Controls.Add(btnRecordJump);
        }

        private void ShowStorySubPage()
        {
            int idx = subStoryTab.SelectedIndex;
            if (idx < 0) { idx = 0; try { subStoryTab.SelectedIndex = 0; } catch { } }
            for (int i = 0; i < _stPanes.Length; i++)
                if (_stPanes[i] != null) _stPanes[i].Visible = i == idx;
            try { LayoutStoryPanes(); } catch { }
        }

        private void LayoutStoryPanes()
        {
            if (_stHost == null) return;
            int PW = _stHost.Width, PH = _stHost.Height;
            if (PW < 100 || PH < 80) return;
            for (int i = 0; i < 4; i++) if (_stPanes[i] != null) _stPanes[i].SetBounds(0, 0, PW, PH);

            // ---- 主线 ----
            // 标签宽度随语言自适应（英文 Chapter/Scene 更长，固定 40 会折行成 "Chap ter"）
            int capW1 = Math.Max(Ui.S(40), Ui.TextWidth(_stChapterCap.Text, _stChapterCap.Font) + Ui.S(8));
            _stChapterCap.SetBounds(Ui.S(18), Ui.S(16), capW1, Ui.S(30));
            int chSelX = Ui.S(18) + capW1 + Ui.S(4);
            _stChapterSel.SetBounds(chSelX, Ui.S(14), Math.Max(Ui.S(120), Ui.S(312) - chSelX), Ui.S(34));
            int capW2 = Math.Max(Ui.S(40), Ui.TextWidth(_stSearchCap.Text, _stSearchCap.Font) + Ui.S(8));
            _stSearchCap.SetBounds(Ui.S(336), Ui.S(16), capW2, Ui.S(30));
            int sfX = Ui.S(336) + capW2 + Ui.S(4);
            _stSearchField.SetBounds(sfX, Ui.S(14), Math.Max(Ui.S(120), Ui.S(590) - sfX), Ui.S(34));
            PlaceTextInHost(_stSearchField, txtStorySearch, Ui.S(10), Ui.S(8));
            int capW3 = Math.Max(Ui.S(40), Ui.TextWidth(_stBranchCap.Text, _stBranchCap.Font) + Ui.S(8));
            _stBranchCap.SetBounds(Ui.S(18), Ui.S(62), capW3, Ui.S(24));
            int listX = Ui.S(18) + capW3 + Ui.S(4);
            int infoW = Ui.S(300);
            int listW = Math.Max(Ui.S(240), PW - listX - Ui.S(18) - infoW - Ui.S(18));
            int listH = Math.Max(Ui.S(100), PH - Ui.S(58) - Ui.S(58));
            lstStoryBranches.SetBounds(listX, Ui.S(58), listW, listH);
            lblStoryTargetInfo.SetBounds(listX + listW + Ui.S(18), Ui.S(58), infoW, listH);
            int wSJump = Math.Max(Ui.S(170), Ui.TextWidth(btnStoryJump.Text, btnStoryJump.Font) + Ui.S(28));
            int wSOnly = Math.Max(Ui.S(120), Ui.TextWidth(btnStoryJumpNoEvent.Text, btnStoryJumpNoEvent.Font) + Ui.S(28));
            btnStoryJump.SetBounds(Ui.S(62), PH - Ui.S(48), wSJump, Ui.S(36));
            btnStoryJumpNoEvent.SetBounds(Ui.S(62) + wSJump + Ui.S(10), PH - Ui.S(48), wSOnly, Ui.S(36));

            // ---- 支线 ----
            bool narrow = PW < Ui.S(900);
            lblSideDoneStatus.SetBounds(Ui.S(18), Ui.S(10), PW - Ui.S(36), Ui.S(22));
            int topRowY = narrow ? Ui.S(38) : Ui.S(44);
            _stSidePageSel.SetBounds(Ui.S(18), topRowY, Ui.S(116), Ui.S(32));
            int sfwSide = narrow ? Math.Max(Ui.S(140), Math.Min(Ui.S(180), PW - Ui.S(310))) : Ui.S(180);
            _stSideSearchField.SetBounds(Ui.S(144), topRowY, sfwSide, Ui.S(32));
            PlaceTextInHost(_stSideSearchField, txtSideSearch, Ui.S(10), Ui.S(8));
            int by = Ui.S(44);
            int sWJump = Math.Max(Ui.S(220), btnSideJump.PreferredWidth(24));
            int sWToggle = Math.Max(Ui.S(120), btnSideToggleComplete.PreferredWidth(22));
            int sWReset = Math.Max(Ui.S(84), btnSideAllReset.PreferredWidth(22));
            int sWDone = Math.Max(Ui.S(84), btnSideAllDone.PreferredWidth(22));
            int listTop;
            if (narrow)
            {
                // 窄窗口：4 个操作按钮换到第二行，避免覆盖左侧下拉/搜索框
                int bx2 = Ui.S(18), by2 = Ui.S(76);
                btnSideAllDone.SetBounds(bx2, by2, sWDone, Ui.S(30)); bx2 += sWDone + Ui.S(6);
                btnSideAllReset.SetBounds(bx2, by2, sWReset, Ui.S(30)); bx2 += sWReset + Ui.S(6);
                btnSideToggleComplete.SetBounds(bx2, by2, sWToggle, Ui.S(30)); bx2 += sWToggle + Ui.S(6);
                int jw = Math.Max(Ui.S(110), Math.Min(sWJump, PW - Ui.S(18) - bx2));
                btnSideJump.SetBounds(bx2, by2, jw, Ui.S(30));
                listTop = Ui.S(114);
            }
            else
            {
                int sRight = PW - Ui.S(18);
                btnSideJump.SetBounds(sRight - sWJump, by, sWJump, Ui.S(32)); sRight -= sWJump + Ui.S(8);
                btnSideToggleComplete.SetBounds(sRight - sWToggle, by, sWToggle, Ui.S(32)); sRight -= sWToggle + Ui.S(8);
                btnSideAllReset.SetBounds(sRight - sWReset, by, sWReset, Ui.S(32)); sRight -= sWReset + Ui.S(8);
                btnSideAllDone.SetBounds(sRight - sWDone, by, sWDone, Ui.S(32));
                listTop = Ui.S(90);
            }
            int listH2 = Math.Max(Ui.S(110), PH - listTop - Ui.S(10));
            int qW = Math.Max(Ui.S(200), (PW - Ui.S(36) - Ui.S(14)) / 2);
            lstSideQuests.SetBounds(Ui.S(18), listTop, qW, listH2);
            int rx = Ui.S(18) + qW + Ui.S(14);
            int rw2 = Math.Max(Ui.S(140), PW - rx - Ui.S(18));
            // 右侧顶部：子菜单选项下拉（有选项时显示）+ 附加效果开关
            int optH = Ui.S(30);
            bool hasOpt = cmbSideOption != null && cmbSideOption.Enabled;
            int optW = hasOpt ? Math.Max(Ui.S(120), rw2 - Ui.S(116)) : 0;
            if (_stSideOptionSel != null)
            {
                _stSideOptionSel.Visible = hasOpt;
                if (hasOpt) _stSideOptionSel.SetBounds(rx, listTop, optW, optH);
            }
            if (chkSideExtras != null)
            {
                chkSideExtras.Visible = true;
                if (hasOpt)
                    chkSideExtras.SetBounds(rx + optW + Ui.S(6), listTop + Ui.S(2), Math.Max(Ui.S(88), rw2 - optW - Ui.S(6)), Ui.S(26));
                else
                    chkSideExtras.SetBounds(rx, listTop + Ui.S(2), rw2, Ui.S(26));
            }
            LayoutSideInfo(rx, listTop + optH + Ui.S(8), rw2, listH2 - optH - Ui.S(8));

            // ---- 自定义 ----
            int customCapW = Math.Max(Ui.S(180), Ui.TextWidth(_stCustomCap.Text ?? "", _stCustomCap.Font) + Ui.S(8));
            _stCustomCap.SetBounds(Ui.S(18), Ui.S(14), customCapW, Ui.S(18));
            int colW2 = Ui.S(250);
            int capWCol0 = 0, capWCol1 = 0;
            for (int i = 0; i < 6; i++)
            {
                float cw = Ui.TextWidth(_stCustomCaps[i].Text ?? "", _stCustomCaps[i].Font) + Ui.S(6);
                if (i % 2 == 0) capWCol0 = Math.Max(capWCol0, (int)Math.Ceiling(cw));
                else capWCol1 = Math.Max(capWCol1, (int)Math.Ceiling(cw));
            }
            capWCol0 = Math.Max(capWCol0, Ui.S(46));
            capWCol1 = Math.Max(capWCol1, Ui.S(56));
            for (int i = 0; i < 6; i++)
            {
                int col = i % 2, row = i / 2;
                int x = Ui.S(18) + col * colW2;
                int y = Ui.S(48) + row * Ui.S(50);
                bool hasSearch = i == 0 || i == 1;
                int capW = col == 0 ? capWCol0 : capWCol1;
                _stCustomCaps[i].SetBounds(x, y, capW, Ui.S(32));
                int fw = hasSearch ? Math.Min(Ui.S(86), Math.Max(Ui.S(56), colW2 - capW - Ui.S(4) - Ui.S(54) - Ui.S(6))) : Ui.S(150);
                int fx = x + capW + Ui.S(4);
                _stCustomFields[i].SetBounds(fx, y, fw, Ui.S(32));
                PlaceTextInHost(_stCustomFields[i], (TextBox)_stCustomFields[i].Controls[0], Ui.S(9), Ui.S(6));
                if (i == 0) btnCustomSearchMap.SetBounds(fx + fw + Ui.S(6), y, Ui.S(54), Ui.S(32));
                if (i == 1) btnCustomSearchEvent.SetBounds(fx + fw + Ui.S(6), y, Ui.S(54), Ui.S(32));
            }
            int btmY = PH - Ui.S(46);
            // 按钮宽度随当前语言文本自适应（英文比中文长，固定宽度会裁字）
            int bx = Ui.S(18);
            int gapBtn = Ui.S(8);
            int wLoad = Math.Max(Ui.S(110), Ui.TextWidth(btnCustomLoadCurrent.Text, btnCustomLoadCurrent.Font) + Ui.S(28));
            int wJump = Math.Max(Ui.S(150), Ui.TextWidth(btnCustomJump.Text, btnCustomJump.Font) + Ui.S(28));
            int wOnly = Math.Max(Ui.S(92), Ui.TextWidth(btnCustomJumpMapOnly.Text, btnCustomJumpMapOnly.Font) + Ui.S(28));
            btnCustomLoadCurrent.SetBounds(bx, btmY, wLoad, Ui.S(34)); bx += wLoad + gapBtn;
            btnCustomJump.SetBounds(bx, btmY, wJump, Ui.S(34)); bx += wJump + gapBtn;
            btnCustomJumpMapOnly.SetBounds(bx, btmY, wOnly, Ui.S(34));
            int hx = Ui.S(18) + colW2 * 2 + Ui.S(16);
            lblCustomHelp.SetBounds(hx, Ui.S(14), Math.Max(Ui.S(160), PW - hx - Ui.S(18)), PH - Ui.S(28));

            // ---- 记录点 ----
            if (_stPanes[3] != null && lstRecords != null)
            {
                int rTop = Ui.S(18);
                int rListW = Math.Max(Ui.S(240), (PW - Ui.S(36) - Ui.S(18)) * 3 / 5);
                int rListH = Math.Max(Ui.S(100), PH - rTop - Ui.S(58));
                lstRecords.SetBounds(Ui.S(18), rTop, rListW, rListH);
                int rrx = Ui.S(18) + rListW + Ui.S(18);
                int rrw = PW - rrx - Ui.S(18);
                if (lblRecordInfo != null) lblRecordInfo.SetBounds(rrx, rTop, rrw, rListH);
                if (btnRecordJump != null)
                {
                    int rwJump = Math.Max(Ui.S(200), Ui.TextWidth(btnRecordJump.Text, btnRecordJump.Font) + Ui.S(28));
                    btnRecordJump.SetBounds(Ui.S(18), PH - Ui.S(46), Math.Min(rwJump, PW - Ui.S(36)), Ui.S(34));
                }
            }
        }

        /// <summary>剧情进度顶部卡片数值：关闭省略号、允许折行，并在可用高度内自动缩字以完整显示。</summary>
        private void FitStoryCardValue(Label lbl, int width, int height)
        {
            if (lbl == null) return;
            string text = lbl.Text ?? "";
            float[] sizes = { 14f, 13.5f, 13f, 12.5f, 12f, 11.5f, 11f, 10.5f };
            Font chosen = Ui.Font(sizes[sizes.Length - 1], true);
            for (int i = 0; i < sizes.Length; i++)
            {
                var f = Ui.Font(sizes[i], true);
                int wh = Ui.TextHeightWrapped(text, f, Math.Max(Ui.S(20), width));
                if (wh <= height) { chosen = f; break; }
            }
            lbl.AutoEllipsis = false;
            lbl.Font = chosen;
            lbl.SetBounds(Ui.S(14), Ui.S(30), width, height);
        }

        /// <summary>支线任务详情区：按文本实际高度伸缩；超出可用高度时启用内部滚动条，不再裁掉末尾行。</summary>
        private void LayoutSideInfo(int rx, int listTop, int rw2, int listH2)
        {
            if (_stSideInfoHost == null || lblSideTargetInfo == null) return;
            int minHost = Ui.S(96);
            int minSummary = Ui.S(18) + Ui.S(6) + Ui.S(76);
            int maxHost = Math.Max(minHost, listH2 - minSummary);
            string text = lblSideTargetInfo.Text ?? "";
            int need = 0;
            int contentW = rw2;
            if (text.Length > 0)
            {
                need = Ui.TextHeightWrapped(text, lblSideTargetInfo.Font, Math.Max(Ui.S(60), rw2 - Ui.S(6))) + Ui.S(8);
                if (need > maxHost)
                {
                    contentW = Math.Max(Ui.S(60), rw2 - Ui.S(18)); // 预留滚动条宽度
                    need = Ui.TextHeightWrapped(text, lblSideTargetInfo.Font, Math.Max(Ui.S(40), contentW - Ui.S(4))) + Ui.S(8);
                }
            }
            bool scroll = need > maxHost;
            int hostH = scroll ? maxHost : Math.Max(minHost, need);
            _stSideInfoHost.SetBounds(rx, listTop, rw2, hostH);
            lblSideTargetInfo.SetBounds(0, 0, contentW, Math.Max(hostH, need));
            _stSideInfoHost.AutoScrollMinSize = scroll ? new Size(0, need + Ui.S(2)) : Size.Empty;
            int capY = listTop + hostH + Ui.S(8);
            _stSideSummaryCap.SetBounds(rx, capY, rw2, Ui.S(18));
            int sumY = capY + Ui.S(22);
            lstQuestSummary.SetBounds(rx, sumY, rw2, Math.Max(Ui.S(56), listTop + listH2 - sumY));
        }

        // ============================================================
        // 商店（迪恩的店 + Grade商店）
        // ============================================================
        private void BuildShopPage()
        {
            var page = tabGradeShop;
            Label oldNote = null;
            foreach (Control c in page.Controls) { if (c is Label) { oldNote = (Label)c; break; } }
            page.Controls.Clear();
            page.AutoScroll = false;

            // 子页签条用白底（与顶部导航的白底区域呼应）；内容宿主用 Paper，圆角白卡直接落在 Paper 上。
            _shopTabs = new UiTabStrip { BackColor = Color.White, PadLeft = 18, Gap = 24 };
            _shopTabs.SetManual(LangText("迪恩的店", "ディンの店"), LangText("Grade商店", "Gradeショップ"));
            _shopTabs.SelectedIndex = 0;
            _shopTabs.SelectedIndexChanged += (s, e) => { ShowShopSubPage(); PlaySubTabFade(_shopHost); };
            page.Controls.Add(_shopTabs);

            _shopHost = new Panel { BackColor = Ui.Paper };
            page.Controls.Add(_shopHost);
            _shopPaneDin = new Panel { BackColor = Ui.Paper, Visible = true };
            _shopPaneGrade = new Panel { BackColor = Ui.Paper, Visible = false };
            _shopHost.Controls.Add(_shopPaneDin);
            _shopHost.Controls.Add(_shopPaneGrade);

            BuildDinShopPane();
            BuildGradePane(oldNote);
        }

        private void ShowShopSubPage()
        {
            int idx = _shopTabs != null ? _shopTabs.SelectedIndex : 0;
            if (idx < 0) idx = 0;
            if (_shopPaneDin != null) _shopPaneDin.Visible = idx == 0;
            if (_shopPaneGrade != null) _shopPaneGrade.Visible = idx == 1;
            try { LayoutShopPage(); } catch { }
        }

        private void LayoutShopPage()
        {
            int W = tabGradeShop.ClientSize.Width, H = tabGradeShop.ClientSize.Height;
            if (W < 100 || _shopTabs == null) return;
            _shopTabs.SetBounds(0, 0, W, Ui.S(46));
            int hostH = Math.Max(Ui.S(80), H - Ui.S(46));
            _shopHost.SetBounds(0, Ui.S(46), W, hostH);
            int PW = _shopHost.Width, PH = _shopHost.Height;
            if (_shopPaneDin != null) _shopPaneDin.SetBounds(0, 0, PW, PH);
            if (_shopPaneGrade != null) _shopPaneGrade.SetBounds(0, 0, PW, PH);
            if (_shopPaneDin != null && _shopPaneDin.Visible) LayoutDinShopPane(PW, PH);
            if (_shopPaneGrade != null && _shopPaneGrade.Visible) LayoutGradePane(PW, PH);
        }

        private void BuildGradePane(Label oldNote)
        {
            var page = _shopPaneGrade;
            _grBalanceCard = new UiCard(); page.Controls.Add(_grBalanceCard);
            _grEffectCard = new UiCard(); page.Controls.Add(_grEffectCard);

            _grBalCap = RLabel(LangText("GRADE 余额（与赌场 Grade 同源）", "GRADE残高（カジノGradeと同源）"), 12f, true, Ui.Label, Color.White);
            _grBalanceCard.Controls.Add(_grBalCap);
            lblGradeBalance.AutoSize = false;
            lblGradeBalance.Font = Ui.Font(24f, true, true);
            lblGradeBalance.ForeColor = Ui.Ink;
            lblGradeBalance.BackColor = Color.White;
            lblGradeBalance.TextAlign = ContentAlignment.MiddleLeft;
            lblGradeBalance.UseMnemonic = false;
            _grBalanceCard.Controls.Add(lblGradeBalance);
            _grBalEditCap = RLabel(LangText("改为:", "変更:"), 12f, true, Ui.Label, Color.White);
            _grBalanceCard.Controls.Add(_grBalEditCap);
            _grBalField = HostNumber(numGradeBalance, _grBalanceCard, Color.White, 14f, true, true, HorizontalAlignment.Left, 8);
            btnGradeBalanceWrite.Kind = UiButtonKind.Primary; btnGradeBalanceWrite.BackColor = Color.White; btnGradeBalanceWrite.Font = Ui.Font(12.5f, true);
            btnGradeBalanceWrite.Visible = true;
            _grBalanceCard.Controls.Add(btnGradeBalanceWrite);

            _grEffTitle = RLabel(LangText("GRADE 商店效果（勾选=已购买，bit0..28）", "GRADEショップ効果（チェック=購入済み、bit0..28）"), 14.5f, true, Ui.Ink, Color.White);
            _grEffectCard.Controls.Add(_grEffTitle);
            btnGradeAllOn.Kind = UiButtonKind.Soft; btnGradeAllOn.BackColor = Color.White; btnGradeAllOn.Font = Ui.Font(12f, true);
            btnGradeAllOff.Kind = UiButtonKind.Soft; btnGradeAllOff.BackColor = Color.White; btnGradeAllOff.Font = Ui.Font(12f, true);
            btnGradeAllOn.Visible = btnGradeAllOff.Visible = true;
            _grEffectCard.Controls.Add(btnGradeAllOn); _grEffectCard.Controls.Add(btnGradeAllOff);
            for (int i = 0; i < chkGradeShop.Length; i++)
            {
                var chk = chkGradeShop[i];
                if (chk == null) continue;
                chk.CheckStyle = true;
                chk.BackColor = Color.White;
                chk.Font = Ui.Font(11.5f, false);
                chk.TextColor = Ui.Hex("#3B4A43");
                chk.Visible = true;
                _grEffectCard.Controls.Add(chk);
            }
            if (oldNote != null)
            {
                oldNote.AutoSize = false;
                oldNote.Font = Ui.Font(11f, false);
                oldNote.ForeColor = Ui.Hex("#8A9690");
                oldNote.BackColor = Color.White;
                oldNote.UseMnemonic = false;
                _grNote = oldNote;
                _grEffectCard.Controls.Add(oldNote);
            }
            _grPager = new UiPager { Visible = false, BackColor = Color.White };
            _grPager.PageChanged += (s, e) =>
            {
                _grPage = _grPager.PageIndex;
                if (_shopPaneGrade != null && _shopPaneGrade.Width > 100) LayoutGradePane(_shopPaneGrade.Width, _shopPaneGrade.Height);
            };
            _grEffectCard.Controls.Add(_grPager);
            _grPager.BringToFront();
        }

        private void LayoutGradePane(int W, int H)
        {
            if (W < 100 || _grBalanceCard == null || _grEffectCard == null) return;
            if (UiSettings.CompactResizeEnabled && (W < Ui.S(1060) || H < Ui.S(500))) { LayoutGradePaneCompact(W, H); return; }
            _grPager.Visible = false;
            _grNote.Visible = true;
            lblGradeBalance.Font = Ui.Font(24f, true, true);
            for (int i = 0; i < chkGradeShop.Length; i++) if (chkGradeShop[i] != null) chkGradeShop[i].Visible = true;
            int pad = Ui.S(14);
            int balH = Ui.S(104);
            _grBalanceCard.SetBounds(pad, Ui.S(12), W - pad * 2, balH);
            int ey = Ui.S(12) + balH + Ui.S(14);
            _grEffectCard.SetBounds(pad, ey, W - pad * 2, H - ey - Ui.S(10));

            _grBalCap.SetBounds(Ui.S(18), Ui.S(14), Ui.S(360), Ui.S(16));
            lblGradeBalance.SetBounds(Ui.S(18), Ui.S(38), Math.Min(Ui.S(680), _grBalanceCard.Width - Ui.S(360)), Ui.S(46));
            int bw = Ui.S(110), fw = Ui.S(130);
            btnGradeBalanceWrite.SetBounds(_grBalanceCard.Width - Ui.S(18) - bw, Ui.S(40), bw, Ui.S(34));
            _grBalField.SetBounds(_grBalanceCard.Width - Ui.S(18) - bw - Ui.S(10) - fw, Ui.S(40), fw, Ui.S(34));
            PlaceNumberInHost(_grBalField, numGradeBalance, Ui.S(10), Ui.S(6));
            int capW = Math.Max(Ui.S(40), Ui.TextWidth(_grBalEditCap.Text ?? "", _grBalEditCap.Font) + Ui.S(8));
            _grBalEditCap.SetBounds(_grBalField.Left - capW - Ui.S(6), Ui.S(40), capW, Ui.S(34));

            int rw = _grEffectCard.Width, rh = _grEffectCard.Height;
            int grOffW = Math.Max(Ui.S(84), btnGradeAllOff.PreferredWidth(22));
            int grOnW = Math.Max(Ui.S(132), btnGradeAllOn.PreferredWidth(22));
            btnGradeAllOff.SetBounds(rw - Ui.S(16) - grOffW, Ui.S(9), grOffW, Ui.S(30));
            btnGradeAllOn.SetBounds(rw - Ui.S(16) - grOffW - Ui.S(8) - grOnW, Ui.S(9), grOnW, Ui.S(30));
            _grEffTitle.SetBounds(Ui.S(16), Ui.S(14), Math.Max(Ui.S(120), rw - Ui.S(32) - grOffW - Ui.S(8) - grOnW - Ui.S(8)), Ui.S(18));
            int gridTop = Ui.S(50);
            int noteH = Ui.S(42);
            int gridH = rh - gridTop - noteH - Ui.S(18);
            int cols = 4, rows = (chkGradeShop.Length + cols - 1) / cols;
            int cw = (rw - Ui.S(32)) / cols;
            int chh = Math.Max(Ui.S(26), Math.Min(Ui.S(36), gridH / rows));
            for (int i = 0; i < chkGradeShop.Length; i++)
            {
                var chk = chkGradeShop[i];
                if (chk == null) continue;
                int col = i % cols, row = i / cols;
                // 最后一个独占一行的开关（bit28）横跨剩余列，避免长文案被省略号截断
                int cspan = (i == chkGradeShop.Length - 1) ? (cols - col) : 1;
                chk.SetBounds(Ui.S(16) + col * cw, gridTop + row * chh, cw * cspan - Ui.S(8), chh - Ui.S(2));
            }
            if (_grNote != null) _grNote.SetBounds(Ui.S(16), rh - noteH - Ui.S(12), rw - Ui.S(32), noteH);
        }

        /// <summary>小窗口：余额卡压缩为一行，29 个商店效果按 2 列×4 行分页（翻页编辑全部勾选）。</summary>
        private void LayoutGradePaneCompact(int W, int H)
        {
            int pad = Ui.S(12);
            int balH = Ui.S(86);
            _grBalanceCard.SetBounds(pad, Ui.S(6), W - pad * 2, balH);
            int bw = Ui.S(100), fw = Ui.S(112);
            _grBalCap.SetBounds(Ui.S(16), Ui.S(8), _grBalanceCard.Width - Ui.S(32), Ui.S(16));
            int capW = Math.Max(Ui.S(36), Ui.TextWidth(_grBalEditCap.Text ?? "", _grBalEditCap.Font) + Ui.S(8));
            int btnX = _grBalanceCard.Width - Ui.S(16) - bw;
            int fldX = btnX - Ui.S(8) - fw;
            int capX = fldX - capW - Ui.S(6);
            int lblW = Math.Max(Ui.S(60), capX - Ui.S(16) - Ui.S(10));
            lblGradeBalance.Font = Ui.Font(18f, true, true);
            lblGradeBalance.SetBounds(Ui.S(16), Ui.S(32), lblW, Ui.S(38));
            _grBalEditCap.SetBounds(capX, Ui.S(38), capW, Ui.S(32));
            _grBalField.SetBounds(fldX, Ui.S(38), fw, Ui.S(32));
            PlaceNumberInHost(_grBalField, numGradeBalance, Ui.S(10), Ui.S(5));
            btnGradeBalanceWrite.SetBounds(btnX, Ui.S(38), bw, Ui.S(32));

            int ey = Ui.S(6) + balH + Ui.S(8);
            int eh = Math.Max(Ui.S(130), H - ey - Ui.S(6));
            _grEffectCard.SetBounds(pad, ey, W - pad * 2, eh);
            int rw = _grEffectCard.Width, rh = eh;
            int grOffW = Math.Max(Ui.S(80), btnGradeAllOff.PreferredWidth(20));
            int grOnW = Math.Max(Ui.S(120), btnGradeAllOn.PreferredWidth(20));
            btnGradeAllOff.SetBounds(rw - Ui.S(16) - grOffW, Ui.S(8), grOffW, Ui.S(28));
            btnGradeAllOn.SetBounds(rw - Ui.S(16) - grOffW - Ui.S(8) - grOnW, Ui.S(8), grOnW, Ui.S(28));
            _grEffTitle.SetBounds(Ui.S(16), Ui.S(12), Math.Max(Ui.S(100), rw - Ui.S(32) - grOffW - Ui.S(8) - grOnW - Ui.S(8)), Ui.S(18));

            int pagerH = Ui.S(32);
            int pagerY = rh - pagerH - Ui.S(8);
            _grPager.Visible = true;
            _grPager.SetBounds(Ui.S(16), pagerY, rw - Ui.S(32), pagerH);
            _grPager.BringToFront();
            int cols = 2, rowsPerPage = 4, perPage = cols * rowsPerPage;
            int pageCount = Math.Max(1, (chkGradeShop.Length + perPage - 1) / perPage);
            var labels = new string[pageCount];
            for (int i = 0; i < pageCount; i++) labels[i] = LangText("商店效果", "ショップ効果");
            _grPager.Labels = labels;
            _grPager.PageCount = pageCount;
            _grPager.PageIndex = _grPage = Math.Max(0, Math.Min(pageCount - 1, _grPage));
            _grNote.Visible = false;
            int gridTop = Ui.S(42);
            int gridH = Math.Max(Ui.S(96), pagerY - Ui.S(4) - gridTop);
            int gapX = Ui.S(8);
            int cw = Math.Max(Ui.S(120), (rw - Ui.S(32) - gapX) / cols);
            int chh = Math.Max(Ui.S(24), Math.Min(Ui.S(34), gridH / rowsPerPage));
            int baseIndex = _grPage * perPage;
            for (int i = 0; i < chkGradeShop.Length; i++)
            {
                var chk = chkGradeShop[i];
                if (chk == null) continue;
                bool vis = i >= baseIndex && i < baseIndex + perPage;
                chk.Visible = vis;
                if (!vis) continue;
                int local = i - baseIndex;
                int col = local / rowsPerPage, row = local % rowsPerPage;
                chk.SetBounds(Ui.S(16) + col * (cw + gapX), gridTop + row * chh, cw, chh - Ui.S(2));
            }
        }

        // ============================================================
        // TOASYS：系统数据 / 角色杀敌数
        // ============================================================
        private void BuildToasysPages()
        {
            BuildToasysSystem();
            BuildToasysKills();
        }

        private void BuildToasysSystem()
        {
            var page = tabSystem;
            var groups = new List<GroupBox>();
            foreach (Control c in page.Controls) if (c is GroupBox) groups.Add((GroupBox)c);
            page.Controls.Clear();
            page.AutoScroll = false;
            _sysCards.Clear();
            for (int i = 0; i < groups.Count; i++)
            {
                var card = RestyleGroupToCard(page, groups[i]);
                _sysCards.Add(card);
            }
            _sysPager = new UiPager { Visible = false, BackColor = Ui.Paper };
            _sysPager.PageChanged += (s, e) => { _sysPage = _sysPager.PageIndex; LayoutToasysPage(page); };
            page.Controls.Add(_sysPager);
            _sysPager.BringToFront();
        }

        private void BuildToasysKills()
        {
            var page = tabSystemKills;
            GroupBox gb = null;
            foreach (Control c in page.Controls) if (c is GroupBox) { gb = (GroupBox)c; break; }
            page.Controls.Clear();
            page.AutoScroll = false;
            _killsCard = gb != null ? RestyleGroupToCard(page, gb) : null;
        }

        private void StyleCardLabel(Label lbl, bool longText)
        {
            lbl.AutoSize = false;
            if (longText) { lbl.Font = Ui.Font(11f, false); lbl.ForeColor = Ui.Faint3; }
            else { lbl.Font = Ui.Font(12f, false); lbl.ForeColor = Ui.Hex("#3A4942"); }
            lbl.BackColor = Color.White;
            lbl.UseMnemonic = false;
            lbl.TextAlign = ContentAlignment.MiddleLeft;
        }

        /// <summary>把旧 GroupBox 的子控件按「行」重排成纵向表单卡片（TOASYS 页面用）。</summary>
        private UiCard RestyleGroupToCard(TabPage page, GroupBox gb)
        {
            string title = gb.Text ?? "";
            var card = new UiCard();
            page.Controls.Add(card);
            var titleLbl = RLabel(title, 14.5f, true, Ui.Ink, Color.White);
            titleLbl.SetBounds(Ui.S(16), Ui.S(14), Ui.S(560), Ui.S(18));
            card.Controls.Add(titleLbl);

            var children = new List<Control>();
            foreach (Control c in gb.Controls) children.Add(c);
            children.Sort((a, b) => a.Top != b.Top ? a.Top.CompareTo(b.Top) : a.Left.CompareTo(b.Left));

            // 按旧 Top 分行（容差 8px），行内按 Left 排序
            var rows = new List<List<Control>>();
            foreach (var c in children)
            {
                List<Control> row = rows.Count > 0 ? rows[rows.Count - 1] : null;
                if (row == null || Math.Abs(c.Top - row[0].Top) > 8) { row = new List<Control>(); rows.Add(row); }
                row.Add(c);
            }

            int padX = Ui.S(16);
            int labelCol = Ui.S(176);
            int rowH = Ui.S(32);
            int y = Ui.S(42);
            foreach (var row in rows)
            {
                row.Sort((a, b) => a.Left.CompareTo(b.Left));
                Label lbl = null; NumericUpDown num = null; Label trailing = null; ComboBox combo = null; UiSwitch sw = null; UiButton btn = null;
                var others = new List<Control>();
                foreach (var c in row)
                {
                    if (c is NumericUpDown && num == null) num = (NumericUpDown)c;
                    else if (c is Label && lbl == null) lbl = (Label)c;
                    else if (c is Label && lbl != null && trailing == null) trailing = (Label)c;
                    else if (c is ComboBox && combo == null) combo = (ComboBox)c;
                    else if (c is UiSwitch && sw == null) sw = (UiSwitch)c;
                    else if (c is UiButton && btn == null) btn = (UiButton)c;
                    else others.Add(c);
                }

                if (num != null)
                {
                    if (lbl != null)
                    {
                        StyleCardLabel(lbl, false);
                        lbl.SetBounds(padX, y, labelCol - Ui.S(16), rowH - Ui.S(2));
                        card.Controls.Add(lbl);
                        lbl = null;
                    }
                    var host = HostNumber(num, card, Color.White, 12.5f, true, true, HorizontalAlignment.Left, 8);
                    host.SetBounds(padX + labelCol, y - Ui.S(1), Ui.S(200), rowH - Ui.S(3));
                    PlaceNumberInHost(host, num, Ui.S(9), Ui.S(6));
                    if (trailing != null)
                    {
                        StyleCardLabel(trailing, false);
                        trailing.SetBounds(padX + labelCol + Ui.S(212), y, Ui.S(160), rowH - Ui.S(2));
                        card.Controls.Add(trailing);
                    }
                    y += rowH;
                }
                if (lbl != null)
                {
                    bool longLbl = lbl.Height > Ui.S(24);
                    StyleCardLabel(lbl, longLbl);
                    if (longLbl)
                    {
                        lbl.Tag = "__para";
                        lbl.SetBounds(padX, y, Math.Max(Ui.S(200), card.Width - padX * 2), lbl.Height);
                        y += lbl.Height + Ui.S(8);
                    }
                    else
                    {
                        lbl.SetBounds(padX, y, Math.Max(Ui.S(160), card.Width - padX * 2), Ui.S(30));
                        y += Ui.S(36);
                    }
                    card.Controls.Add(lbl);
                }
                if (sw != null)
                {
                    sw.CheckStyle = false;
                    sw.BackColor = Color.White; sw.Font = Ui.Font(12.5f, false); sw.TextColor = Ui.Hex("#2A3346");
                    sw.SetBounds(padX, y, Math.Max(Ui.S(160), card.Width - padX * 2), Ui.S(34));
                    card.Controls.Add(sw);
                    y += Ui.S(42);
                }
                if (btn != null)
                {
                    btn.Kind = UiButtonKind.Primary; btn.BackColor = Color.White; btn.Font = Ui.Font(12.5f, true);
                    // 按当前语言文字宽度自适应，避免英文长按钮（如 Unlock All Collection）首尾被裁
                    int bw = Math.Max(Ui.S(120), btn.PreferredWidth(26));
                    if (bw > Ui.S(300)) bw = Ui.S(300);
                    btn.SetBounds(padX, y, bw, Ui.S(34));
                    card.Controls.Add(btn);
                    y += Ui.S(44);
                }
                if (combo != null)
                {
                    card.Controls.Add(combo);
                    combo.Visible = false;
                    var sel = new UiSelect { DrawFrame = true, BackColor = Color.White, FontPx = 12f, BoldFont = true };
                    sel.Bind(combo);
                    card.Controls.Add(sel);
                    sel.SetBounds(padX + labelCol, y - Ui.S(1), Ui.S(180), Ui.S(32));
                    _sysSelects.Add(sel);
                    y += rowH;
                }
                foreach (var c in others)
                {
                    c.Location = new Point(padX, y);
                    c.BackColor = Color.White;
                    card.Controls.Add(c);
                    y += c.Height + Ui.S(8);
                }
            }
            card.Tag = y + Ui.S(6); // 内容所需高度
            return card;
        }

        private void LayoutToasysPage(TabPage page)
        {
            int W = page.ClientSize.Width, H = page.ClientSize.Height;
            if (W < 100) return;
            int pad = Ui.S(14);
            if (page == tabSystem)
            {
                if (IsCompactLayout(W, H) && _sysCards.Count > 0)
                {
                    // 小窗口：4 张系统卡片分页显示，每页一张满宽卡；下方仍统一刷新文字/开关宽度
                    _sysPager.Visible = true;
                    int pagerH = Ui.S(34);
                    int top = Ui.S(6) + pagerH + Ui.S(6);
                    int areaW = W - pad * 2;
                    int areaH = Math.Max(Ui.S(140), H - top - Ui.S(8));
                    var labels = new string[_sysCards.Count];
                    for (int i = 0; i < _sysCards.Count; i++)
                    {
                        string t = "";
                        foreach (Control c in _sysCards[i].Controls)
                        {
                            var l = c as Label;
                            if (l != null) { t = l.Text ?? ""; break; }
                        }
                        labels[i] = t;
                    }
                    _sysPager.Labels = labels;
                    _sysPager.PageCount = _sysCards.Count;
                    _sysPager.PageIndex = _sysPage = Math.Max(0, Math.Min(_sysCards.Count - 1, _sysPage));
                    _sysPager.SetBounds(pad, Ui.S(6), W - pad * 2, pagerH);
                    _sysPager.BringToFront();
                    for (int i = 0; i < _sysCards.Count; i++)
                    {
                        bool vis = i == _sysPage;
                        _sysCards[i].Visible = vis;
                        if (!vis) continue;
                        int need = _sysCards[i].Tag is int ? (int)_sysCards[i].Tag : areaH;
                        _sysCards[i].SetBounds(pad, top, areaW, Math.Max(Ui.S(140), Math.Min(areaH, Math.Max(need, Ui.S(120)))));
                    }
                }
                else
                {
                    _sysPager.Visible = false;
                    for (int i = 0; i < _sysCards.Count; i++) _sysCards[i].Visible = true;
                    int gap = Ui.S(14);
                    int cw = (W - pad * 2 - gap) / 2;
                    int ch = (H - Ui.S(22) - gap) / 2;
                    int[] ox = { pad, pad + cw + gap, pad, pad + cw + gap };
                    int[] oy = { Ui.S(12), Ui.S(12), Ui.S(12) + ch + gap, Ui.S(12) + ch + gap };
                    for (int i = 0; i < _sysCards.Count && i < 4; i++)
                    {
                        _sysCards[i].SetBounds(ox[i], oy[i], cw, ch);
                    }
                }
            }
            else if (_killsCard != null)
            {
                int needH = _killsCard.Tag is int ? (int)_killsCard.Tag : Ui.S(360);
                _killsCard.SetBounds(pad, Ui.S(12), Math.Min(W - pad * 2, Ui.S(760)), Math.Max(Ui.S(260), needH));
            }
            // 长说明标签按卡片宽度重新拉宽（构建期卡片还没有真实宽度）
            var allCards = new List<UiCard>(_sysCards);
            if (_killsCard != null) allCards.Add(_killsCard);
            foreach (var card in allCards)
            {
                foreach (Control c in card.Controls)
                {
                    var l = c as Label;
                    if (l != null && (l.Tag as string) == "__para" && l.Left == Ui.S(16))
                        l.Width = Math.Max(Ui.S(160), card.Width - Ui.S(32));
                    var swc = c as UiSwitch;
                    if (swc != null) swc.Width = Math.Max(Ui.S(160), card.Width - Ui.S(32));
                }
            }
        }

        // ============================================================
        // 布局分发 + 文字刷新
        // ============================================================
        private void LayoutLegacyPage(TabPage page)
        {
            if (page == null || page == tabGlobal || page == tabCharacter) return;
            try
            {
                if (page == tabItems) LayoutItemsPage();
                else if (page == tabStoryJump) LayoutStoryPage();
                else if (page == tabGradeShop) LayoutShopPage();
                else if (page == tabSystem || page == tabSystemKills) LayoutToasysPage(page);
            }
            catch (Exception ex) { UiLog("LayoutLegacyPage(" + page.Name + ") error: " + ex); }
        }

        private void LayoutStoryPage()
        {
            int W = tabStoryJump.ClientSize.Width, H = tabStoryJump.ClientSize.Height;
            if (W < 100 || _stInfoCard1 == null) return;
            if (IsCompactLayout(W, H)) { LayoutStoryCompact(W, H); return; }
            _stPager.Visible = false;
            _stInfoCard1.Visible = _stInfoCard2.Visible = _stInfoCard3.Visible = _stAbilityCard.Visible = _stContentCard.Visible = true;
            _stTabs.Gap = 24; _stTabs.PadLeft = 18; _stTabs.Invalidate();
            int pad = Ui.S(14), gap = Ui.S(12);
            int topH = Ui.S(100);   // 1180：加「卢克发型」行后增高
            int cw3 = (W - pad * 2 - gap * 2) / 4;
            int x = pad;
            _stInfoCard1.SetBounds(x, Ui.S(12), cw3, topH); x += cw3 + gap;
            _stInfoCard2.SetBounds(x, Ui.S(12), cw3, topH); x += cw3 + gap;
            _stInfoCard3.SetBounds(x, Ui.S(12), cw3, topH); x += cw3 + gap;
            int abW = W - pad - x;
            _stAbilityCard.SetBounds(x, Ui.S(12), abW, topH);
            _stCap1.SetBounds(Ui.S(14), Ui.S(12), cw3 - Ui.S(28), Ui.S(15));
            _stCap2.SetBounds(Ui.S(14), Ui.S(12), cw3 - Ui.S(28), Ui.S(15));
            _stCap3.SetBounds(Ui.S(14), Ui.S(12), cw3 - Ui.S(28), Ui.S(15));
            // 事件/地图名较长时允许折成 2~3 行完整显示，并自动缩字适配卡片高度
            int valH = Ui.S(56);
            FitStoryCardValue(lblStoryCurrentEventVal, cw3 - Ui.S(28), valH);
            FitStoryCardValue(lblStoryCurrentMapVal, cw3 - Ui.S(28), valH);
            FitStoryCardValue(lblStoryCurrentChapterVal, cw3 - Ui.S(28), valH);
            _stAbilTitle.SetBounds(Ui.S(14), Ui.S(11), abW - Ui.S(28), Ui.S(16));
            for (int i = 0; i < 3; i++)
                lblAbilityItems[i].SetBounds(Ui.S(14), Ui.S(30) + i * Ui.S(17), abW - Ui.S(28), Ui.S(16));
            if (_stHairItem != null) _stHairItem.SetBounds(Ui.S(14), Ui.S(30) + 3 * Ui.S(17), abW - Ui.S(28), Ui.S(16));

            int cy = Ui.S(12) + topH + gap;
            _stContentCard.SetBounds(pad, cy, W - pad * 2, H - cy - Ui.S(10));
            _stTabs.SetBounds(0, 0, _stContentCard.Width, Ui.S(46));
            _stHost.SetBounds(0, Ui.S(46), _stContentCard.Width, _stContentCard.Height - Ui.S(46));
            // 白色选项卡条/内容底裁成圆角内区，避免盖住卡片圆角（与角色页内容卡一致）
            ClipToCardInterior(_stTabs, true);
            ClipToCardInterior(_stHost);
            LayoutStoryPanes();
        }

        /// <summary>小窗口：进度页拆为「概览（4 张状态卡 2×2）/ 事件与支线（内容卡满宽）」两页。</summary>
        private void LayoutStoryCompact(int W, int H)
        {
            int pad = Ui.S(10), pagerH = Ui.S(34);
            _stPager.Visible = true;
            _stPager.Labels = new[]
            {
                LangText("概览", "概要"),
                LangText("事件与支线", "イベントとサブクエスト"),
            };
            _stPager.PageCount = 2;
            _stPager.PageIndex = _stPage = Math.Max(0, Math.Min(1, _stPage));
            _stPager.SetBounds(pad, Ui.S(6), W - pad * 2, pagerH);
            _stPager.BringToFront();
            int top = Ui.S(6) + pagerH + Ui.S(6);
            int areaW = W - pad * 2, areaH = Math.Max(Ui.S(120), H - top - Ui.S(8));
            bool overview = _stPage == 0;
            _stInfoCard1.Visible = _stInfoCard2.Visible = _stInfoCard3.Visible = _stAbilityCard.Visible = overview;
            _stContentCard.Visible = !overview;
            if (overview)
            {
                int gap = Ui.S(10);
                int cw = (areaW - gap) / 2;
                int ch = Math.Max(Ui.S(90), (areaH - gap) / 2 - Ui.S(4));
                _stInfoCard1.SetBounds(pad, top, cw, ch);
                _stInfoCard2.SetBounds(pad + cw + gap, top, cw, ch);
                _stInfoCard3.SetBounds(pad, top + ch + gap, cw, ch);
                _stAbilityCard.SetBounds(pad + cw + gap, top + ch + gap, cw, ch);
                LayoutStoryInfoCard(_stInfoCard1, _stCap1, lblStoryCurrentEventVal, cw, ch);
                LayoutStoryInfoCard(_stInfoCard2, _stCap2, lblStoryCurrentMapVal, cw, ch);
                LayoutStoryInfoCard(_stInfoCard3, _stCap3, lblStoryCurrentChapterVal, cw, ch);
                _stAbilTitle.SetBounds(Ui.S(14), Ui.S(10), cw - Ui.S(28), Ui.S(18));
                int lineH = Math.Max(Ui.S(15), Math.Min(Ui.S(19), (ch - Ui.S(34)) / 4));
                for (int i = 0; i < 3; i++)
                    lblAbilityItems[i].SetBounds(Ui.S(14), Ui.S(32) + i * lineH, cw - Ui.S(28), lineH);
                if (_stHairItem != null) _stHairItem.SetBounds(Ui.S(14), Ui.S(32) + 3 * lineH, cw - Ui.S(28), lineH);
            }
            else
            {
                _stTabs.Gap = 16; _stTabs.PadLeft = 14; _stTabs.Invalidate();
                _stContentCard.SetBounds(pad, top, areaW, areaH);
                _stTabs.SetBounds(0, 0, areaW, Ui.S(42));
                _stHost.SetBounds(0, Ui.S(42), areaW, Math.Max(Ui.S(80), areaH - Ui.S(42)));
                ClipToCardInterior(_stTabs, true);
                ClipToCardInterior(_stHost);
                LayoutStoryPanes();
            }
        }

        private void LayoutStoryInfoCard(UiCard card, Label cap, Label val, int cw, int ch)
        {
            cap.SetBounds(Ui.S(14), Ui.S(10), Math.Max(Ui.S(60), cw - Ui.S(28)), Ui.S(16));
            if (val != null) val.SetBounds(Ui.S(14), Ui.S(30), Math.Max(Ui.S(60), cw - Ui.S(28)), Math.Max(Ui.S(24), ch - Ui.S(40)));
        }

        /// <summary>刷新自绘外壳与新控件里直接写入的文字（语言切换 / 初始化完成后调用）。</summary>
        private void RefreshRedesignTexts()
        {
            if (_topBar == null) return;
            if (_tbOpen != null)
            {
                _tbOpen.Text = LangText("打开存档", "セーブを開く");
                _tbSave.Text = LangText("保存", "保存");
                _tbSaveAs.Text = LangText("另存为", "名前を付けて保存");
                _tbTools.Text = LangText("工具", "ツール");
                _tbLang.Text = LanguageConfig.DisplayName(LanguageConfig.Current);
            }
            SetPageTag(tabGlobal, "全局", "全体");
            SetPageTag(tabCharacter, "角色", "キャラ");
            SetPageTag(tabItems, "背包", "バッグ");
            SetPageTag(tabStoryJump, "进度", "進捗");
            SetPageTag(tabGradeShop, "商店", "ショップ");
            SetPageTag(tabSystem, "系统", "システム");
            SetPageTag(tabSystemKills, "杀敌数", "撃破数");
            if (_navStrip != null) _navStrip.RefreshView();

            SetPageTag(subTabStats, "属性", "ステータス");
            SetPageTag(subTabEquip, "装备", "装備");
            SetPageTag(subTabArtes, "术技", "アーツ");
            SetPageTag(subTabADSkill, "附加技能", "追加スキル");
            SetPageTag(subTabTitle, "称号", "称号");
            SetPageTag(subTabCooking, "料理", "料理");
            SetPageTag(subTabFS, "谱石", "FS");
            if (_cSubTabs != null) _cSubTabs.RefreshView();
            if (_cLeftTabs != null)
            {
                _cLeftTabs.SetManualText(0, LangText("基础属性", "基本ステータス"));
                _cLeftTabs.SetManualText(1, LangText("战斗属性", "戦闘ステータス"));
            }
            if (_shopTabs != null)
            {
                _shopTabs.SetManualText(0, LangText("迪恩的店", "ディンの店"));
                _shopTabs.SetManualText(1, LangText("Grade商店", "Gradeショップ"));
                _shopTabs.RefreshView();
            }
            RefreshDinShopTexts();
            if (_cBtnPortrait != null)
            {
                _cBtnPortrait.Text = LangText("查看立绘", "立ち絵を表示");
                _cBtnPortrait.Invalidate();
            }
            if (_cAbility != null)
            {
                _cAbility.SetLocalized(LangText("实际能力", "実性能"), LangText("八项合计", "八項目合計"),
                    new[] { "HP", "TP", LangText("物攻", "物攻"), LangText("物防", "物防"), LangText("谱攻", "譜攻"), LangText("谱防", "譜防"), LangText("敏捷", "敏捷"), LangText("幸运", "運") },
                    new[] { LangText("生存", "生存"), LangText("物理", "物理"), LangText("谱术", "譜術"), LangText("机动", "機動") });
            }
            // 剧情页：MakeStatCard/子标签把构建期文本复制进了新 Label/UiTabStrip，
            // Lang.ApplyTree 只翻隐藏的原 Label/TabPage，可见副本不会更新——这里补刷
            if (_stCap1 != null) { _stCap1.Text = LangText("当前事件", "現在イベント"); _stCap1.Invalidate(); }
            if (_stCap2 != null) { _stCap2.Text = LangText("当前地图", "現在マップ"); _stCap2.Invalidate(); }
            if (_stCap3 != null) { _stCap3.Text = Lang.T("推断章节:", "推定章:").TrimEnd(':', '：'); _stCap3.Invalidate(); }
            if (_stTabs != null)
            {
                // 绑定模式的 UiTabStrip 读 TabPage.Tag，SetManualText 对绑定模式无效
                if (subStoryTab != null && subStoryTab.TabPages.Count >= 3)
                {
                    SetPageTag(subStoryTab.TabPages[0], "主线修改", "メインストーリー編集");
                    SetPageTag(subStoryTab.TabPages[1], "支线修改", "サブクエスト編集");
                    SetPageTag(subStoryTab.TabPages[2], "自定义跳转", "カスタムジャンプ");
                    if (subStoryTab.TabPages.Count >= 4)
                        SetPageTag(subStoryTab.TabPages[3], "记录点", "記録ポイント");
                }
                _stTabs.RefreshView();
            }
            if (chkSideExtras != null) { chkSideExtras.Text = LangText("写入附加效果", "追加効果を書込"); chkSideExtras.Invalidate(); }
            if (_stChapterCap != null) { _stChapterCap.Text = LangText("章节", "章"); _stChapterCap.Invalidate(); }
            if (_stSearchCap != null) { _stSearchCap.Text = LangText("搜索", "検索"); _stSearchCap.Invalidate(); }
            if (_stBranchCap != null) { _stBranchCap.Text = LangText("分支", "シーン"); _stBranchCap.Invalidate(); }
            if (_stAbilTitle != null) { _stAbilTitle.Text = LangText("缪能力（双击切换档位）", "ミュウ能力（ダブルクリック）"); _stAbilTitle.Invalidate(); }
            // 自定义跳转页字段标签（地图ID/事件ID/朝向）
            if (_stCustomCap != null) { _stCustomCap.Text = LangText("跳转参数（十进制）", "ジャンプパラメータ（10進数）"); _stCustomCap.Invalidate(); }
            string[] customCaps = { "地图ID:", "事件ID:", "X:", "Y:", "Z:", "朝向:" };
            string[] customCapsJp = { "マップID:", "イベントID:", "X:", "Y:", "Z:", "向き:" };
            for (int i = 0; i < _stCustomCaps.Length && i < customCaps.Length; i++)
            {
                if (_stCustomCaps[i] == null) continue;
                _stCustomCaps[i].Text = Lang.T(customCaps[i], customCapsJp[i]).TrimEnd(':', '：');
                _stCustomCaps[i].Invalidate();
            }
            // 按钮文字已按语言刷新，重新布局让宽度自适应（英文更长，否则裁字）
            try { LayoutStoryPanes(); } catch { }
            if (_gTiles != null && _gTileCapCn != null)
            {
                for (int i = 0; i < _gTiles.Count && i < _gTileCapCn.Length; i++)
                {
                    _gTiles[i].Caption = LangText(_gTileCapCn[i], _gTileCapJp[i]);
                    _gTiles[i].Invalidate();
                }
            }
            if (_gQuickBtns != null && _gQuickSubCn != null)
            {
                for (int i = 0; i < _gQuickBtns.Count && i < _gQuickSubCn.Length; i++)
                {
                    _gQuickBtns[i].SubText = LangText(_gQuickSubCn[i], _gQuickSubJp[i]);
                    _gQuickBtns[i].Invalidate();
                }
            }
            // 下拉菜单项的语言载体是 ToolStripMenuItem，UiMenuPopup 直接读 item.Text。
            // 构建期 LangText 因 _building 返回中文，而 menuStrip 隐藏后 ApplyTree 未必翻到，
            // 这里显式按中文原文重译，保证原生启动与切语言两条路径都正确。
            if (menuLangCN != null)
            {
                menuLangCN.Text = Lang.T("中文", "中文");
                menuLangJP.Text = Lang.T("日文", "日本語");
                menuLangEN.Text = Lang.T("英文", "英語");
                menuLangReload.Text = Lang.T("重新加载词典", "辞書を再読み込み");
                menuLangCN.Checked = LanguageConfig.Current == Language.CN;
                menuLangJP.Checked = LanguageConfig.Current == Language.JP;
                menuLangEN.Checked = LanguageConfig.Current == Language.EN;
            }
            if (menuToolsCharName != null)
            {
                menuToolsCharName.Text = Lang.T("更改角色名…", "キャラ名変更…");
                menuToolsConvertPs2.Text = Lang.T("PS2 ↔ 3DS 存档转换…", "PS2 ↔ 3DS セーブ変換…");
                if (menuToolsNewInitial != null) menuToolsNewInitial.Text = Lang.T("新建初始存档…", "初期セーブを新規作成…");
                menuToolsBackupSave.Text = Lang.T("保存时备份存档（生成 .bak）", "保存時にバックアップ作成（.bak）");
                if (menuToolsCompactResize != null) menuToolsCompactResize.Text = Lang.T("允许小窗口紧凑布局", "小ウィンドウ表示を許可");
                if (menuHelpAbout != null) menuHelpAbout.Text = Lang.T("关于 TOAHEX…", "バージョン情報…");
            }
            RefreshGlobalSummary();
            RefreshCharCaptions();
            RefreshCharacterSummary();
            UpdateTopBadge();
            UpdateDiscardButtons();
            LayoutTopBar();
            // 语言切换后按钮文本宽度会变（如 Discard / Save File），重新布局当前页让宽度自适应
            try { AdjustToasysButtonWidths(); } catch { }
            try { LayoutCurrentPage(); } catch { }
            Invalidate(true);
            this.Invalidate(true);
        }

        /// <summary>TOASYS 页签运行期才挂载/翻译，按钮宽度需按当前语言文本重新量取，避免英文长文案被裁。</summary>
        private void AdjustToasysButtonWidths()
        {
            if (btnToasysUnlockAll != null)
                btnToasysUnlockAll.Width = Math.Min(Ui.S(300), Math.Max(Ui.S(120), btnToasysUnlockAll.PreferredWidth(28)));
        }

        private void SetPageTag(TabPage p, string cn, string jp)
        {
            if (p == null) return;
            p.Tag = LangText(cn, jp);
        }
    }
}
