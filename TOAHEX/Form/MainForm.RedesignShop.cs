using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TOAHEX
{
    // 商店页·迪恩的店（DIS_I07 脚本变量 var291..336，证据链见 SaveOffsets.SCRIPT_VAR_DIN_* 注释）
    public partial class MainForm
    {
        // 20 个分类名（DIS_I07 文本组 21；下标 i 对应 V291[i] 点数 / V311[i] 等级）
        private static readonly string[] DinCategoryKeys =
        {
            "软糖", "瓶", "战斗用", "C·符", "药草类", "剑", "杖", "枪", "弓", "铠甲类",
            "服装类", "手部防具", "头部防具", "护符", "指环", "纹章", "其他装饰品", "宝石", "娃娃", "阿妮丝"
        };
        private const int DinCategoryCount = 20;

        private UiCard _dinTopCard, _dinGridCard;
        private Label _dinTopTitle, _dinStatusLine1, _dinStatusLine2, _dinGridTitle, _dinNote;
        private readonly Label[] _dinColCat = new Label[4];
        private readonly Label[] _dinColPoints = new Label[4];
        private readonly Label[] _dinColRank = new Label[4];
        private readonly Label[] _dinColPending = new Label[4];
        private readonly UiSwitch[] _dinPendingChecks = new UiSwitch[DinCategoryCount];
        private UiButton _dinClearPendingBtn, _dinMaxAllBtn, _dinGive1Btn, _dinGive10Btn;
        private UiPager _dinPager, _dinCatPager;
        private int _dinPage, _dinCatPage;
        private readonly Label[] _dinCatLabels = new Label[DinCategoryCount];
        private readonly UiNumberBox[] _dinPointNums = new UiNumberBox[DinCategoryCount];
        private readonly UiNumberBox[] _dinRankNums = new UiNumberBox[DinCategoryCount];
        private readonly UiFieldPanel[] _dinPointHosts = new UiFieldPanel[DinCategoryCount];
        private readonly UiFieldPanel[] _dinRankHosts = new UiFieldPanel[DinCategoryCount];
        // 委托状态区可编辑字段：0=V331 状态、1=V332 分类掩码、2=V333 委托类型(下拉)、3=V334 累计委托、4=V335 倍率%、5=V336 累计投资
        private readonly Label[] _dinPendingLabels = new Label[6];
        private readonly UiNumberBox[] _dinPendingNums = new UiNumberBox[6];
        private readonly UiFieldPanel[] _dinPendingHosts = new UiFieldPanel[6];
        private UiSelect _dinTypeSel;
        private ComboBox _dinTypeCmb;
        private const int DinTypeOptionCount = 5; // 0..4

        private UiButton MakeDinToolButton(string text, EventHandler onClick)
        {
            var b = new UiButton();
            b.Text = text;
            b.Kind = UiButtonKind.Soft;
            b.BackColor = Color.White;
            b.Font = Ui.Font(12f, true);
            b.Visible = true;
            b.Click += onClick;
            return b;
        }

        private void BuildDinShopPane()
        {
            var pane = _shopPaneDin;
            if (pane == null) return;
            pane.Controls.Clear();

            _dinTopCard = new UiCard();
            _dinGridCard = new UiCard();
            pane.Controls.Add(_dinTopCard);
            pane.Controls.Add(_dinGridCard);

            _dinTopTitle = RLabel(LangText("迪恩的店 · 委托状态", "ディンの店 · 依頼状況"), 14.5f, true, Ui.Ink, Color.White);
            _dinTopCard.Controls.Add(_dinTopTitle);

            _dinStatusLine1 = RLabel("-", 12.5f, true, Ui.Ink, Color.White);
            _dinStatusLine1.AutoEllipsis = false;
            _dinStatusLine1.TextAlign = ContentAlignment.TopLeft;
            _dinStatusLine2 = RLabel("-", 11.5f, false, Ui.Hex("#3A4942"), Color.White);
            _dinStatusLine2.AutoEllipsis = false;
            _dinStatusLine2.TextAlign = ContentAlignment.TopLeft;
            _dinTopCard.Controls.Add(_dinStatusLine1);
            _dinTopCard.Controls.Add(_dinStatusLine2);

            string[] pendingCaps =
            {
                LangText("委托状态:", "依頼状態:"),
                LangText("分类掩码:", "分類マスク:"),
                LangText("委托类型:", "依頼タイプ:"),
                LangText("累计委托:", "依頼回数:"),
                LangText("倍率%:", "倍率%:"),
                LangText("累计投资:", "投資累計:")
            };
            int[] pendingMax =
            {
                SaveOffsets.DIN_STATUS_MAX, SaveOffsets.DIN_MASK_MAX, SaveOffsets.DIN_STEP_MAX,
                SaveOffsets.DIN_ORDER_COUNT_MAX, SaveOffsets.DIN_RATE_MAX, SaveOffsets.DIN_INVEST_MAX
            };
            for (int k = 0; k < 6; k++)
            {
                _dinPendingLabels[k] = RLabel(pendingCaps[k], 11f, false, Ui.Hex("#3A4942"), Color.White);
                _dinTopCard.Controls.Add(_dinPendingLabels[k]);
                if (k == 2)
                {
                    // V333 委托类型：下拉选择 0=不投资 / 1=小额 / 2=中额 / 3=大额 / 4=到货分支
                    _dinTypeCmb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
                    _dinTypeCmb.SelectedIndexChanged += OnDinTypeChanged;
                    _dinTopCard.Controls.Add(_dinTypeCmb);
                    _dinTypeSel = new UiSelect { DrawFrame = true, BackColor = Color.White, FontPx = 11.5f, BoldFont = true, Radius = 8 };
                    _dinTypeSel.Bind(_dinTypeCmb);
                    _dinTypeSel.Visible = true;
                    _dinTopCard.Controls.Add(_dinTypeSel);
                    continue;
                }
                var num = new UiNumberBox { Minimum = 0, Maximum = pendingMax[k] };
                num.ValueChanged += OnDinPendingFieldChanged;
                _dinPendingNums[k] = num;
                _dinPendingHosts[k] = HostNumber(num, _dinTopCard, Color.White, 11.5f, true, true, HorizontalAlignment.Left, 8);
            }

            _dinClearPendingBtn = MakeDinToolButton(LangText("清除进行中委托", "進行中の依頼をクリア"), btnDinClearPending_Click);
            _dinTopCard.Controls.Add(_dinClearPendingBtn);

            _dinGridTitle = RLabel(LangText("分类点数与等级（20 类）", "分類ポイントと依頼レベル（20種）"), 14.5f, true, Ui.Ink, Color.White);
            _dinGridCard.Controls.Add(_dinGridTitle);

            _dinMaxAllBtn = MakeDinToolButton(LangText("全分类满级", "全分類を最大に"), btnDinMaxAll_Click);
            _dinGive1Btn = MakeDinToolButton(LangText("补充交易品 ×1", "交易品を補充 ×1"), btnDinGiveGoods_Click);
            _dinGive1Btn.Tag = 1;
            _dinGive10Btn = MakeDinToolButton(LangText("补充交易品 ×10", "交易品を補充 ×10"), btnDinGiveGoods_Click);
            _dinGive10Btn.Tag = 10;
            _dinGridCard.Controls.Add(_dinMaxAllBtn);
            _dinGridCard.Controls.Add(_dinGive1Btn);
            _dinGridCard.Controls.Add(_dinGive10Btn);

            for (int c = 0; c < 4; c++)
            {
                _dinColCat[c] = RLabel(LangText("分类", "分類"), 11f, true, Ui.Faint, Color.White);
                _dinColPoints[c] = RLabel(LangText("点数", "ポイント"), 11f, true, Ui.Faint, Color.White);
                _dinColRank[c] = RLabel(LangText("等级", "レベル"), 11f, true, Ui.Faint, Color.White);
                _dinColPending[c] = RLabel(LangText("委托中", "依頼中"), 11f, true, Ui.Faint, Color.White);
                _dinGridCard.Controls.Add(_dinColCat[c]);
                _dinGridCard.Controls.Add(_dinColPoints[c]);
                _dinGridCard.Controls.Add(_dinColRank[c]);
                _dinGridCard.Controls.Add(_dinColPending[c]);
            }

            for (int i = 0; i < DinCategoryCount; i++)
            {
                var lbl = RLabel(Lang.T(DinCategoryKeys[i]), 11.5f, false, Ui.Hex("#2A3831"), Color.White);
                lbl.TextAlign = ContentAlignment.MiddleLeft;
                lbl.AutoEllipsis = true;
                _dinCatLabels[i] = lbl;
                _dinGridCard.Controls.Add(lbl);

                int idx = i;
                var pnum = new UiNumberBox { Minimum = 0, Maximum = SaveOffsets.DIN_POINTS_MAX };
                pnum.ValueChanged += (s, e) => OnDinPointChanged(idx);
                _dinPointNums[i] = pnum;
                _dinPointHosts[i] = HostNumber(pnum, _dinGridCard, Color.White, 12f, true, true, HorizontalAlignment.Left, 8);

                var rnum = new UiNumberBox { Minimum = 0, Maximum = SaveOffsets.DIN_RANK_MAX };
                rnum.ValueChanged += (s, e) => OnDinRankChanged(idx);
                _dinRankNums[i] = rnum;
                _dinRankHosts[i] = HostNumber(rnum, _dinGridCard, Color.White, 12f, true, true, HorizontalAlignment.Left, 8);

                var chk = new UiSwitch { CheckStyle = true, Text = "", BackColor = Color.White, TextColor = Ui.Hex("#2A3831") };
                chk.CheckedChanged += (s, e) => OnDinCategoryPendingToggled(idx);
                _dinPendingChecks[i] = chk;
                _dinGridCard.Controls.Add(chk);
            }

            _dinNote = RLabel(LangText(
                "等级 0~3，点数 0~9999；全分类满级＝点数 900／等级 3（等同游戏内调试“全制作可能状态”）。\n" +
                "委托状态/掩码/委托类型属进行中委托内部值，乱改可能影响下次到货；累计委托/倍率/投资为统计与结算参数。\n" +
                "补充交易品＝ID 126~189 各加指定数量（上限 99）。修改后需完全退出游戏重新读档生效。",
                "レベル 0~3、ポイント 0~9999。全分類最大＝ポイント 900／レベル 3（ゲーム内デバッグ「全制作可能」と同等）。\n" +
                "依頼状態/マスク/依頼タイプは進行中依頼の内部値で、変更すると次回の到着精算に影響する場合があります。依頼回数/倍率/投資累計は統計・精算用です。\n" +
                "交易品補充＝ID 126~189 を指定数追加（上限 99）。変更後はゲームを完全に終了して読み直すと反映されます。"), 11f, false, Ui.Hex("#8A9690"), Color.White);
            _dinNote.AutoSize = false;
            _dinGridCard.Controls.Add(_dinNote);

            // 小窗口翻页：页 0=委托状态，页 1=分类与交易品（20 类分 2 页）
            _dinPager = new UiPager { Visible = false, BackColor = Ui.Paper };
            _dinPager.PageChanged += (s, e) =>
            {
                _dinPage = _dinPager.PageIndex;
                if (_shopPaneDin != null && _shopPaneDin.Width > 100) LayoutDinShopPane(_shopPaneDin.Width, _shopPaneDin.Height);
            };
            pane.Controls.Add(_dinPager);
            _dinPager.BringToFront();
            _dinCatPager = new UiPager { Visible = false, BackColor = Color.White };
            _dinCatPager.PageChanged += (s, e) =>
            {
                _dinCatPage = _dinCatPager.PageIndex;
                if (_shopPaneDin != null && _shopPaneDin.Width > 100) LayoutDinShopPane(_shopPaneDin.Width, _shopPaneDin.Height);
            };
            _dinGridCard.Controls.Add(_dinCatPager);
            _dinCatPager.BringToFront();
        }

        private void LayoutDinShopPane(int W, int H)
        {
            if (W < 100 || _dinTopCard == null || _dinGridCard == null) return;
            if (UiSettings.CompactResizeEnabled && (W < Ui.S(1060) || H < Ui.S(500))) { LayoutDinShopCompact(W, H); return; }
            _dinPager.Visible = false;
            _dinCatPager.Visible = false;
            _dinTopCard.Visible = true;
            _dinGridCard.Visible = true;
            _dinNote.Visible = true;
            for (int i = 0; i < DinCategoryCount; i++)
            {
                if (_dinCatLabels[i] != null) _dinCatLabels[i].Visible = true;
                if (_dinPointHosts[i] != null) _dinPointHosts[i].Visible = true;
                if (_dinRankHosts[i] != null) _dinRankHosts[i].Visible = true;
                if (_dinPendingChecks[i] != null) _dinPendingChecks[i].Visible = true;
            }
            for (int c = 0; c < 4; c++)
            {
                if (_dinColCat[c] != null) _dinColCat[c].Visible = true;
                if (_dinColPoints[c] != null) _dinColPoints[c].Visible = true;
                if (_dinColRank[c] != null) _dinColRank[c].Visible = true;
                if (_dinColPending[c] != null) _dinColPending[c].Visible = true;
            }
            int pad = Ui.S(14);
            int cardW = W - pad * 2;
            int tw = cardW;
            int innerW = Math.Max(Ui.S(120), tw - Ui.S(32));
            int clearW = Math.Max(Ui.S(120), _dinClearPendingBtn.PreferredWidth(22));
            // 状态两行允许换行：卡片高度随当前语言文字行数伸缩，避免中日英任何语言被省略号截断
            int s1Y = Ui.S(38);
            int s1H = Math.Max(Ui.S(20), Ui.TextHeightWrapped(_dinStatusLine1.Text ?? "", _dinStatusLine1.Font, innerW) + Ui.S(2));
            int s2Y = s1Y + s1H + Ui.S(2);
            int s2H = Math.Max(Ui.S(18), Ui.TextHeightWrapped(_dinStatusLine2.Text ?? "", _dinStatusLine2.Font, innerW) + Ui.S(2));
            int fy = s2Y + s2H + Ui.S(8);
            int topH = fy + Ui.S(28) + Ui.S(12);
            int maxTop = Math.Max(Ui.S(128), H - Ui.S(220));
            if (topH > maxTop) topH = maxTop;
            _dinTopCard.SetBounds(pad, Ui.S(10), cardW, topH);
            int gy = Ui.S(10) + topH + Ui.S(12);
            int gridH = Math.Max(Ui.S(160), H - gy - Ui.S(10));
            _dinGridCard.SetBounds(pad, gy, cardW, gridH);

            // 顶部状态卡
            _dinClearPendingBtn.SetBounds(tw - Ui.S(16) - clearW, Ui.S(6), clearW, Ui.S(32));
            _dinTopTitle.SetBounds(Ui.S(16), Ui.S(12), Math.Max(Ui.S(120), tw - Ui.S(32) - clearW - Ui.S(8)), Ui.S(20));
            _dinStatusLine1.SetBounds(Ui.S(16), s1Y, innerW, s1H);
            _dinStatusLine2.SetBounds(Ui.S(16), s2Y, innerW, s2H);
            int[] pendingW = { Ui.S(46), Ui.S(80), Ui.S(230), Ui.S(80), Ui.S(56), Ui.S(96) };
            // 标签宽度按实际文案动态算（JP/EN 更长）；若整行超出卡片宽度，优先压缩"委托类型"下拉，其次均摊压缩数字框
            int[] pendingLw = new int[6];
            int rowGap = Ui.S(12);
            int fxA = Ui.S(16), available = tw - Ui.S(16) - Ui.S(16);
            int need = 0;
            for (int k = 0; k < 6; k++)
            {
                pendingLw[k] = Math.Max(Ui.S(30), Ui.TextWidth(_dinPendingLabels[k].Text ?? "", _dinPendingLabels[k].Font) + Ui.S(4));
                need += pendingLw[k] + Ui.S(2) + Ui.S(2) + pendingW[k] + (k < 5 ? rowGap : 0);
            }
            int excess = need - available;
            if (excess > 0)
            {
                int cut = Math.Min(excess, Math.Max(0, pendingW[2] - Ui.S(130)));
                pendingW[2] -= cut; excess -= cut;
            }
            if (excess > 0)
            {
                // 已经很窄：把各数字框压到最低可用宽度
                int[] minW = { Ui.S(40), Ui.S(64), 0, Ui.S(64), Ui.S(46), Ui.S(80) };
                for (int k = 5; k >= 0 && excess > 0; k--)
                {
                    if (k == 2) continue;
                    int cut = Math.Min(excess, Math.Max(0, pendingW[k] - minW[k]));
                    pendingW[k] -= cut; excess -= cut;
                }
            }
            int fx = fxA;
            for (int k = 0; k < 6; k++)
            {
                var cap = _dinPendingLabels[k];
                int lw = pendingLw[k];
                cap.SetBounds(fx, fy + Ui.S(4), lw, Ui.S(20));
                fx += lw + Ui.S(2);
                if (k == 2)
                {
                    _dinTypeSel.SetBounds(fx, fy, pendingW[k], Ui.S(28));
                }
                else
                {
                    _dinPendingHosts[k].SetBounds(fx, fy, pendingW[k], Ui.S(28));
                    PlaceNumberInHost(_dinPendingHosts[k], _dinPendingNums[k], Ui.S(8), Ui.S(4));
                }
                fx += pendingW[k] + rowGap;
            }

            // 分类网格卡
            int cw = _dinGridCard.Width, gh = _dinGridCard.Height;
            int b10 = Math.Max(Ui.S(120), _dinGive10Btn.PreferredWidth(20));
            int b1 = Math.Max(Ui.S(112), _dinGive1Btn.PreferredWidth(20));
            int bm = Math.Max(Ui.S(112), _dinMaxAllBtn.PreferredWidth(20));
            int bx = cw - Ui.S(16);
            // 与其它页 Soft 工具按钮统一 32px 高：28px 高配 12px 粗体时底部留白过窄，文字下缘视觉上像被切掉
            bx -= b10; _dinGive10Btn.SetBounds(bx, Ui.S(6), b10, Ui.S(32));
            bx -= Ui.S(8) + b1; _dinGive1Btn.SetBounds(bx, Ui.S(6), b1, Ui.S(32));
            bx -= Ui.S(8) + bm; _dinMaxAllBtn.SetBounds(bx, Ui.S(6), bm, Ui.S(32));
            _dinGridTitle.SetBounds(Ui.S(16), Ui.S(12), Math.Max(Ui.S(100), bx - Ui.S(24)), Ui.S(20));

            int noteH = Ui.S(70);
            int noteY = Math.Max(Ui.S(60), gh - noteH - Ui.S(10));
            _dinNote.SetBounds(Ui.S(16), noteY, cw - Ui.S(32), noteH);

            int gridTop = Ui.S(48);   // 按钮底 38px + 10px 间隔（32px 高按钮不再显得下沿被裁）
            int gridBottom = noteY - Ui.S(6);
            int headH = Ui.S(20);
            // 4 列 × 5 行：每行高度可放宽到 32px，数字框宿主 28px（不再挤压 20px 导致原生上下按钮露边/文字发挤），
            // 且在最小窗口高度下也不会压到下方说明文字。
            const int gridCols = 4;
            const int rowsPerCol = DinCategoryCount / gridCols; // 5
            int rowH = Math.Max(Ui.S(26), Math.Min(Ui.S(32), (gridBottom - gridTop - headH) / rowsPerCol));
            int colGap = Ui.S(12);
            int colW = (cw - Ui.S(32) - colGap * (gridCols - 1)) / gridCols;
            int pointW = Ui.S(66);
            int rankW = Ui.S(48);
            int checkW = Ui.S(42);   // 需容纳表头「委托中」3 字（26px 会截成「委」）
            int innerGap = Ui.S(4);
            int nameW = Math.Max(Ui.S(68), colW - pointW - rankW - checkW - innerGap * 3);

            for (int i = 0; i < DinCategoryCount; i++)
            {
                int col = i / rowsPerCol;
                int row = i % rowsPerCol;
                int x0 = Ui.S(16) + col * (colW + colGap);
                int y = gridTop + headH + row * rowH;
                int px = x0 + nameW + innerGap;
                int rx = px + pointW + innerGap;
                int cx = rx + rankW + innerGap;
                if (row == 0)
                {
                    _dinColCat[col].SetBounds(x0, gridTop, nameW, Ui.S(18));
                    _dinColPoints[col].SetBounds(px, gridTop, pointW, Ui.S(18));
                    _dinColRank[col].SetBounds(rx, gridTop, rankW, Ui.S(18));
                    _dinColPending[col].SetBounds(cx, gridTop, checkW, Ui.S(18));
                }
                _dinCatLabels[i].SetBounds(x0, y, nameW, rowH - Ui.S(2));
                _dinPointHosts[i].SetBounds(px, y, pointW, rowH - Ui.S(4));
                PlaceNumberInHost(_dinPointHosts[i], _dinPointNums[i], Ui.S(8), Ui.S(4));
                _dinRankHosts[i].SetBounds(rx, y, rankW, rowH - Ui.S(4));
                PlaceNumberInHost(_dinRankHosts[i], _dinRankNums[i], Ui.S(8), Ui.S(4));
                _dinPendingChecks[i].SetBounds(cx + Ui.S(2), y, checkW, rowH - Ui.S(4));
            }
            if (Environment.GetEnvironmentVariable("TOAHEX_DIN_DEBUG") == "1")
            {
                UiLog("DIN LAYOUT W=" + W + " H=" + H + " pageW=" + tabGradeShop.ClientSize.Width
                    + " host=" + _shopHost.Bounds + " pane=" + _shopPaneDin.Bounds
                    + " top=" + _dinTopCard.Bounds + " grid=" + _dinGridCard.Bounds
                    + " lastFx=" + fx + " clear=" + _dinClearPendingBtn.Bounds
                    + " maxBtn=" + _dinMaxAllBtn.Bounds + " b1=" + _dinGive1Btn.Bounds + " b10=" + _dinGive10Btn.Bounds
                    + " colW=" + colW + " nameW=" + (Math.Max(Ui.S(80), colW - pointW - rankW - checkW - innerGap * 3))
                    + " pointW=" + pointW + " rankW=" + rankW + " rowH=" + rowH
                    + " note=" + _dinNote.Bounds + " topTitle=" + _dinTopTitle.Bounds
                    + " status1=" + _dinStatusLine1.Bounds + " status2=" + _dinStatusLine2.Bounds
                    + " row0=[" + _dinCatLabels[0].Bounds + "][" + _dinPointHosts[0].Bounds + "][" + _dinRankHosts[0].Bounds + "][" + _dinPendingChecks[0].Bounds + "]"
                    + " rowCol1=[" + _dinCatLabels[10].Bounds + "][" + _dinPointHosts[10].Bounds + "]");
                try
                {
                    var n0 = _dinPointNums[0];
                    var sb = new System.Text.StringBuilder();
                    sb.Append("DIN NUM0 num=" + n0.Bounds + " fontH=" + n0.Font.Height + " pref=" + n0.PreferredSize + " host=" + _dinPointHosts[0].Bounds);
                    DumpChildCtl(n0, sb, "num");
                    DumpChildCtl(_dinPointHosts[0], sb, "host");
                    UiLog(sb.ToString());
                }
                catch { }
            }
        }


        /// <summary>小窗口：迪恩的店拆为「委托状态 / 分类与交易品」两页；分类网格 2 列×5 行，分 2 页（共 20 类）。</summary>
        private void LayoutDinShopCompact(int W, int H)
        {
            int pad = Ui.S(12), pagerH = Ui.S(34);
            _dinPager.Visible = true;
            _dinPager.Labels = new[]
            {
                LangText("委托状态", "依頼状況"),
                LangText("分类与交易品", "分類と交易品"),
            };
            _dinPager.PageCount = 2;
            _dinPager.PageIndex = _dinPage = Math.Max(0, Math.Min(1, _dinPage));
            _dinPager.SetBounds(pad, Ui.S(4), W - pad * 2, pagerH);
            _dinPager.BringToFront();
            int top = Ui.S(4) + pagerH + Ui.S(6);
            int areaW = W - pad * 2, areaH = Math.Max(Ui.S(140), H - top - Ui.S(6));
            if (_dinPage == 0)
            {
                _dinTopCard.Visible = true; _dinGridCard.Visible = false;
                _dinCatPager.Visible = false;
                _dinTopCard.SetBounds(pad, top, areaW, areaH);
                LayoutDinTopCompact(areaW, areaH);
            }
            else
            {
                _dinTopCard.Visible = false; _dinGridCard.Visible = true;
                _dinGridCard.SetBounds(pad, top, areaW, areaH);
                LayoutDinGridCompact(areaW, areaH);
            }
        }

        private void LayoutDinTopCompact(int w, int h)
        {
            int clearW = Math.Max(Ui.S(116), _dinClearPendingBtn.PreferredWidth(20));
            _dinClearPendingBtn.SetBounds(w - Ui.S(16) - clearW, Ui.S(8), clearW, Ui.S(32));
            _dinTopTitle.SetBounds(Ui.S(16), Ui.S(12), Math.Max(Ui.S(80), w - Ui.S(32) - clearW - Ui.S(8)), Ui.S(20));
            int innerW = Math.Max(Ui.S(120), w - Ui.S(32));
            int s1Y = Ui.S(46);
            int s1H = Math.Max(Ui.S(20), Ui.TextHeightWrapped(_dinStatusLine1.Text ?? "", _dinStatusLine1.Font, innerW) + Ui.S(2));
            int s2Y = s1Y + s1H + Ui.S(2);
            int s2H = Math.Max(Ui.S(18), Ui.TextHeightWrapped(_dinStatusLine2.Text ?? "", _dinStatusLine2.Font, innerW) + Ui.S(2));
            _dinStatusLine1.SetBounds(Ui.S(16), s1Y, innerW, s1H);
            _dinStatusLine2.SetBounds(Ui.S(16), s2Y, innerW, s2H);
            int fy = s2Y + s2H + Ui.S(10);
            int colGap = Ui.S(10);
            int cellW = Math.Max(Ui.S(80), (w - Ui.S(32) - colGap * 2) / 3);
            int rowStep = Ui.S(50);
            for (int k = 0; k < 6; k++)
            {
                int col = k % 3, row = k / 3;
                int x = Ui.S(16) + col * (cellW + colGap);
                int y = fy + row * rowStep;
                _dinPendingLabels[k].SetBounds(x, y, cellW, Ui.S(16));
                if (k == 2)
                {
                    _dinTypeSel.SetBounds(x, y + Ui.S(18), cellW, Ui.S(28));
                }
                else
                {
                    _dinPendingHosts[k].SetBounds(x, y + Ui.S(18), cellW, Ui.S(28));
                    PlaceNumberInHost(_dinPendingHosts[k], _dinPendingNums[k], Ui.S(8), Ui.S(4));
                }
            }
        }

        private void LayoutDinGridCompact(int w, int h)
        {
            int b10 = Math.Max(Ui.S(112), _dinGive10Btn.PreferredWidth(18));
            int b1 = Math.Max(Ui.S(104), _dinGive1Btn.PreferredWidth(18));
            int bm = Math.Max(Ui.S(104), _dinMaxAllBtn.PreferredWidth(18));
            int titleW = Math.Max(Ui.S(120), Ui.TextWidth(_dinGridTitle.Text ?? "", _dinGridTitle.Font) + Ui.S(10));
            bool sameRow = titleW + bm + b1 + b10 + Ui.S(24) * 3 <= w;
            int btnY = sameRow ? Ui.S(8) : Ui.S(34);
            int bx = w - Ui.S(16);
            bx -= b10; _dinGive10Btn.SetBounds(bx, btnY, b10, Ui.S(28));
            bx -= Ui.S(8) + b1; _dinGive1Btn.SetBounds(bx, btnY, b1, Ui.S(28));
            bx -= Ui.S(8) + bm; _dinMaxAllBtn.SetBounds(bx, btnY, bm, Ui.S(28));
            _dinGridTitle.SetBounds(Ui.S(16), sameRow ? Ui.S(12) : Ui.S(8), Math.Max(Ui.S(80), sameRow ? bx - Ui.S(24) : titleW), Ui.S(20));
            int gridTop = sameRow ? Ui.S(44) : Ui.S(68);

            int pagerH = Ui.S(32);
            int pagerY = h - pagerH - Ui.S(8);
            _dinCatPager.Visible = true;
            _dinCatPager.Labels = new[] { LangText("分类点数", "分類ポイント"), LangText("分类点数", "分類ポイント") };
            _dinCatPager.PageCount = 2;
            _dinCatPager.PageIndex = _dinCatPage = Math.Max(0, Math.Min(1, _dinCatPage));
            _dinCatPager.SetBounds(Ui.S(16), pagerY, w - Ui.S(32), pagerH);
            _dinCatPager.BringToFront();
            _dinNote.Visible = false;

            int headH = Ui.S(20);
            int gridBottom = pagerY - Ui.S(6);
            int rowH = Math.Max(Ui.S(26), Math.Min(Ui.S(40), (gridBottom - gridTop - headH) / 5));
            int cols = 2, rowsPerPage = 5, perPage = cols * rowsPerPage;
            for (int c = 0; c < 4; c++)
            {
                bool visCol = c < cols;
                if (_dinColCat[c] != null) _dinColCat[c].Visible = visCol;
                if (_dinColPoints[c] != null) _dinColPoints[c].Visible = visCol;
                if (_dinColRank[c] != null) _dinColRank[c].Visible = visCol;
                if (_dinColPending[c] != null) _dinColPending[c].Visible = visCol;
            }
            int colGap = Ui.S(12);
            int colW = Math.Max(Ui.S(180), (w - Ui.S(32) - colGap) / cols);
            int pointW = Ui.S(66), rankW = Ui.S(46), checkW = Ui.S(40), innerGap = Ui.S(4);
            int nameW = Math.Max(Ui.S(64), colW - pointW - rankW - checkW - innerGap * 3);
            for (int i = 0; i < DinCategoryCount; i++)
            {
                bool vis = i / perPage == _dinCatPage;
                if (_dinCatLabels[i] != null) _dinCatLabels[i].Visible = vis;
                if (_dinPointHosts[i] != null) _dinPointHosts[i].Visible = vis;
                if (_dinRankHosts[i] != null) _dinRankHosts[i].Visible = vis;
                if (_dinPendingChecks[i] != null) _dinPendingChecks[i].Visible = vis;
                if (!vis) continue;
                int local = i % perPage;
                int col = local / rowsPerPage, row = local % rowsPerPage;
                int x0 = Ui.S(16) + col * (colW + colGap);
                int y = gridTop + headH + row * rowH;
                int px = x0 + nameW + innerGap;
                int rx = px + pointW + innerGap;
                int cx = rx + rankW + innerGap;
                if (row == 0)
                {
                    _dinColCat[col].SetBounds(x0, gridTop, nameW, Ui.S(18));
                    _dinColPoints[col].SetBounds(px, gridTop, pointW, Ui.S(18));
                    _dinColRank[col].SetBounds(rx, gridTop, rankW, Ui.S(18));
                    _dinColPending[col].SetBounds(cx, gridTop, checkW, Ui.S(18));
                }
                _dinCatLabels[i].SetBounds(x0, y, nameW, rowH - Ui.S(2));
                _dinPointHosts[i].SetBounds(px, y, pointW, rowH - Ui.S(4));
                PlaceNumberInHost(_dinPointHosts[i], _dinPointNums[i], Ui.S(8), Ui.S(4));
                _dinRankHosts[i].SetBounds(rx, y, rankW, rowH - Ui.S(4));
                PlaceNumberInHost(_dinRankHosts[i], _dinRankNums[i], Ui.S(8), Ui.S(4));
                _dinPendingChecks[i].SetBounds(cx + Ui.S(2), y, checkW, rowH - Ui.S(4));
            }
        }


        private static void DumpChildCtl(Control parent, System.Text.StringBuilder sb, string tag)
        {
            foreach (Control c in parent.Controls)
                sb.Append(" | " + tag + ":" + c.GetType().Name + "#" + c.Name + (c.Visible ? "" : "(hid)") + "=" + c.Bounds);
        }

        /// <summary>加载存档后刷新迪恩的店页（点数/等级输入框 + 委托状态文本）。</summary>
        private void LoadDinShopData()
        {
            bool isMain = _saveData != null && _saveData.Type == SaveType.ToaXxx;
            _loading = true;
            try
            {
                for (int i = 0; i < DinCategoryCount; i++)
                {
                    uint pts = isMain ? _saveData.GetDinCategoryPoints(i) : 0u;
                    byte rank = isMain ? _saveData.GetDinCategoryRank(i) : (byte)0;
                    if (_dinPointNums[i] != null) SetNumericSafe(_dinPointNums[i], pts);
                    if (_dinRankNums[i] != null) SetNumericSafe(_dinRankNums[i], rank);
                }
                LoadDinPendingBoxes(isMain);
            }
            finally { _loading = false; }
            RefreshDinShopStatus();
        }

        private void LoadDinPendingBoxes(bool isMain)
        {
            if (_dinPendingNums[0] == null) return;
            uint[] vals =
            {
                isMain ? _saveData.GetDinPendingStatus() : 0u,
                isMain ? _saveData.GetDinPendingMask() : 0u,
                isMain ? _saveData.GetDinPendingStep() : 0u,
                isMain ? _saveData.GetDinOrderCount() : 0u,
                isMain ? _saveData.GetDinRate() : 0u,
                isMain ? _saveData.GetDinInvest() : 0u
            };
            for (int k = 0; k < 6; k++)
                if (_dinPendingNums[k] != null) SetNumericSafe(_dinPendingNums[k], vals[k]);
            SyncDinPendingChecks(vals[1]);
            UpdateDinTypeSelector(vals[2]);
        }

        /// <summary>刷新 V333「委托类型」下拉（0=不投资 / 1=小额 / 2=中额 / 3=大额 / 4=到货分支）。</summary>
        private void UpdateDinTypeSelector(uint step)
        {
            if (_dinTypeCmb == null) return;
            _dinTypeCmb.Items.Clear();
            _dinTypeCmb.Items.Add(LangText("不投资进行委托（0）", "投資なしで依頼（0）"));
            _dinTypeCmb.Items.Add(LangText("小额投资委托（1）", "小額投資で依頼（1）"));
            _dinTypeCmb.Items.Add(LangText("中额投资委托（2）", "中額投資で依頼（2）"));
            _dinTypeCmb.Items.Add(LangText("大额投资委托（3）", "大口投資で依頼（3）"));
            _dinTypeCmb.Items.Add(LangText("到货领取分支（4）", "到着受取分岐（4）"));
            if (step <= 4)
            {
                _dinTypeCmb.SelectedIndex = (int)step;
            }
            else
            {
                _dinTypeCmb.Items.Add(string.Format(LangText("其他参数（{0}）", "その他パラメータ（{0}）"), step));
                _dinTypeCmb.SelectedIndex = DinTypeOptionCount;
            }
            if (_dinTypeSel != null) _dinTypeSel.RefreshView();
        }

        private void OnDinTypeChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int idx = _dinTypeCmb.SelectedIndex;
            if (idx < 0 || idx >= DinTypeOptionCount) return; // 「其他参数」行不改写
            _saveData.SetDinPendingStep(idx);
            RefreshDinShopStatus();
        }

        /// <summary>
        /// 按 V332 分类位图同步 20 个「委托中」勾选框（调用方负责 _loading 保护）。
        /// 勾选框始终可编辑并如实反映 V332 位图（即使 V331=0 也不隐藏/禁用，便于直接修改位图）。
        /// </summary>
        private void SyncDinPendingChecks(uint mask)
        {
            for (int i = 0; i < DinCategoryCount; i++)
            {
                if (_dinPendingChecks[i] == null) continue;
                _dinPendingChecks[i].Enabled = true;
                _dinPendingChecks[i].Checked = (mask & (1u << i)) != 0;
            }
        }

        private void OnDinPendingFieldChanged(object sender, EventArgs e)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            if (_dinPendingNums[0] != null) _saveData.SetDinPendingStatus((int)_dinPendingNums[0].Value);
            if (_dinPendingNums[1] != null) _saveData.SetDinPendingMask((int)_dinPendingNums[1].Value);
            if (_dinPendingNums[3] != null) _saveData.SetDinOrderCount((int)_dinPendingNums[3].Value);
            if (_dinPendingNums[4] != null) _saveData.SetDinRate((int)_dinPendingNums[4].Value);
            if (_dinPendingNums[5] != null) _saveData.SetDinInvest((int)_dinPendingNums[5].Value);
            _loading = true;
            try { SyncDinPendingChecks(_saveData.GetDinPendingMask()); }
            finally { _loading = false; }
            RefreshDinShopStatus();
        }

        private void OnDinCategoryPendingToggled(int category)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            uint mask = _saveData.GetDinPendingMask();
            uint bit = 1u << category;
            if (_dinPendingChecks[category].Checked) mask |= bit;
            else mask &= ~bit;
            mask &= (uint)SaveOffsets.DIN_MASK_MAX;
            _saveData.SetDinPendingMask((int)mask);
            _loading = true;
            try { if (_dinPendingNums[1] != null) SetNumericSafe(_dinPendingNums[1], mask); }
            finally { _loading = false; }
            RefreshDinShopStatus();
        }

        /// <summary>语言切换/初始化时刷新分类名与动态状态文本（静态控件由 Lang.ApplyTree 处理）。</summary>
        private void RefreshDinShopTexts()
        {
            if (_dinTopTitle == null) return;
            for (int i = 0; i < DinCategoryCount; i++)
                if (_dinCatLabels[i] != null) _dinCatLabels[i].Text = Lang.T(DinCategoryKeys[i]);
            _loading = true;
            try
            {
                UpdateDinTypeSelector(_saveData != null && _saveData.Type == SaveType.ToaXxx ? _saveData.GetDinPendingStep() : 0u);
            }
            finally { _loading = false; }
            RefreshDinShopStatus();
        }

        private string DinMaskToNames(uint mask)
        {
            var names = new List<string>();
            for (int i = 0; i < DinCategoryCount; i++)
                if ((mask & (1u << i)) != 0) names.Add(Lang.T(DinCategoryKeys[i]));
            return names.Count == 0 ? "-" : string.Join(LangText("、", "、"), names.ToArray());
        }

        private void RefreshDinShopStatus()
        {
            RefreshDinShopStatusCore();
            try
            {
                if (_shopPaneDin != null && _shopPaneDin.Visible && _shopPaneDin.Width > 100)
                    LayoutDinShopPane(_shopPaneDin.Width, _shopPaneDin.Height);
            }
            catch { }
        }

        private void RefreshDinShopStatusCore()
        {
            if (_dinStatusLine1 == null || _dinStatusLine2 == null) return;
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx)
            {
                _dinStatusLine1.Text = "-";
                _dinStatusLine2.Text = "-";
                return;
            }
            uint st = _saveData.GetDinPendingStatus();
            uint mask = _saveData.GetDinPendingMask();
            uint step = _saveData.GetDinPendingStep();
            uint orderCount = _saveData.GetDinOrderCount();
            uint rate = _saveData.GetDinRate();
            uint invest = _saveData.GetDinInvest();

            if (st == 0)
            {
                _dinStatusLine1.Text = LangText("进行中委托：无", "進行中の依頼：なし");
                _dinStatusLine2.Text = string.Format(
                    LangText("累计委托: {0} 次    倍率: {1}%    累计投资: {2:N0} G",
                             "依頼回数: {0} 回    倍率: {1}%    投資累計: {2:N0} G"),
                    orderCount, rate, invest);
                return;
            }

            string typeText;
            if (step == 0) typeText = LangText("不投资委托", "投資なし依頼");
            else if (step == 1) typeText = LangText("小额投资委托", "小額投資依頼");
            else if (step == 2) typeText = LangText("中额投资委托", "中額投資依頼");
            else if (step == 3) typeText = LangText("大额投资委托", "大口投資依頼");
            else if (step == 4) typeText = LangText("到货领取分支", "到着受取分岐");
            else typeText = string.Format(LangText("未知参数({0})", "不明パラメータ({0})"), step);
            string suffix;
            if (st == 3) suffix = LangText("待结算", "精算待ち");
            else if (st == 1) suffix = LangText("待领取", "受取待ち");
            else suffix = string.Format(LangText("状态 {0}", "状態 {0}"), st);
            string typeState = string.Format(LangText("{0}（{1}）", "{0}（{1}）"), typeText, suffix);

            _dinStatusLine1.Text = string.Format(
                LangText("进行中委托：{0}    ｜    {1}", "進行中の依頼：{0}    ｜    {1}"),
                DinMaskToNames(mask), typeState);

            string settleText = step == 4
                ? LangText("到货（可领取）", "到着（受取可能）")
                : string.Format(LangText("批量结算分支（参数 {0}）", "一括精算分岐（パラメータ {0}）"), step);
            _dinStatusLine2.Text = string.Format(
                LangText("结算方式：{0}    累计委托: {1} 次    倍率: {2}%    累计投资: {3:N0} G",
                         "精算方式：{0}    依頼回数: {1} 回    倍率: {2}%    投資累計: {3:N0} G"),
                settleText, orderCount, rate, invest);
        }

        private void OnDinPointChanged(int category)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _saveData.SetDinCategoryPoints(category, (uint)_dinPointNums[category].Value);
        }

        private void OnDinRankChanged(int category)
        {
            if (_loading || _saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _saveData.SetDinCategoryRank(category, (int)_dinRankNums[category].Value);
        }

        private void btnDinClearPending_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _saveData.ClearDinPending();
            _loading = true;
            try { LoadDinPendingBoxes(true); }
            finally { _loading = false; }
            RefreshDinShopStatus();
            statusLabel.Text = LangText("迪恩的店：已清除进行中委托", "ディンの店：進行中の依頼をクリアしました");
        }

        private void btnDinMaxAll_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            _saveData.MaxAllDinCategories();
            _loading = true;
            try
            {
                for (int i = 0; i < DinCategoryCount; i++)
                {
                    if (_dinPointNums[i] != null) SetNumericSafe(_dinPointNums[i], 900);
                    if (_dinRankNums[i] != null) SetNumericSafe(_dinRankNums[i], SaveOffsets.DIN_RANK_MAX);
                }
            }
            finally { _loading = false; }
            RefreshDinShopStatus();
            statusLabel.Text = LangText("迪恩的店：已全部分类满级（点数 900／等级 3）", "ディンの店：全分類を最大にしました（ポイント 900／レベル 3）");
        }

        private void btnDinGiveGoods_Click(object sender, EventArgs e)
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return;
            int qty = 1;
            try { qty = Convert.ToInt32(((Control)sender).Tag); } catch { }
            if (qty < 1) qty = 1;
            int changed = _saveData.AddDinTradeGoods(qty);
            try { RefreshItemsTab(); } catch { }
            if (changed == 0)
                statusLabel.Text = LangText("迪恩的店：64 种交易品均已达上限，未变更", "ディンの店：交易品 64 種は既に上限です");
            else
                statusLabel.Text = string.Format(LangText("迪恩的店：已补充 {0} 种交易品（上限 99）", "ディンの店：交易品 {0} 種を補充しました（上限 99）"), changed);
        }
    }
}
