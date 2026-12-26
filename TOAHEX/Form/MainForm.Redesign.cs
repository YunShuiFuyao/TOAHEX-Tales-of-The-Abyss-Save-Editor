using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace TOAHEX
{
    // redesign-v4：外壳（顶栏/导航/状态条）+ 全局页 + 角色页 + 其余页面主题化
    public partial class MainForm
    {
        // ---------------- 外壳控件 ----------------
        private UiTopBar _topBar;
        private UiStatusBar _statusBar;
        private UiDropOverlay _dropOverlay;
        private Panel _pageHost;
        private UiNavStrip _navStrip;
        private UiButton _tbOpen, _tbSave, _tbSaveAs, _tbTools, _tbLang;
        private ToolStripSeparator _sepToolAbout;
        private System.Windows.Forms.Timer _dirtyTimer;
        private bool _updatingStatusText;
        private bool _lastDirtyState;

        // ---------------- 全局页 ----------------
        private UiCard _gLeft, _gEditCard, _gPartyCard, _gQuickCard;
        private UiPager _gPager;
        private int _gPage;
        private UiCharHeader _gHeader;
        private Label _gSecInfo, _gSecFlags, _gEditTitle, _gEditHint, _gPartyTitle, _gQuickTitle, _gQuickHint, _gLeaderCap;
        private Panel _gLineInfo, _gLineFlags, _gLineEdit, _gLineParty, _gLineQuick;
        private readonly Label[] _gKvKeys = new Label[9];
        private readonly Label[] _gKvVals = new Label[9];
        private Label _gPlatVal, _gSlotVal, _gChapterVal, _gEventVal, _gClearVal;
        private UiNote _gNoteLeft;
        private Label _gFootHint;
        private UiButton _gBtnDiscard, _gBtnSave;
        private readonly List<UiValueTile> _gTiles = new List<UiValueTile>();
        private UiSelect _gDiffSelect, _gLeaderSelect;
        // 全局页数值磁贴共用同一个编辑器（双击磁贴时浮到对应位置）
        private TextBox _gNumEditor;
        private UiValueTile _gEditingTile;
        private GlobalEditClickFilter _gEditClickFilter;
        private readonly List<UiSelect> _gSlotSelects = new List<UiSelect>();
        private readonly List<UiButton> _gQuickBtns = new List<UiButton>();
        private string[] _gQuickSubCn, _gQuickSubJp;
        private string[] _gTileCapCn, _gTileCapJp;
        private bool _gSlotCompact;
        private Panel _gFootLine;

        // ---------------- 角色页（其余字段见 MainForm.RedesignChar.cs） ----------------
        private UiCard _cLeft, _cRosterCard, _cContentCard;
        private UiCharHeader _cHeader;
        private UiTabStrip _cLeftTabs, _cSubTabs;
        private UiAbilityPanel _cAbility;
        private Panel _cLeftBody, _cBasicPane, _cCombatPane, _cFoot, _cStatsPane, _cEquipPane, _cArtesPane, _cAdPane, _cTitlePane;
        private Panel _cFootLine, _cLineTitle;
        private Label _cFootHint, _cTitleCap, _cRosterTitle, _cRosterHint;
        private Panel _cRosterLine;
        private UiButton _cBtnDiscard, _cBtnSave;
        private readonly UiCharacterCard[] _cCards = new UiCharacterCard[7];
        private UiRosterInfoTile _cRosterInfo;
        private readonly UiEquipRowView[] _cEquipRows = new UiEquipRowView[5];
        private UiNote _cEquipNote, _cStatsHint;
        private readonly UiFieldPanel[] _cArteUsagePanels = new UiFieldPanel[25];
        private readonly List<Label> _cCombatCaptions = new List<Label>();
        private readonly List<UiFieldPanel> _cCombatFields = new List<UiFieldPanel>();
        private readonly Dictionary<NumericUpDown, UiFieldPanel> _numHosts = new Dictionary<NumericUpDown, UiFieldPanel>();
        private Label _cStatsBaseCap, _cStatsGrowthCap, _cAdCap, _cTitleCapPane;
        private Panel _cAdLine, _cTitleLine;

        private static readonly string[] EquipSlotEn = { "WEAPON", "ARMOR", "ACCESSORY", "ACCESSORY", "CAPACITY CORE" };
        private static readonly string[] EquipIcons = { "sword", "shield", "ring", "boot", "orb" };
        private static readonly string[] EquipTintBack = { "#FBEAE3", "#E7EEFA", "#EFEBFA", "#E1F2EF", "#DCEFE5" };
        private static readonly string[] EquipTintFore = { "#C0562F", "#3D62AC", "#6A57A8", "#1C8078", "#1B6A51" };
        private static readonly string[] CardNamesEn = { "luke", "tear", "jade", "anise", "guy", "natalia", "asch" };

        /// <summary>整窗合成（WS_EX_COMPOSITED）：子控件自底向上一次性合成，避免启动首帧/重绘逐控件露出导致闪烁。</summary>
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                return cp;
            }
        }

        // ============================================================
        // 初始化
        // ============================================================
        private void InitRedesign()
        {
            try { Ui.Scale = DeviceDpi / 96f; } catch { Ui.Scale = 1f; }
            try
            {
                // DEBUG/自检：TOAHEX_DPI=1.25 可模拟 125% 缩放（DeviceDpi 会覆盖 Ui.InitDpi 的初值）
                string dpiEnv = Environment.GetEnvironmentVariable("TOAHEX_DPI");
                float dpiOv;
                if (!string.IsNullOrEmpty(dpiEnv) && float.TryParse(dpiEnv,
                        System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dpiOv)
                    && dpiOv > 0.5f && dpiOv < 4f) Ui.Scale = dpiOv;
            }
            catch { }
            Ui.ResetFontCache();
            Ui.ClearAvatarCache();

            this.SuspendLayout();
            // 清掉旧外壳（保留对象作逻辑/菜单模型）
            this.Controls.Clear();
            this.BackColor = Ui.Paper;
            this.AutoScaleMode = AutoScaleMode.None;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(Ui.S(1170), Ui.S(688));
            try
            {
                string sz = Environment.GetEnvironmentVariable("TOAHEX_UI_SIZE");
                if (!string.IsNullOrEmpty(sz))
                {
                    var parts = sz.ToLowerInvariant().Split('x');
                    if (parts.Length == 2) this.ClientSize = new Size(int.Parse(parts[0]), int.Parse(parts[1]));
                }
            }
            catch { }
            this.MinimumSize = UiSettings.CompactResizeEnabled
                ? new Size(Ui.S(UiSettings.CompactMinClientW), Ui.S(UiSettings.CompactMinClientH + 20))
                : new Size(Ui.S(1090), Ui.S(680));
            this.Load += (s, e) => { try { ApplyWindowMinSize(); } catch { } };
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

            // 菜单皮肤（隐藏的 menuStrip 及其下拉继续作为逻辑载体）
            menuStrip.Renderer = new UiMenuRenderer();
            menuStrip.Visible = false;
            statusStrip.Visible = false;
            // 把「关于」并入 工具▾ 下拉（菜单栏已隐藏）
            if (!menuTools.DropDownItems.Contains(menuHelpAbout))
            {
                _sepToolAbout = new ToolStripSeparator();
                menuTools.DropDownItems.Add(_sepToolAbout);
                menuTools.DropDownItems.Add(menuHelpAbout);
            }
            menuHelpAbout.Text = LangText("关于 TOAHEX…", "バージョン情報…");
            // 工具菜单里的可选实验功能：允许窗口缩到 640×480 并启用紧凑翻页布局（默认关闭）
            menuToolsCompactResize = new ToolStripMenuItem
            {
                Name = "menuToolsCompactResize",
                CheckOnClick = true,
                Checked = UiSettings.CompactResizeEnabled,
                Text = LangText("允许小窗口紧凑布局", "小ウィンドウ表示を許可"),
            };
            menuToolsCompactResize.Click += (s, e) => OnCompactResizeToggle(menuToolsCompactResize.Checked);
            if (!menuTools.DropDownItems.Contains(menuToolsCompactResize))
            {
                int compactIdx = _sepToolAbout != null ? menuTools.DropDownItems.IndexOf(_sepToolAbout) : -1;
                if (compactIdx >= 0) menuTools.DropDownItems.Insert(compactIdx, menuToolsCompactResize);
                else menuTools.DropDownItems.Add(menuToolsCompactResize);
            }
            // 菜单栏隐藏后快捷键由 MainForm_KeyDown 统一处理，这里仅登记显示文本（浮层右侧显示）
            menuFileOpen.ShortcutKeyDisplayString = "Ctrl+O";
            menuFileSave.ShortcutKeyDisplayString = "Ctrl+S";
            menuFileSaveAs.ShortcutKeyDisplayString = "Ctrl+Shift+S";
            menuFileExit.ShortcutKeyDisplayString = "Ctrl+Q";
            menuHelpAbout.ShortcutKeyDisplayString = "F1";

            // 外壳
            _pageHost = new Panel { BackColor = Ui.Paper, Padding = new Padding(0), Dock = DockStyle.Fill };
            _statusBar = new UiStatusBar { Dock = DockStyle.Bottom, Height = Ui.S(34) };
            _topBar = new UiTopBar { Dock = DockStyle.Top, Height = Ui.S(62) };
            _topBar.BrandLogo = LoadBrandLogo();
            this.Controls.Add(_pageHost);
            this.Controls.Add(_statusBar);
            this.Controls.Add(_topBar);

            statusLabel.TextChanged += (s, e) =>
            {
                if (!_updatingStatusText && _statusBar != null && _saveData != null && !string.IsNullOrEmpty(statusLabel.Text))
                    _statusBar.SetMessage(statusLabel.Text);
            };

            BuildTopBar();

            // TabControl 退居页面模型（隐藏表头），放进 pageHost
            tabControl.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabControl.SizeMode = TabSizeMode.Fixed;
            tabControl.ItemSize = new Size(1, 1);
            tabControl.Appearance = TabAppearance.Normal;
            tabControl.Padding = new Point(0, 0);
            tabControl.BackColor = Ui.Paper;
            tabControl.DrawItem += (s, e) => { };
            tabControl.Dock = DockStyle.None;
            _pageHost.Controls.Add(tabControl);
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(_pageHost, true, null);
                typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(_topBar, true, null);
            }
            catch { }
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(tabControl, true, null);
            }
            catch { }
            tabControl.SelectedIndexChanged += (s, e) =>
            {
                int newIdx = tabControl.SelectedIndex;
                int oldIdx = _lastTabIdx;
                int prevCount = _lastTabCount;
                if (_pageFxActive) FinishPageFx();
                // 切换标签页时（无论点击导航药丸还是代码切换）先提交并退出全局数值编辑态
                if (_gEditingTile != null && newIdx >= 0 && newIdx < tabControl.TabPages.Count
                    && tabControl.TabPages[newIdx] != tabGlobal)
                    CommitGlobalNumberEdit();
                // 进入背包页时按存档最新字节重建表格：角色页换装/全局快捷/剧情跳跃都会改背包数量，
                // 若沿用旧表，“保存当前背包”会把旧值整表写回覆盖这些改动。
                if (newIdx >= 0 && newIdx < tabControl.TabPages.Count && tabControl.TabPages[newIdx] == tabItems)
                {
                    try { if (_saveData != null && _saveData.Type == SaveType.ToaXxx) RefreshItemsTab(); } catch { }
                }
                int count = tabControl.TabPages.Count;
                bool animate = _uiReady && IsHandleCreated && Visible && oldIdx >= 0 && oldIdx != newIdx
                    && prevCount == count && _pendingOldPageSnap != null && UiAnim.Enabled && !_winAnimating;
                Bitmap oldSnap = _pendingOldPageSnap;
                _pendingOldPageSnap = null;
                _lastTabIdx = newIdx; _lastTabCount = count;
                LayoutCurrentPage();
                _navStrip.RefreshView();
                if (_topBar != null) _topBar.Invalidate();
                // Fluent 风格淡入淡出 + 轻微上滑过渡（取代原先显眼的整页果冻摇晃）
                if (animate && oldSnap != null) PlayPageTransition(oldSnap);
                else if (oldSnap != null) { try { oldSnap.Dispose(); } catch { } }
            };
            tabControl.EnabledChanged += (s, e) => { if (_navStrip != null) _navStrip.RefreshView(); UpdateTopBarButtonsEnabled(); };

            foreach (TabPage p in new[] { tabGlobal, tabCharacter, tabItems, tabCooking, tabFSChamber, tabStoryJump, tabGradeShop, tabSystem, tabSystemKills })
            {
                if (p == null) continue;
                p.BackColor = Ui.Paper;
                p.Padding = new Padding(0);
            }

            // 各页
            BuildGlobalPage();
            BuildCharacterPage();
            BuildLegacyPages();

            // 拖放存档遮罩：平时隐藏，拖动文件进入窗口时覆盖整屏显示放置提示
            _dropOverlay = new UiDropOverlay { Visible = false };
            this.Controls.Add(_dropOverlay);
            this.DragOver += MainForm_DragOver;
            this.DragLeave += MainForm_DragLeave;

            _dirtyTimer = new System.Windows.Forms.Timer { Interval = 320 };
            _dirtyTimer.Tick += (s, e) => OnDirtyTick();
            _dirtyTimer.Start();
            // 页面稳定后缓存一帧快照，供点击导航时的 Fluent 过渡做旧页淡出（避免点击瞬间抓屏造成延迟）
            _pageSnapTimer = new System.Windows.Forms.Timer { Interval = 260 };
            _pageSnapTimer.Tick += (s, e) => { _pageSnapTimer.Stop(); try { RefreshPageSnapshotCache(); } catch { } };

            // 全局页数值编辑：点击编辑器以外的任何地方（含空白卡片/标签/其他页面）都要提交退出编辑态。
            // 标签、自绘卡片等控件不可聚焦，不会让 TextBox 触发 LostFocus，因此用消息过滤器兜底。
            _gEditClickFilter = new GlobalEditClickFilter(this);
            Application.AddMessageFilter(_gEditClickFilter);
            this.Deactivate += (s, e) =>
            {
                if (_gNumEditor != null && _gNumEditor.Visible) CommitGlobalNumberEdit();
            };
            this.FormClosed += (s, e) =>
            {
                try { Application.RemoveMessageFilter(_gEditClickFilter); } catch { }
            };

            this.Resize += (s, e) => { if (IsHandleCreated) LayoutShell(); };
            // 初次加载：在窗口首次可见前（Load）完成整页布局，避免先以旧尺寸/默认位置绘制一帧再跳位造成闪烁
            this.Load += (s, e) =>
            {
                try
                {
                    try { if (_pageHost != null) _pageHost.CreateControl(); } catch { }
                    try { if (tabControl != null) tabControl.CreateControl(); } catch { }
                    LayoutShell();
                    _initialLayoutDone = true;
                }
                catch { }
            };
            this.Shown += (s, e) =>
            {
                if (!_initialLayoutDone)
                {
                    try { LayoutShell(); } catch { }
                    _initialLayoutDone = true;
                }
#if DEBUG
                StartDialogShotIfRequested();
                StartUiTourIfRequested();
#endif
            };
            this.ResumeLayout(false);
            // 记录初始页签状态，保证首次切换也能播放过渡动画
            _lastTabIdx = tabControl.SelectedIndex;
            _lastTabCount = tabControl.TabPages.Count;
            _uiReady = true;
        }

        private bool _uiReady, _initialLayoutDone;
        private Rectangle _tabBaseBounds;
        private int _lastTabIdx = -1, _lastTabCount = -1;
        // ---------------- Fluent 页面切换过渡（旧页轻淡出 + 新页轻微上滑落位） ----------------
        private Bitmap _pendingOldPageSnap;
        private Bitmap _pageFxOld;
        private Bitmap _cachedPageSnap;
        private int _cachedPageSnapIdx = -1;
        private System.Windows.Forms.Timer _pageSnapTimer;
        private PageFadeForm _pageFxFade;
        private int _pageFxSeq;
        private bool _pageFxActive;

        /// <summary>覆盖在页面区域上方的无边框淡出层：只承载旧页面快照并逐帧降低 Opacity，不拦截鼠标也不抢焦点。</summary>
        private sealed class PageFadeForm : Form
        {
            private readonly Bitmap _img;

            public PageFadeForm(Bitmap img, Rectangle screenBounds)
            {
                _img = img;
                AllowTransparency = true;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Bounds = screenBounds;
                BackColor = Ui.Paper;
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    // NOACTIVATE | TOOLWINDOW | TRANSPARENT（鼠标穿透，过渡期间仍可正常点击）
                    cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020;
                    return cp;
                }
            }

            protected override void OnPaintBackground(PaintEventArgs e) { }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (_img == null)
                {
                    // 无图片时作为纯色纸色薄纱（子选项卡轻量淡入）
                    using (var b = new SolidBrush(Ui.Paper)) e.Graphics.FillRectangle(b, ClientRectangle);
                    return;
                }
                var g = e.Graphics;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(_img, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height),
                    0, 0, _img.Width, _img.Height, GraphicsUnit.Pixel);
            }
        }

        /// <summary>页面稳定后延时抓一张当前页面快照（点击切换时直接复用，不给点击增加等待）。</summary>
        private void SchedulePageSnapCache()
        {
            if (_pageSnapTimer == null || !_uiReady) return;
            try { _pageSnapTimer.Stop(); _pageSnapTimer.Start(); } catch { }
        }

        private void RefreshPageSnapshotCache()
        {
            if (!_uiReady || !IsHandleCreated || !Visible || _winAnimating || _pageFxActive) return;
            if (_pageHost == null || tabControl == null || WindowState == FormWindowState.Minimized) return;
            try
            {
                var snap = CaptureControlSnapshot(_pageHost);
                if (snap == null) return;
                if (_cachedPageSnap != null) { try { _cachedPageSnap.Dispose(); } catch { } }
                _cachedPageSnap = snap;
                _cachedPageSnapIdx = tabControl.SelectedIndex;
            }
            catch { }
        }

        /// <summary>用户点击导航药丸前取出缓存的当前页面快照，供过渡动画做旧页淡出。</summary>
        private void CapturePageSwitchOldSnapshot()
        {
            if (!_uiReady || !IsHandleCreated || !Visible || _winAnimating || _pageHost == null || tabControl == null) return;
            if (_pageFxActive) FinishPageFx();
            if (_pendingOldPageSnap != null) { try { _pendingOldPageSnap.Dispose(); } catch { } _pendingOldPageSnap = null; }
            if (!UiAnim.Enabled) return;
            if (_cachedPageSnap != null && _cachedPageSnapIdx == tabControl.SelectedIndex)
            {
                _pendingOldPageSnap = _cachedPageSnap;
                _cachedPageSnap = null;
                _cachedPageSnapIdx = -1;
            }
        }

        /// <summary>Fluent fade-through：旧页在上层快速淡出（约 130ms），下方新页从 8px 高度柔和上滑落位（约 200ms）。</summary>
        private void PlayPageTransition(Bitmap oldSnap)
        {
            if (oldSnap == null || _pageHost == null || tabControl == null || _tabBaseBounds.Width <= 0)
            {
                if (oldSnap != null) { try { oldSnap.Dispose(); } catch { } }
                return;
            }
            _pageFxActive = true;
            _pageFxOld = oldSnap;
            try
            {
                Rectangle pr = _pageHost.RectangleToScreen(_pageHost.ClientRectangle);
                _pageFxFade = new PageFadeForm(oldSnap, pr);
                _pageFxFade.Opacity = 1.0;
                _pageFxFade.Show(this);
            }
            catch { _pageFxFade = null; }

            int seq = ++_pageFxSeq;
            Rectangle baseR = _tabBaseBounds;
            // 新页先落到基线下方 8px，再逐帧上滑回位（仅移动控件，不触发重排）
            try { tabControl.Bounds = new Rectangle(baseR.X, baseR.Y + Ui.S(8), baseR.Width, baseR.Height); } catch { }
            UiAnim.Run(200, prog =>
            {
                if (seq != _pageFxSeq) return;
                float t = (float)Math.Max(0.0, Math.Min(1.0, prog));
                float e = UiAnim.EaseOutCubic(t);
                if (_pageFxFade != null && !_pageFxFade.IsDisposed)
                {
                    try
                    {
                        float oldT = Math.Min(1f, t / 0.68f);
                        _pageFxFade.Opacity = Math.Max(0.0, 1.0 - UiAnim.EaseOutCubic(oldT));
                    }
                    catch { }
                }
                try
                {
                    int dy = (int)Math.Round(Ui.S(8) * (1f - e));
                    tabControl.Bounds = new Rectangle(baseR.X, baseR.Y + dy, baseR.Width, baseR.Height);
                }
                catch { }
                if (prog >= 1.0) FinishPageFx();
            });
        }

        private int _subFxSeq;
        private Form _subFxVeil;
        private Control _subFxHost;
        private Rectangle _subFxBaseBounds;

        /// <summary>子选项卡过渡：纸色薄纱淡出 + 4px 上滑落位（220ms，明显但不抢眼）。</summary>
        private void PlaySubTabFade(Control host)
        {
            if (host == null || !host.Visible || !UiAnim.Enabled || !IsHandleCreated || !Visible
                || _winAnimating || WindowState == FormWindowState.Minimized) return;
            try
            {
                // 快速连点前先恢复上一次尚未结束的位移
                if (_subFxHost != null && _subFxHost.Parent != null
                    && _subFxHost.Size == _subFxBaseBounds.Size)
                    _subFxHost.Bounds = _subFxBaseBounds;
                if (_subFxVeil != null) { try { _subFxVeil.Close(); _subFxVeil.Dispose(); } catch { } _subFxVeil = null; }

                Rectangle r = host.RectangleToScreen(host.ClientRectangle);
                if (r.Width <= 0 || r.Height <= 0) return;
                var veil = new PageFadeForm(null, r);
                veil.Opacity = 0.42;
                veil.Show(this);
                _subFxVeil = veil;

                Rectangle baseR = host.Bounds;
                int slide = Ui.S(4);
                _subFxHost = host;
                _subFxBaseBounds = baseR;
                try { host.Bounds = new Rectangle(baseR.X, baseR.Y + slide, baseR.Width, baseR.Height); } catch { }
                int seq = ++_subFxSeq;
                UiAnim.Run(220, prog =>
                {
                    if (seq != _subFxSeq) return;
                    float e = UiAnim.EaseOutCubic((float)Math.Max(0.0, Math.Min(1.0, prog)));
                    if (_subFxVeil != null && !_subFxVeil.IsDisposed)
                    {
                        try { _subFxVeil.Opacity = 0.42 * (1f - e); } catch { }
                    }
                    if (host.Parent != null && host.Size == baseR.Size)
                    {
                        try
                        {
                            int dy = (int)Math.Round(slide * (1f - e));
                            host.Bounds = new Rectangle(baseR.X, baseR.Y + dy, baseR.Width, baseR.Height);
                        }
                        catch { }
                    }
                    if (prog >= 1.0)
                    {
                        try { if (_subFxVeil != null && !_subFxVeil.IsDisposed) { _subFxVeil.Close(); _subFxVeil.Dispose(); } } catch { }
                        _subFxVeil = null;
                        if (host.Parent != null && host.Size == baseR.Size)
                        {
                            try { host.Bounds = baseR; } catch { }
                        }
                        if (ReferenceEquals(_subFxHost, host)) { _subFxHost = null; _subFxBaseBounds = Rectangle.Empty; }
                    }
                });
            }
            catch { }
        }

        /// <summary>立即结束页面过渡并恢复真实页面对齐（快速连点、缩放窗口等场景兜底）。</summary>
        private void FinishPageFx()
        {
            _pageFxSeq++;
            _pageFxActive = false;
            if (_pageFxFade != null)
            {
                try { _pageFxFade.Hide(); _pageFxFade.Dispose(); } catch { }
                _pageFxFade = null;
            }
            if (_pageFxOld != null) { try { _pageFxOld.Dispose(); } catch { } _pageFxOld = null; }
            if (tabControl != null && _tabBaseBounds.Width > 0)
            {
                try { if (tabControl.Bounds != _tabBaseBounds) tabControl.Bounds = _tabBaseBounds; } catch { }
            }
            // 若快照缓存尚未跟上当前页（例如定时器在过渡期间被跳过），补一次延时抓帧
            if (_uiReady && tabControl != null && (_cachedPageSnap == null || _cachedPageSnapIdx != tabControl.SelectedIndex))
                SchedulePageSnapCache();
        }

#if DEBUG
        /// <summary>DEBUG 自检：TOAHEX_TOUR=1 时自动巡游所有页面/子页/下拉浮层/语言切换/脏标记与放弃，异常写入 TOAHEX_UI_DEBUG。</summary>
        private void StartUiTourIfRequested()
        {
            if (Environment.GetEnvironmentVariable("TOAHEX_TOUR") != "1") return;
            var steps = new List<Action>();
            var pages = new List<TabPage>();
            foreach (TabPage p in tabControl.TabPages) pages.Add(p);

            foreach (var pg in pages)
            {
                var page = pg;
                steps.Add(() => { tabControl.SelectedTab = page; UiLog("TOUR tab " + page.Name); });
                steps.Add(() => { PopupsOnPage(page); UiLog("TOUR popups " + page.Name); });
                if (page == tabCharacter)
                {
                    steps.Add(() =>
                    {
                        for (int i = 0; i < _cCards.Length; i++)
                        {
                            InvokeClick(_cCards[i]);
                            UiLog("TOUR roster click " + i + " lv=" + numLevel.Value + " hp=" + numHP.Value);
                        }
                        InvokeClick(_cCards[0]);
                        for (int s = 0; s < charInnerTab.TabPages.Count; s++) { _cSubTabs.SelectedIndex = s; UiLog("TOUR char sub " + s + " paneVis=" + string.Join(",", _cPanes.Select(p => p.Visible ? "1" : "0").ToArray())); PopupsOnPage(tabCharacter); }
                        _cSubTabs.SelectedIndex = 0;
                        for (int m = 0; m < 2; m++) { _cLeftTabs.SelectedIndex = m; UiLog("TOUR left tab " + m); }
                        _cLeftTabs.SelectedIndex = 0;
                    });
                }
                if (page == tabStoryJump)
                {
                    steps.Add(() =>
                    {
                        for (int s = 0; s < subStoryTab.TabPages.Count; s++)
                        {
                            _stTabs.SelectedIndex = s;
                            UiLog("TOUR story sub " + s + " paneVis=" + string.Join(",", _stPanes.Select(p => p.Visible ? "1" : "0").ToArray()));
                            PopupsOnPage(tabStoryJump);
                        }
                        _stTabs.SelectedIndex = 0;
                    });
                }
            }
            steps.Add(() =>
            {
                // 顶栏菜单 / 工具菜单项
                InvokeClick(_tbTools); Application.DoEvents(); UiLog("TOUR tools menu open"); CloseOtherForms();
                InvokeClick(_tbLang); Application.DoEvents(); UiLog("TOUR lang menu open"); CloseOtherForms();
                menuToolsBackupSave.PerformClick(); menuToolsBackupSave.PerformClick();
                UiLog("TOUR menus ok");
            });
            steps.Add(() =>
            {
                // 打开各类弹窗后自动关闭（验证不抛异常）
                ClickWithAutoClose(btnEquipChange[0], "EquipSelect");
                ClickWithAutoClose(btnEquipChange[4], "EquipSelect5");
                ClickWithAutoClose(btnArteChange[0], "ArteSelect");
                ClickWithAutoClose(btnTitleChange, "TitleSelect");
                ClickWithAutoClose(btnCustomSearchMap, "MapSearch");
                ClickWithAutoClose(btnCustomSearchEvent, "EventSearch");
                ClickWithAutoClose(menuHelpAbout, "About");
                UiLog("TOUR dialogs ok");
            });
            steps.Add(() =>
            {
                // 下拉改选（只改内存，最后会放弃重读）
                try
                {
                    int oldL = cmbLeader.SelectedIndex; cmbLeader.SelectedIndex = 2; UiLog("TOUR leader->" + cmbLeader.SelectedIndex + " " + lblPartyCount.Text); cmbLeader.SelectedIndex = oldL;
                    int oldS = cmbPartySlot[5].SelectedIndex; cmbPartySlot[5].SelectedIndex = 1; UiLog("TOUR slot6->" + cmbPartySlot[5].SelectedIndex); cmbPartySlot[5].SelectedIndex = oldS;
                    int oldD = cmbDifficulty.SelectedIndex; cmbDifficulty.SelectedIndex = 0; UiLog("TOUR diff->" + cmbDifficulty.SelectedIndex); cmbDifficulty.SelectedIndex = oldD;
                    if (cmbItemCategory.Items.Count > 1) { int o = cmbItemCategory.SelectedIndex; cmbItemCategory.SelectedIndex = 1; Application.DoEvents(); UiLog("TOUR itemcat->" + cmbItemCategory.SelectedIndex + " rows=" + dgvItems.Rows.Count); cmbItemCategory.SelectedIndex = o; }
                    int fs = cmbFSCharSelect.SelectedIndex; cmbFSCharSelect.SelectedIndex = 1; Application.DoEvents(); UiLog("TOUR fschar->" + cmbFSCharSelect.SelectedIndex + " rows=" + dgvFSChamber.Rows.Count); cmbFSCharSelect.SelectedIndex = fs;
                    int ck = cmbCookingChar.SelectedIndex; cmbCookingChar.SelectedIndex = 1; Application.DoEvents(); UiLog("TOUR cookchar->" + cmbCookingChar.SelectedIndex); cmbCookingChar.SelectedIndex = ck;
                    if (cmbStoryChapter.Items.Count > 1) { int o = cmbStoryChapter.SelectedIndex; cmbStoryChapter.SelectedIndex = 1; Application.DoEvents(); UiLog("TOUR chapter->1 branches=" + lstStoryBranches.Items.Count); cmbStoryChapter.SelectedIndex = o; }
                    if (lstStoryBranches.Items.Count > 0) { lstStoryBranches.SelectedIndex = 0; Application.DoEvents(); UiLog("TOUR branch sel info=" + (lblStoryTargetInfo.Text ?? "").Length); }
                }
                catch (Exception ex) { UiLog("TOUR select-change ERR " + ex); }
            });
            steps.Add(() =>
            {
                UiLog("TOUR dirty-test start gald=" + numGald.Value + " dirty=" + (_saveData != null && _saveData.Dirty));
                if (_saveData != null && numGald.Value < numGald.Maximum) numGald.Value = numGald.Value + 1;
            });
            steps.Add(() =>
            {
                UiLog("TOUR after edit gald=" + numGald.Value + " dirty=" + (_saveData != null && _saveData.Dirty)
                    + " checksumState=" + ChecksumViewState()
                    + " badge=" + (_gHeader != null ? _gHeader.ValidText : "-"));
            });
            steps.Add(() => { DiscardChanges(); UiLog("TOUR after discard gald=" + numGald.Value + " dirty=" + (_saveData != null && _saveData.Dirty)); });
            foreach (var lang in new[] { Language.JP, Language.EN, Language.CN })
            {
                var l = lang;
                steps.Add(() =>
                {
                    LanguageConfig.Current = l;
                    UiLog("TOUR lang " + l);
                    foreach (TabPage p in tabControl.TabPages)
                    {
                        tabControl.SelectedTab = p;
                        Application.DoEvents();
                        PopupsOnPage(p);
                    }
                    UiLog("TOUR lang tabs done " + l);
                });
            }
            // 可选：存档类型切换自检（TOA_XXX ↔ TOASYS，验证导航条/页面动态增删）
            string tourSys = Environment.GetEnvironmentVariable("TOAHEX_TOUR_SYS");
            string tourSave = Environment.GetEnvironmentVariable("TOAHEX_TOUR_SAVE");
            if (!string.IsNullOrEmpty(tourSys) && File.Exists(tourSys))
            {
                steps.Add(() =>
                {
                    LoadSaveFile(tourSys);
                    BeginInvoke((Action)(() => UiLog("TOUR switched to TOASYS pages=" + tabControl.TabPages.Count
                        + " nav=" + _navStrip.Width + "/" + _navStrip.PreferredWidth)));
                });
                steps.Add(() =>
                {
                    foreach (TabPage p in tabControl.TabPages) { tabControl.SelectedTab = p; Application.DoEvents(); UiLog("TOUR sys tab " + p.Name); PopupsOnPage(p); }
                });
                steps.Add(() => { LanguageConfig.Current = Language.JP; UiLog("TOUR sys lang JP ok"); });
                steps.Add(() => { LanguageConfig.Current = Language.CN; if (!string.IsNullOrEmpty(tourSave) && File.Exists(tourSave)) { LoadSaveFile(tourSave); UiLog("TOUR switched back pages=" + tabControl.TabPages.Count); } });
                steps.Add(() =>
                {
                    foreach (TabPage p in tabControl.TabPages) { tabControl.SelectedTab = p; Application.DoEvents(); PopupsOnPage(p); }
                    UiLog("TOUR switch-back tabs ok");
                });
            }
            steps.Add(() =>
            {
                UiLog("TOUR DONE");
                if (Environment.GetEnvironmentVariable("TOAHEX_TOUR_EXIT") == "1") Close();
            });

            int step = 0;
            var timer = new System.Windows.Forms.Timer { Interval = 260 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                int cur = step;
                try
                {
                    if (step < steps.Count) { steps[step](); step++; }
                }
                catch (Exception ex)
                {
                    UiLog("TOUR STEP " + cur + " ERROR: " + ex);
                    step++;
                }
                try { if (step < steps.Count) timer.Start(); } catch { }
            };
            timer.Start();
        }

        private void ClickWithAutoClose(object cobj, string tag)
        {
            if (cobj == null) { UiLog("  dialog " + tag + " skip(null)"); return; }
            int ticks = 0;
            var closer = new System.Windows.Forms.Timer { Interval = 380 };
            closer.Tick += (s, e) =>
            {
                ticks++;
                var forms = new List<Form>();
                foreach (Form f in Application.OpenForms) forms.Add(f);
                foreach (var f in forms)
                {
                    if (f == this) continue;
                    try { f.Close(); } catch { }
                }
                if (ticks > 4) closer.Stop();
            };
            closer.Start();
            try
            {
                var mi = cobj as ToolStripItem;
                if (mi != null) mi.PerformClick();
                else InvokeClick((Control)cobj);
                Application.DoEvents();
                UiLog("  dialog " + tag + " ok");
            }
            catch (Exception ex) { UiLog("  dialog " + tag + " ERR " + ex.Message); }
            finally { closer.Stop(); closer.Dispose(); }
        }

        private void CloseOtherForms()
        {
            var forms = new List<Form>();
            foreach (Form f in Application.OpenForms) forms.Add(f);
            foreach (var f in forms)
            {
                if (f == this) continue;
                try { f.Close(); } catch { }
            }
        }

        /// <summary>DEBUG 截图辅助：TOAHEX_SHOW_DIALOG=rename|equip|arte|title|map|event|about|tools 时自动打开对应对话框。</summary>
        private void StartDialogShotIfRequested()
        {
            string which = Environment.GetEnvironmentVariable("TOAHEX_SHOW_DIALOG");
            if (string.IsNullOrEmpty(which)) return;
            var t = new System.Windows.Forms.Timer { Interval = 900 };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try
                {
                    switch (which)
                    {
                        case "rename": menuEditCharName_Click(this, EventArgs.Empty); break;
                        case "equip": if (btnEquipChange.Length > 0) InvokeClick(btnEquipChange[0]); break;
                        case "arte": if (btnArteChange.Length > 0) InvokeClick(btnArteChange[0]); break;
                        case "title": InvokeClick(btnTitleChange); break;
                        case "map": InvokeClick(btnCustomSearchMap); break;
                        case "event": InvokeClick(btnCustomSearchEvent); break;
                        case "about": menuHelpAbout_Click(this, EventArgs.Empty); break;
                        case "tools": InvokeClick(_tbTools); break;
                        case "lang": InvokeClick(_tbLang); break;
                        case "convert": menuToolsConvertPs2_Click(this, EventArgs.Empty); break;
                        case "newinitial": menuToolsNewInitial_Click(this, EventArgs.Empty); break;
                    }
                }
                catch (Exception ex) { UiLog("SHOW_DIALOG error: " + ex); }
            };
            t.Start();
        }

        private void InvokeClick(Control c)
        {
            if (c == null) return;
            var m = typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (m != null) m.Invoke(c, new object[] { EventArgs.Empty });
        }

        private void PopupsOnPage(TabPage page)
        {
            var all = new List<Control>();
            CollectControls(page, all);
            foreach (var c in all)
            {
                var sel = c as UiSelect;
                if (sel == null || !sel.Visible || !sel.Enabled) continue;
                string nm = sel.Source != null && !string.IsNullOrEmpty(sel.Source.Name) ? sel.Source.Name : "?";
                try
                {
                    sel.OpenPopup();
                    Application.DoEvents();
                    var forms = new List<Form>();
                    foreach (Form f in Application.OpenForms) forms.Add(f);
                    foreach (var f in forms)
                        if (f.GetType().Name == "UiPopupForm") f.Close();
                    Application.DoEvents();
                    UiLog("  popup " + nm + " ok");
                }
                catch (Exception ex) { UiLog("  popup " + nm + " ERR " + ex.Message); }
            }
        }

        private void CollectControls(Control root, List<Control> list)
        {
            foreach (Control c in root.Controls)
            {
                list.Add(c);
                CollectControls(c, list);
            }
        }
#endif

        private void DumpNumDebug(string tag, NumericUpDown n)
        {
            try
            {
                UiLog("NUM " + tag + " bounds=" + n.Bounds + " back=" + n.BackColor + " border=" + n.BorderStyle + " children=" + n.Controls.Count);
                foreach (Control c in n.Controls)
                    UiLog("   child " + c.GetType().Name + " vis=" + c.Visible + " bounds=" + c.Bounds + " back=" + c.BackColor);
            }
            catch (Exception ex) { UiLog("numdbg err " + ex.Message); }
        }

        private void BuildTopBar()
        {
            _navStrip = new UiNavStrip { Height = Ui.S(38) };
            _navStrip.Bind(tabControl);
            _navStrip.PageSelecting += (s, e) => { try { CapturePageSwitchOldSnapshot(); } catch { } };
            // TOASYS 载入/切回主档会增删页签，导航条宽度随之变化 → 必须重排顶栏，
            // 否则深绿圆角槽沿用旧页签的宽度，初次进系统档时看起来没放缩。
            _navStrip.PagesChanged += (s, e) => { try { LayoutTopBar(); } catch { } };
            _topBar.Controls.Add(_navStrip);

            _tbOpen = MakeTopButton(LangText("打开存档", "セーブを開く"), UiButtonKind.Ghost, null);
            _tbOpen.Click += (s, e) => menuFileOpen_Click(s, e);
            _tbSave = MakeTopButton(LangText("保存", "保存"), UiButtonKind.Accent, null);
            _tbSave.Click += (s, e) => menuFileSave_Click(s, e);
            _tbSaveAs = MakeTopButton(LangText("另存为", "名前を付けて保存"), UiButtonKind.Ghost, null);
            _tbSaveAs.Click += (s, e) => menuFileSaveAs_Click(s, e);
            _tbTools = MakeTopButton(LangText("工具", "ツール"), UiButtonKind.Ghost, "chev");
            _tbTools.Click += (s, e) => ShowToolsMenu();
            _tbLang = MakeTopButton(LanguageConfig.DisplayName(LanguageConfig.Current), UiButtonKind.Ghost, "chev");
            _tbLang.Click += (s, e) => ShowLanguageMenu();
        }

        private UiButton MakeTopButton(string text, UiButtonKind kind, string trailingIcon)
        {
            var b = new UiButton
            {
                Text = text,
                Font = Ui.Font(13f, kind == UiButtonKind.Accent),
                Height = Ui.S(34),
                Kind = kind,
                BackColor = Ui.TopMid,
                TabStop = true
            };
            if (kind == UiButtonKind.Accent) b.ForeColor = Ui.SaveBtnText;
            else b.ForeColor = Ui.TopBtnText;
            _topBar.Controls.Add(b);
            b.Tag = trailingIcon; // 便于布局时加箭头宽度
            return b;
        }

        private void ShowToolsMenu()
        {
            UiMenuPopup.Show(_tbTools, menuTools.DropDownItems);
        }

        private void ShowLanguageMenu()
        {
            UiMenuPopup.Show(_tbLang, menuLanguage.DropDownItems);
        }

        /// <summary>左上角品牌 Logo：优先读嵌入资源 Icon/brand_logo.png，其次 exe 目录 Icon/。</summary>
        private static Image LoadBrandLogo()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var stream = asm.GetManifestResourceStream("TOAHEX.Icon.brand_logo.png"))
                {
                    if (stream != null)
                    {
                        using (var tmp = Image.FromStream(stream))
                            return new Bitmap(tmp);
                    }
                }
            }
            catch { }
            try
            {
                string path = Path.Combine(Application.StartupPath, "Icon", "brand_logo.png");
                if (File.Exists(path)) return Image.FromFile(path);
            }
            catch { }
            return null;
        }

        // ---------------- 外壳布局 ----------------
        private bool _shellLayoutBusy;
        private readonly HashSet<Control> _doubleBufferedPages = new HashSet<Control>();
        private Rectangle _preMaxBounds;
        private int _winAnimSeq;

        private void EnableDoubleBuffer(Control c)
        {
            if (c == null || _doubleBufferedPages.Contains(c)) return;
            _doubleBufferedPages.Add(c);
            try
            {
                var p = typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (p != null) p.SetValue(c, true, null);
            }
            catch { }
        }

        private void LayoutShell()
        {
            if (_shellLayoutBusy || _winAnimating) return;
            if (_pageFxActive) FinishPageFx();   // 窗口尺寸变化时结束页面过渡，避免快照与真实尺寸不一致
            _shellLayoutBusy = true;
            try
            {
                SuspendLayout();
                if (_topBar != null) _topBar.SuspendLayout();
                if (_pageHost != null) _pageHost.SuspendLayout();
                LayoutTopBar();
                LayoutPageHost();
                if (_dropOverlay != null && _dropOverlay.Visible)
                {
                    _dropOverlay.Bounds = ClientRectangle;
                    _dropOverlay.BringToFront();
                }
            }
            finally
            {
                if (_pageHost != null) _pageHost.ResumeLayout(false);
                if (_topBar != null) _topBar.ResumeLayout(false);
                ResumeLayout(false);
                _shellLayoutBusy = false;
            }
        }

        // ---------------- 窗口最大化/还原过渡动画 ----------------
        private const int WM_SYSCOMMAND = 0x0112;
        private const int WM_ENTERSIZEMOVE = 0x0231;
        private const int SC_MAXIMIZE = 0xF030;
        private const int SC_RESTORE = 0xF120;
        private PictureBox _animSnap;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYSCOMMAND)
            {
                int cmd = m.WParam.ToInt32() & 0xFFF0;
                if (cmd == SC_MAXIMIZE && WindowState == FormWindowState.Normal)
                {
                    if (TryAnimateWindowScale(true)) return;
                }
                else if (cmd == SC_RESTORE && WindowState == FormWindowState.Maximized)
                {
                    if (TryAnimateWindowScale(false)) return;
                }
                else
                {
                    CancelWindowAnim(); // 其他系统命令：取消进行中的动画
                    if (cmd == SC_RESTORE) _preMaxBounds = Rectangle.Empty;
                }
            }
            else if (m.Msg == WM_ENTERSIZEMOVE)
            {
                CancelWindowAnim();
                if (WindowState == FormWindowState.Normal) _preMaxBounds = Rectangle.Empty;
            }
            base.WndProc(ref m);
        }

        private bool _winAnimating;

        private void CancelWindowAnim()
        {
            if (!_winAnimating) { _winAnimSeq++; return; }
            _winAnimSeq++;
            _winAnimating = false;
            if (_animSnap != null)
            {
                _animSnap.Visible = false;
                var old = _animSnap.Image;
                _animSnap.Image = null;
                try { if (old != null) old.Dispose(); } catch { }
            }
            LayoutShell();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>抓取指定控件客户区画面快照（PrintWindow 渲染，不受遮挡/屏幕缩放影响；用于窗口缩放动画与页面切换过渡缓存）。</summary>
        private Bitmap CaptureControlSnapshot(Control target)
        {
            if (target == null) target = this;
            int w = Math.Max(1, target.ClientSize.Width), h = Math.Max(1, target.ClientSize.Height);
            // 优先 PrintWindow：不受窗口被遮挡/部分移出屏幕影响，且能拿到完整真实控件绘制
            try
            {
                if (IsHandleCreated)
                {
                    Rectangle wr = Bounds;
                    int fw = Math.Max(1, wr.Width), fh = Math.Max(1, wr.Height);
                    using (var full = new Bitmap(fw, fh))
                    {
                        bool ok;
                        using (var g = Graphics.FromImage(full))
                        {
                            IntPtr hdc = g.GetHdc();
                            try { ok = PrintWindow(Handle, hdc, 2); }
                            finally { g.ReleaseHdc(hdc); }
                            if (!ok)
                            {
                                hdc = g.GetHdc();
                                try { ok = PrintWindow(Handle, hdc, 0); }
                                finally { g.ReleaseHdc(hdc); }
                            }
                        }
                        if (ok)
                        {
                            Point sp = target.PointToScreen(Point.Empty);
                            int ox = Math.Max(0, Math.Min(fw - 1, sp.X - wr.X));
                            int oy = Math.Max(0, Math.Min(fh - 1, sp.Y - wr.Y));
                            var bmp = new Bitmap(w, h);
                            using (var g2 = Graphics.FromImage(bmp))
                                g2.DrawImage(full, new Rectangle(0, 0, w, h), new Rectangle(ox, oy, w, h), GraphicsUnit.Pixel);
                            return bmp;
                        }
                    }
                }
            }
            catch { }
            try
            {
                var bmp = new Bitmap(w, h);
                using (var g = Graphics.FromImage(bmp))
                {
                    Point sp = target.PointToScreen(Point.Empty);
                    g.CopyFromScreen(sp.X, sp.Y, 0, 0, new Size(w, h), CopyPixelOperation.SourceCopy);
                }
                return bmp;
            }
            catch { }
            return new Bitmap(w, h);
        }

        /// <summary>最大化/还原过渡：动画期间用整窗快照随窗口拉伸（60fps 无卡顿），结束后一次性重排并显示真实界面。</summary>
        private bool TryAnimateWindowScale(bool toMaximize)
        {
            if (!IsHandleCreated || !Visible || WindowState == FormWindowState.Minimized) return false;
            if (!SystemInformation.UserInteractive || !UiAnim.Enabled) return false;
            if (_pageFxActive) FinishPageFx();
            Rectangle from = Bounds;
            Rectangle to;
            if (toMaximize)
            {
                var wa = Screen.FromHandle(Handle).WorkingArea;
                to = wa;
            }
            else
            {
                to = (_preMaxBounds.Width > 0 && _preMaxBounds.Height > 0) ? _preMaxBounds : RestoreBounds;
                if (to.Width <= 0 || to.Height <= 0) return false;
            }
            if (from == to) return false;

            // 先抓当前画面并盖上轻量快照，动画期间不再逐帧重排页面控件
            _winAnimating = true;
            try
            {
                if (_animSnap == null)
                {
                    _animSnap = new PictureBox
                    {
                        Dock = DockStyle.Fill,
                        SizeMode = PictureBoxSizeMode.StretchImage,
                        BackColor = Ui.Paper,
                        TabStop = false,
                        Enabled = false
                    };
                    (_pageHost ?? (Control)this).Controls.Add(_animSnap);
                }
                _animSnap.Image = CaptureControlSnapshot(_pageHost ?? (Control)this);
                _animSnap.Bounds = ClientRectangle;
                _animSnap.Visible = true;
                _animSnap.BringToFront();
                // 快照只在动画期间显示，结束时释放
            }
            catch { }
            if (!toMaximize)
            {
                // 先从最大化切回 Normal 并把窗口放回当前满屏位置，再从该位置平滑收缩，避免起始跳变
                try { WindowState = FormWindowState.Normal; Bounds = from; } catch { _winAnimating = false; return false; }
            }

            int seq = ++_winAnimSeq;
            Rectangle savedNormal = toMaximize ? from : to;
            bool finished = false;
            UiAnim.Run(200, prog =>
            {
                if (seq != _winAnimSeq || IsDisposed || !IsHandleCreated) return;
                float k = UiAnim.EaseOutCubic((float)prog);
                int x = from.X + (int)Math.Round((to.X - from.X) * k);
                int y = from.Y + (int)Math.Round((to.Y - from.Y) * k);
                int w = from.Width + (int)Math.Round((to.Width - from.Width) * k);
                int h = from.Height + (int)Math.Round((to.Height - from.Height) * k);
                if (w < MinimumSize.Width) w = MinimumSize.Width;
                if (h < MinimumSize.Height) h = MinimumSize.Height;
                try
                {
                    SetBounds(x, y, w, h);
                    // 顶栏控件随宽度逐帧归位（开销很小），页面区由快照拉伸覆盖
                    LayoutTopBar();
                    if (_animSnap != null && _animSnap.Visible) _animSnap.Refresh();
                }
                catch { }
                if (prog >= 1.0 && !finished)
                {
                    finished = true;
                    try
                    {
                        if (toMaximize)
                        {
                            _preMaxBounds = savedNormal;
                            WindowState = FormWindowState.Maximized;
                        }
                        else
                        {
                            WindowState = FormWindowState.Normal;
                            Bounds = to;
                            _preMaxBounds = Rectangle.Empty;
                        }
                    }
                    catch { }
                    // 动画结束：撤掉快照并一次性重排真实界面
                    _winAnimating = false;
                    if (_animSnap != null)
                    {
                        _animSnap.Visible = false;
                        var old = _animSnap.Image;
                        _animSnap.Image = null;
                        try { if (old != null) old.Dispose(); } catch { }
                    }
                    LayoutShell();
                    try { Invalidate(); } catch { }
                }
            });
            return true;
        }

        private void LayoutTopBar()
        {
            if (_topBar == null) return;
            int W = _topBar.Width, h = _topBar.Height;
            if (W < 300) return;
            if (UiSettings.CompactResizeEnabled && W < Ui.S(1100))
            {
                // 紧凑顶栏：隐藏 Logo/存档徽标，导航改为单页翻页条，按钮收紧内边距
                _topBar.CompactMode = true;
                _navStrip.CompactMode = true;
                _topBar.SetChip("", 0);
                _topBar.ChipRect = Rectangle.Empty;
                int navW = Ui.S(168);
                int navX = Ui.S(10);
                _navStrip.SetBounds(navX, (h - Ui.S(38)) / 2, navW, Ui.S(38));
                _navStrip.Invalidate();
                var fG = Ui.Font(12f, false);
                var fA = Ui.Font(12f, true);
                int wO = Ui.TextWidth(_tbOpen.Text ?? "", fG) + Ui.S(20);
                int wSv = Ui.TextWidth(_tbSave.Text ?? "", fA) + Ui.S(20);
                int wSA = Ui.TextWidth(_tbSaveAs.Text ?? "", fG) + Ui.S(22);
                int wT = Ui.TextWidth(_tbTools.Text ?? "", fG) + Ui.S(26);
                int wL = Ui.TextWidth(_tbLang.Text ?? "", fG) + Ui.S(26);
                int cby = (h - Ui.S(32)) / 2;
                int cx = navX + navW + Ui.S(6);
                _tbOpen.Font = fG; _tbOpen.SetBounds(cx, cby, wO, Ui.S(32)); cx += wO + Ui.S(2);
                _tbSave.Font = fA; _tbSave.SetBounds(cx, cby, wSv, Ui.S(32)); cx += wSv + Ui.S(4);
                _tbSaveAs.Font = fG; _tbSaveAs.SetBounds(cx, cby, wSA, Ui.S(32)); cx += wSA + Ui.S(4);
                if (_topBarSep == null)
                {
                    _topBarSep = new Panel { BackColor = Color.FromArgb(36, 255, 255, 255), Width = 1, Height = Ui.S(16) };
                    _topBar.Controls.Add(_topBarSep);
                }
                _topBarSep.SetBounds(cx, (h - Ui.S(16)) / 2, 1, Ui.S(16));
                cx += Ui.S(5);
                _tbTools.Font = fG; _tbTools.SetBounds(cx, cby, wT, Ui.S(32));
                _tbLang.Font = fG; _tbLang.SetBounds(W - Ui.S(8) - wL, cby, wL, Ui.S(32));
                _topBar.Invalidate();
                return;
            }
            _topBar.CompactMode = false;
            _navStrip.CompactMode = false;
            var fGhost = Ui.Font(13f, false);
            var fAccent = Ui.Font(13f, true);
            int wOpen = Ui.TextWidth(_tbOpen.Text ?? "", fGhost) + Ui.S(34);
            int wSave = Ui.TextWidth(_tbSave.Text ?? "", fAccent) + Ui.S(28);
            int wSaveAs = Ui.TextWidth(_tbSaveAs.Text ?? "", fGhost) + Ui.S(34);
            int wTools = Ui.TextWidth(_tbTools.Text ?? "", fGhost) + Ui.S(34) + Ui.S(16);
            int wLang = Ui.TextWidth(_tbLang.Text ?? "", fGhost) + Ui.S(34) + Ui.S(16);

            string fullChip = _chipText ?? "";
            string compactChip = fullChip.Replace(" · 3DS", "").Replace(" · PS2", "");
            string[] chipCandidates = { fullChip, compactChip, "" };
            int navX0 = Ui.S(14) + _topBar.LogoDisplayWidth + Ui.S(16);

            int chosenNavX = 0, chosenChipW = 0, chosenX = 0;
            string chosenChip = "";
            bool found = false;
            _navStrip.Height = Ui.S(38);
            foreach (string chip in chipCandidates)
            {
                int chipW = string.IsNullOrEmpty(chip) ? 0 : Ui.S(26) + Ui.TextWidth(chip, Ui.Font(11.5f, true)) + Ui.S(14);
                int rightCluster = wLang + (chipW > 0 ? chipW + Ui.S(8) : 0);
                int rightLimit = W - Ui.S(14) - rightCluster - Ui.S(6);
                foreach (int pad in new[] { 15, 13, 11, 9, 7, 6 })
                {
                    _navStrip.SetPillPad(pad);
                    _navStrip.Width = _navStrip.PreferredWidth;
                    int actionsW = 6 + wOpen + 2 + wSave + 6 + wSaveAs + 2 + 10 + wTools;
                    if (navX0 + _navStrip.Width + actionsW <= rightLimit)
                    {
                        chosenNavX = navX0; chosenChipW = chipW; chosenChip = chip;
                        chosenX = navX0 + _navStrip.Width + Ui.S(6);
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }
            if (!found)
            {
                _navStrip.SetPillPad(6);
                _navStrip.Width = _navStrip.PreferredWidth;
                chosenNavX = navX0; chosenChip = ""; chosenChipW = 0;
                chosenX = chosenNavX + _navStrip.Width + Ui.S(6);
            }
            _topBar.SetChip(chosenChip, _chipState);
            _navStrip.Location = new Point(chosenNavX, (h - _navStrip.Height) / 2);
            _navStrip.Invalidate();

            int x = chosenX;
            int by = (h - Ui.S(34)) / 2;
            _tbOpen.Font = fGhost; _tbOpen.SetBounds(x, by, wOpen, Ui.S(34)); x += wOpen + 2;
            _tbSave.Font = fAccent; _tbSave.SetBounds(x + 3, by, wSave, Ui.S(34)); x += wSave + 6;
            _tbSaveAs.Font = fGhost; _tbSaveAs.SetBounds(x, by, wSaveAs, Ui.S(34)); x += wSaveAs + 2;
            x += Ui.S(4);
            if (_topBarSep == null)
            {
                _topBarSep = new Panel { BackColor = Color.FromArgb(36, 255, 255, 255), Width = 1, Height = Ui.S(18) };
                _topBar.Controls.Add(_topBarSep);
            }
            _topBarSep.SetBounds(x, (h - Ui.S(18)) / 2, 1, Ui.S(18));
            x += Ui.S(6);
            _tbTools.Font = fGhost; _tbTools.SetBounds(x, by, wTools, Ui.S(34));

            int lx = W - Ui.S(14) - wLang;
            _tbLang.Font = fGhost; _tbLang.SetBounds(lx, by, wLang, Ui.S(34));
            if (chosenChipW > 0)
            {
                int cx = lx - Ui.S(8) - chosenChipW;
                _topBar.ChipRect = new Rectangle(cx, (h - Ui.S(30)) / 2, chosenChipW, Ui.S(30));
            }
            else _topBar.ChipRect = Rectangle.Empty;
            _topBar.Invalidate();
        }

        private const int dbTogMin = 30;
        private Panel _topBarSep;
        private string _chipText;
        private int _chipState;
        private ToolStripMenuItem menuToolsCompactResize;

        private void PlaceTopBtn(UiButton b, ref int x, int y, int w)
        {
            if (b == null) return;
            b.SetBounds(x, y, w, Ui.S(34));
            x += w + Ui.S(2);
        }

        internal static void UiLog(string msg)
        {
            try
            {
                string f = Environment.GetEnvironmentVariable("TOAHEX_UI_DEBUG");
                if (!string.IsNullOrEmpty(f)) File.AppendAllText(f, msg + "\r\n");
            }
            catch { }
        }

        /// <summary>
        /// 把铺满 UiCard 的白色子面板（选项卡条/内容宿主）裁成圆角内区：
        /// 比卡片自身 14px 圆角内缩 2px、底部多留 4px 给 1px 描边与底边阴影，
        /// 避免矩形白底把圆角卡片盖成直角；裁口下面仍是同色卡片白底，不会露缝。
        /// </summary>
        /// <summary>小窗口/紧凑布局阈值（基于页面客户区逻辑像素；默认窗口约 1170×592 仍为宽布局）。</summary>
        private const int CompactW = 1100;
        private const int CompactH = 560;
        private static bool IsCompactLayout(int w, int h)
        {
            if (!UiSettings.CompactResizeEnabled) return false;
            return w < Ui.S(CompactW) || h < Ui.S(CompactH);
        }

        /// <summary>按工具菜单开关重算窗口最小尺寸；关闭时若窗口正处于小尺寸则拉回标准最小尺寸。</summary>
        private void ApplyWindowMinSize()
        {
            if (IsDisposed || !IsHandleCreated) return;
            int cw = Ui.S(UiSettings.CompactResizeEnabled ? UiSettings.CompactMinClientW : 1090);
            int ch = Ui.S(UiSettings.CompactResizeEnabled ? UiSettings.CompactMinClientH : 664);
            var nc = this.Size - this.ClientSize;
            int mw = cw + Math.Max(0, nc.Width), mh = ch + Math.Max(0, nc.Height);
            try { this.MinimumSize = new Size(mw, mh); } catch { }
            if (Width < mw || Height < mh)
            {
                try { Size = new Size(Math.Max(Width, mw), Math.Max(Height, mh)); } catch { }
            }
        }

        private void OnCompactResizeToggle(bool enabled)
        {
            UiSettings.SetCompactResizeEnabled(enabled);
            ApplyWindowMinSize();
            try { LayoutShell(); } catch { }
            try { Invalidate(true); } catch { }
            statusLabel.Text = enabled
                ? LangText("已开启小窗口紧凑布局：窗口可缩至 640×480", "小ウィンドウ表示を有効化：640×480まで縮小可能")
                : LangText("已关闭小窗口紧凑布局：已恢复标准最小窗口", "小ウィンドウ表示を無効化：標準の最小サイズに戻しました");
        }

        private static void ClipToCardInterior(Control child, bool tabsStrip = false)
        {
            if (child == null) return;
            int w = child.Width, h = child.Height;
            if (w <= 4 || h <= 4)
            {
                Region none = child.Region;
                child.Region = null;
                try { none?.Dispose(); } catch { }
                return;
            }
            int side = Math.Max(1, Ui.S(2));
            int top = Math.Max(1, Ui.S(2));
            int bottom = tabsStrip ? 0 : Math.Max(2, Ui.S(4));
            var rect = new RectangleF(side, top, w - side * 2, h - top - bottom);
            if (rect.Width <= 2 || rect.Height <= 2) return;
            Region old = child.Region;
            try
            {
                using (var path = Ui.Round(rect, Ui.SF(10)))
                    child.Region = new Region(path);
                try { old?.Dispose(); } catch { }
            }
            catch { }
        }

        private bool _tabMarginsCached;
        private int _tabOffX, _tabOffY, _tabRightMargin, _tabBottomMargin;

        private void LayoutPageHost()
        {
            if (_pageHost == null || tabControl == null) return;
            int w = _pageHost.ClientSize.Width, h = _pageHost.ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            if (!tabControl.IsHandleCreated) { tabControl.SetBounds(0, 0, w, h); return; }
            // 隐藏表头后 DisplayRectangle 的偏移/边距只与样式有关，首帧量一次后缓存，
            // 后续缩放直接一次 SetBounds 定位，省去每次缩放多出的一次整 TabControl 重排（~20ms）。
            if (!_tabMarginsCached)
            {
                tabControl.SetBounds(0, 0, w, h);
                var dr = tabControl.DisplayRectangle;
                _tabOffX = dr.X; _tabOffY = dr.Y;
                _tabRightMargin = Math.Max(0, tabControl.Width - dr.Right);
                _tabBottomMargin = Math.Max(0, tabControl.Height - dr.Bottom);
                _tabMarginsCached = true;
            }
            _tabBaseBounds = new Rectangle(-_tabOffX, -_tabOffY, w + _tabOffX + _tabRightMargin, h + _tabOffY + _tabBottomMargin);
            if (tabControl.Bounds != _tabBaseBounds) tabControl.Bounds = _tabBaseBounds;
            LayoutCurrentPage();
        }

        private void LayoutCurrentPage()
        {
            // 构造期（尚未创建窗口句柄）不做布局：那时页签还是设计器默认 760×495，布局完再按真实尺寸重排会白白颠簸
            if (!_uiReady || !IsHandleCreated || tabControl == null || !tabControl.IsHandleCreated) return;
            try
            {
                var page = tabControl.SelectedTab;
                if (page == null) return;
                EnableDoubleBuffer(page);
                page.SuspendLayout();
                try
                {
                    if (page == tabGlobal) LayoutGlobalPage();
                    else if (page == tabCharacter) LayoutCharacterPage();
                    else LayoutLegacyPage(page);
                }
                finally { page.ResumeLayout(false); }
                SchedulePageSnapCache();
            }
            catch (Exception ex) { UiLog("LayoutCurrentPage error: " + ex); }
        }

        // ---------------- 状态条 / 徽标 ----------------
        private void UpdateTopBadge()
        {
            string text; int state;
            if (_saveData == null) { text = LangText("未加载存档", "セーブ未読み込み"); state = 0; }
            else
            {
                string type = _saveData.Type == SaveType.ToaXxx ? "TOA_XXX" : "TOASYS";
                if (_saveData.Type == SaveType.ToaXxx)
                {
                    try { type = Path.GetFileName(_saveData.FilePath); } catch { }
                }
                string plat = _saveData.Platform == Platform.Ps2 ? "PS2" : "3DS";
                bool dirty = _saveData.Dirty;
                text = type + " · " + plat + (dirty ? " · " + LangText("未保存", "未保存") : "");
                state = dirty ? 2 : 1;
            }
            _chipText = text; _chipState = state;
            if (_topBar != null) LayoutTopBar();
        }

        private void OnDirtyTick()
        {
            bool dirty = _saveData != null && _saveData.Dirty;
            if (dirty != _lastDirtyState)
            {
                _lastDirtyState = dirty;
                UpdateTopBadge();
                UpdateDiscardButtons();
            }
        }

        private void UpdateDiscardButtons()
        {
            bool can = _saveData != null && _lastDirtyState;
            if (_gBtnDiscard != null) { _gBtnDiscard.Enabled = can; _gBtnDiscard.Invalidate(); }
            if (_cBtnDiscard != null) { _cBtnDiscard.Enabled = can; _cBtnDiscard.Invalidate(); }
        }

        private void DiscardChanges()
        {
            if (_saveData == null) return;
            string path = _saveData.FilePath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            LoadSaveFile(path);
        }

        private void UpdateTopBarButtonsEnabled()
        {
            bool en = _saveData != null;
            if (_tbSave != null) { _tbSave.Enabled = en; _tbSave.Invalidate(); }
            if (_tbSaveAs != null) { _tbSaveAs.Enabled = en; _tbSaveAs.Invalidate(); }
        }

        /// <summary>
        /// 校验显示状态：0=通过，1=失败，2=待保存（缓冲已改）。
        /// 关键：编辑写入会置 Dirty 但不重算校验和，Save() 保存时才统一 FixChecksum()。
        /// 因此 Dirty 时直接读 VerifyChecksum() 必然是过期值，会误报「校验失败」——这是假警报。
        /// 未修改（Dirty=false）时才真正校验；此时若失败说明载入的源文件本身有问题。
        /// </summary>
        private int ChecksumViewState()
        {
            if (_saveData == null) return 1;
            if (_saveData.Dirty) return 2;
            return _saveData.VerifyChecksum() ? 0 : 1;
        }

        private string ChecksumStateText(int state, bool longForm)
        {
            if (state == 2) return longForm
                ? LangText("已修改 · 保存时重算", "変更あり · 保存時に再計算")
                : LangText("待保存", "保存待ち");
            if (state == 1) return longForm
                ? LangText("校验和失败", "チェックサムNG")
                : LangText("校验失败", "チェックサムNG");
            return longForm ? LangText("校验和通过", "チェックサムOK") : LangText("校验通过", "チェックサムOK");
        }

        /// <summary>状态条刷新（替代旧纯文本状态栏；statusLabel.Text 仍同步写入以兼容自检转储）。</summary>
        private void UpdateStatusBarRedesign()
        {
            _updatingStatusText = true;
            try
            {
                if (_saveData == null)
                {
                    if (_statusBar != null) _statusBar.ClearAll();
                    UpdateTopBadge();
                    return;
                }
                int csState = ChecksumViewState();
                bool isSys = _saveData.Type == SaveType.Toasys;
                string plat = _saveData.Platform == Platform.Ps2 ? "PS2" : "3DS";
                string title;
                var meta = new List<KeyValuePair<string, string>>();
                if (!isSys)
                {
                    string file = "";
                    try { file = Path.GetFileName(_saveData.FilePath ?? ""); } catch { }
                    string slotTxt = GetSlotText(_saveData.FilePath);
                    title = (string.IsNullOrEmpty(file) ? "TOA_XXX" : file) + " · " + slotTxt;
                    string diff = string.IsNullOrEmpty(lblDifficulty.Text) ? "-" : lblDifficulty.Text;
                    meta.Add(new KeyValuePair<string, string>(LangText("难度", "難易度"), diff));
                    string chapter = GetCurrentChapterText();
                    if (!string.IsNullOrEmpty(chapter)) meta.Add(new KeyValuePair<string, string>("", chapter));
                    meta.Add(new KeyValuePair<string, string>(LangText("队伍", "パーティ"), lblPartyCount.Text + " / 6"));
                }
                else
                {
                    title = "TOASYS · " + LangText("系统档", "システム");
                    meta.Add(new KeyValuePair<string, string>(LangText("平台", "機種"), plat));
                }
                _statusBar.SetStatus(plat, title, _saveData.FilePath ?? "", meta, true,
                    csState != 1, ChecksumStateText(csState, true));
                _statusBar.OkState = csState;
                UpdateTopBadge();
            }
            finally
            {
                _updatingStatusText = false;
            }
        }

        private string GetSlotText(string path)
        {
            if (string.IsNullOrEmpty(path)) return "-";
            try
            {
                var m = Regex.Match(Path.GetFileName(path), @"TOA_(\d{3})");
                if (m.Success)
                {
                    int idx = int.Parse(m.Groups[1].Value) + 1;
                    return string.Format(LangText("槽 {0}", "枠 {0}"), idx);
                }
            }
            catch { }
            return "-";
        }

        private string GetCurrentChapterText()
        {
            if (_saveData == null || _saveData.Type != SaveType.ToaXxx) return "";
            try
            {
                uint eventId = _saveData.ReadU32(SaveOffsets.BODY_EVENT_ID);
                int chapter = StoryJumpDatabase.EventIdToChapter(eventId);
                return chapter > 0 ? string.Format(LangText("第 {0} 章", "第{0}章"), chapter) : LangText("未知/特殊", "不明/特殊");
            }
            catch { return ""; }
        }

        // ============================================================
        // 通用小工具
        // ============================================================
        private Label RLabel(string text, float px, bool bold, Color color, Color back)
        {
            return new Label
            {
                Text = text ?? "",
                AutoSize = false,
                Font = Ui.Font(px, bold),
                ForeColor = color,
                BackColor = back,
                UseMnemonic = false,
                AutoEllipsis = false
            };
        }

        private Panel RLine(Color c)
        {
            return new Panel { BackColor = c, Height = 1 };
        }

        /// <summary>把数字框包进圆角输入宿主（并把 Visible 同步到宿主）。</summary>
        private UiFieldPanel HostNumber(NumericUpDown num, Control parent, Color fieldBack, float fontPx, bool bold, bool latin, HorizontalAlignment align, int radius = 8)
        {
            var host = new UiFieldPanel { Radius = radius, FillColor = fieldBack, BackColor = Color.White };
            host.Controls.Add(num);
            num.BorderStyle = BorderStyle.None;
            num.Font = Ui.Font(fontPx, bold, latin);
            num.ForeColor = Ui.Ink;
            num.BackColor = fieldBack;
            num.TextAlign = align;
            host.TrackFocus();
            parent.Controls.Add(host);
            _numHosts[num] = host;
            return host;
        }

        /// <summary>从宿主面板中安全地取出数字框。
        /// 注意：EnsureStripCover 会往宿主里加一个覆盖用 Panel 并 BringToFront，
        /// 所以 Controls[0] 在第二次布局时可能变成 Panel，绝不能直接强转。</summary>
        private static NumericUpDown FindNumberInHost(Control host)
        {
            if (host == null) return null;
            for (int i = 0; i < host.Controls.Count; i++)
            {
                var num = host.Controls[i] as NumericUpDown;
                if (num != null) return num;
            }
            return null;
        }

        private void PlaceNumberInHost(UiFieldPanel host, NumericUpDown num, int padLeft, int padRight)
        {
            if (host == null) return;
            if (num == null) num = FindNumberInHost(host);
            if (num == null) return;
            int nh = num.PreferredSize.Height;
            if (nh <= 0) nh = num.Height;
            if (nh < 18) nh = 18;
            // 原生按钮已移除：数字框宽度 = 宿主内部宽度（不再外溢，避免盖住圆角边框）
            int innerW = Math.Max(Ui.S(24), host.Width - padLeft - 2);
            num.SetBounds(padLeft, Math.Max(Ui.S(1), (host.Height - nh) / 2), innerW, nh);
            UiNumberBox.EnsureStripCover(host, num, host.FillColor);
        }

        private void RestyleExistingLabel(Label l, float px, bool bold, Color color, Color back, ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            if (l == null) return;
            l.AutoSize = false;
            l.Font = Ui.Font(px, bold);
            l.ForeColor = color;
            l.BackColor = back;
            l.TextAlign = align;
            l.UseMnemonic = false;
        }

        // ============================================================
        // 全局页
        // ============================================================
        private void BuildGlobalPage()
        {
            var page = tabGlobal;
            page.Controls.Clear();
            page.AutoScroll = false;

            _gLeft = new UiCard();
            page.Controls.Add(_gLeft);
            _gHeader = new UiCharHeader { Radius = 14 };
            _gLeft.Controls.Add(_gHeader);

            // ---- 左卡：存档信息 ----
            _gSecInfo = RLabel(LangText("存档信息", "セーブ情報"), 15f, true, Ui.Ink, Color.White);
            _gLineInfo = RLine(Ui.Hex("#EFEBE1"));
            _gLeft.Controls.Add(_gSecInfo); _gLeft.Controls.Add(_gLineInfo);

            string[] keysCn = { "平台", "存档槽", "游戏版本", "当前难度", "队伍人数", "当前位置", "推断章节:", "当前事件", "本档通关次数" };
            string[] keysJp = { "プラットフォーム", "セーブ枠", "バージョン", "現在の難易度", "パーティ人数", "現在地", "推定章:", "現在のイベント", "このセーブのクリア回数" };
            for (int i = 0; i < 9; i++)
            {
                _gKvKeys[i] = RLabel(LangText(keysCn[i], keysJp[i]), 12f, false, Ui.Hex("#6B7871"), Color.White);
                _gKvVals[i] = RLabel("-", 12.5f, true, Ui.Ink, Color.White);
                _gKvVals[i].TextAlign = ContentAlignment.MiddleRight;
                _gLeft.Controls.Add(_gKvKeys[i]);
                _gLeft.Controls.Add(_gKvVals[i]);
            }
            _gPlatVal = _gKvVals[0];
            _gSlotVal = _gKvVals[1];
            // 复用既有标签（LoadGlobalData 直接写它们）
            lblVersion.Text = "-"; RestyleExistingLabel(lblVersion, 12.5f, true, Ui.Ink, Color.White, ContentAlignment.MiddleRight);
            lblDifficulty.Text = "-"; RestyleExistingLabel(lblDifficulty, 12.5f, true, Ui.Ink, Color.White, ContentAlignment.MiddleRight);
            lblPartyCount.Text = "-"; RestyleExistingLabel(lblPartyCount, 12.5f, true, Ui.Ink, Color.White, ContentAlignment.MiddleRight);
            lblLocation.Text = "-"; RestyleExistingLabel(lblLocation, 12.5f, true, Ui.Ink, Color.White, ContentAlignment.MiddleRight);
            _gLeft.Controls.Add(lblVersion); _gLeft.Controls.Add(lblDifficulty); _gLeft.Controls.Add(lblPartyCount); _gLeft.Controls.Add(lblLocation);
            _gKvVals[2] = lblVersion; _gKvVals[3] = lblDifficulty; _gKvVals[4] = lblPartyCount; _gKvVals[5] = lblLocation;
            _gChapterVal = _gKvVals[6]; _gEventVal = _gKvVals[7]; _gClearVal = _gKvVals[8];

            // ---- 左卡：功能解锁 ----
            _gSecFlags = RLabel(LangText("功能解锁", "機能解放"), 15f, true, Ui.Ink, Color.White);
            _gLineFlags = RLine(Ui.Hex("#EFEBE1"));
            _gLeft.Controls.Add(_gSecFlags); _gLeft.Controls.Add(_gLineFlags);
            chkCCore.BackColor = Color.White; chkCCore.Font = Ui.Font(12.5f, false); chkCCore.TextColor = Ui.Hex("#2A3346"); chkCCore.Visible = true;
            chkFSChamber.BackColor = Color.White; chkFSChamber.Font = Ui.Font(12.5f, false); chkFSChamber.TextColor = Ui.Hex("#2A3346"); chkFSChamber.Visible = true;
            chkDropRate.BackColor = Color.White; chkDropRate.Font = Ui.Font(12.5f, false); chkDropRate.TextColor = Ui.Hex("#2A3346"); chkDropRate.Visible = true;
            _gLeft.Controls.Add(chkCCore); _gLeft.Controls.Add(chkFSChamber); _gLeft.Controls.Add(chkDropRate);

            // 说明 + 底部
            _gNoteLeft = new UiNote { BackColor = Color.White, Font = Ui.Font(11f), ForeColor = Ui.Hex("#74817B") };
            _gNoteLeft.Text = LangText("修改先写入内存缓冲；按 Ctrl+S 或右上角「保存」后写回文件，并自动重算双校验和。",
                "変更はまずメモリへ。Ctrl+S または右上の「保存」でファイルへ書き込み、チェックサムを再計算します。");
            _gLeft.Controls.Add(_gNoteLeft);
            _gFootLine = RLine(Ui.Hex("#F2EEE4"));
            _gLeft.Controls.Add(_gFootLine);
            _gFootHint = RLabel(LangText("修改即时生效，按 Ctrl+S\n写入存档", "変更は即時反映。Ctrl+S で\nセーブに書き込み"), 11f, false, Ui.Hex("#8A9690"), Color.White);
            _gLeft.Controls.Add(_gFootHint);
            _gBtnDiscard = new UiButton { Kind = UiButtonKind.Outline, Text = LangText("放弃", "破棄"), Font = Ui.Font(12.5f, true), BackColor = Color.White };
            _gBtnDiscard.Click += (s, e) => DiscardChanges();
            _gBtnSave = new UiButton { Kind = UiButtonKind.Primary, Text = LangText("保存存档", "セーブ"), Kbd = "Ctrl+S", Font = Ui.Font(12.5f, true), BackColor = Color.White };
            _gBtnSave.Click += (s, e) => menuFileSave_Click(s, e);
            _gLeft.Controls.Add(_gBtnDiscard); _gLeft.Controls.Add(_gBtnSave);
            _gBtnDiscard.Enabled = false;

            // ---- 右列：可编辑数据 ----
            _gEditCard = new UiCard();
            page.Controls.Add(_gEditCard);
            _gEditTitle = RLabel(LangText("可编辑数据", "編集可能データ"), 14.5f, true, Ui.Ink, Color.White);
            _gEditHint = RLabel(LangText("双击数值修改，即时写入内存缓冲", "数値をダブルクリックで編集（即時メモリへ）"), 11f, false, Ui.Faint2, Color.White);
            _gEditHint.TextAlign = ContentAlignment.MiddleRight;
            _gLineEdit = RLine(Ui.Hex("#EFEBE1"));
            _gEditCard.Controls.Add(_gEditTitle); _gEditCard.Controls.Add(_gEditHint); _gEditCard.Controls.Add(_gLineEdit);

            string[][] tileDefs =
            {
                new[] { "金币（Gald）", "ガルド" },
                new[] { "游戏时间（帧）", "プレイ時間" },
                new[] { "遇敌次数", "エンカウント数" },
                new[] { "命中次数", "ヒット数" },
                new[] { "Grade", "Grade" },
                new[] { "赌场筹码", "カジノチップ" },
                new[] { "难度", "難易度" },
                new[] { "本档通关次数", "このセーブのクリア回数" },
            };
            UiNumberBox[] tileNums = { numGald, numPlayTime, numEncount, numHit, numGrade, numCasinoChips, null, numClearCount };
            _gTileCapCn = new string[8]; _gTileCapJp = new string[8];
            for (int i = 0; i < 8; i++)
            {
                _gTileCapCn[i] = tileDefs[i][0]; _gTileCapJp[i] = tileDefs[i][1];
                var tile = new UiValueTile { Caption = LangText(tileDefs[i][0], tileDefs[i][1]), BackColor = Color.White };
                _gEditCard.Controls.Add(tile);
                _gTiles.Add(tile);
                if (tileNums[i] != null)
                {
                    tile.AttachNumber(tileNums[i]);
                    tile.EditRequested += (s, e) => BeginGlobalNumberEdit(tile);
                }
                else
                {
                    _gDiffSelect = new UiSelect { BackColor = Ui.Card2, FontPx = 15.5f, BoldFont = true };
                    _gDiffSelect.Bind(cmbDifficulty);
                    tile.AttachSelect(_gDiffSelect);
                }
            }
            // 全局页共用的唯一数值编辑器：平时隐藏，双击某个数值磁贴时出现在该磁贴数值位置
            _gNumEditor = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Ui.Ink,
                Font = Ui.Font(20f, true, true),
                AutoSize = false,
                Visible = false,
            };
            _gNumEditor.KeyDown += GNumEditor_KeyDown;
            _gNumEditor.LostFocus += (s, e) => CommitGlobalNumberEdit();
            _gEditCard.Controls.Add(_gNumEditor);

            // ---- 右列：队伍编排 ----
            _gPartyCard = new UiCard();
            page.Controls.Add(_gPartyCard);
            _gPartyTitle = RLabel(LangText("队伍编排", "パーティ編成"), 14.5f, true, Ui.Ink, Color.White);
            _gLineParty = RLine(Ui.Hex("#EFEBE1"));
            _gLeaderCap = RLabel(LangText("领队", "リーダー"), 11f, true, Ui.Hex("#6B7871"), Color.White);
            _gLeaderCap.TextAlign = ContentAlignment.MiddleRight;
            _gPartyCard.Controls.Add(_gPartyTitle); _gPartyCard.Controls.Add(_gLineParty); _gPartyCard.Controls.Add(_gLeaderCap);
            _gLeaderSelect = new UiSelect { BackColor = Color.White, FontPx = 12f, BoldFont = true, Radius = 8 };
            _gLeaderSelect.Bind(cmbLeader);
            _gPartyCard.Controls.Add(_gLeaderSelect);

            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var sel = new UiSelect
                {
                    DrawFrame = false,
                    BackColor = Color.White,
                    DrawChevron = false,
                    ChevronVisible = false,
                };
                sel.ClosedPainter = (g, r) => PaintPartySlot(g, r, idx, sel);
                sel.ItemPainter = (g, r, ii, txt, hov, isSel) =>
                {
                    PaintSlotPopupItem(g, r, ii, txt, hov, isSel);
                };
                sel.Bind(cmbPartySlot[i]);
                _gPartyCard.Controls.Add(sel);
                _gSlotSelects.Add(sel);
            }

            // ---- 右列：快捷修改 ----
            _gQuickCard = new UiCard();
            page.Controls.Add(_gQuickCard);
            _gQuickTitle = RLabel(LangText("快捷修改", "クイック編集"), 14.5f, true, Ui.Ink, Color.White);
            _gQuickHint = RLabel(LangText("一键写入内存缓冲，保存前可「放弃」还原", "ワンクリックでメモリへ。セーブ前なら「破棄」で戻せます"), 11f, false, Ui.Faint2, Color.White);
            _gQuickHint.TextAlign = ContentAlignment.MiddleRight;
            _gLineQuick = RLine(Ui.Hex("#EFEBE1"));
            _gQuickCard.Controls.Add(_gQuickTitle); _gQuickCard.Controls.Add(_gQuickHint); _gQuickCard.Controls.Add(_gLineQuick);

            UiButton[] qbtns = { btnJournalAll, btnItemBookAll, btnMaxAllLevel, btnAllTitles, btnAllADSkills, btnAllFSMax, btnAllCookingMax, btnAllItemsMax, btnMapAll };
            string[] qIcons = { "book", "grid", "star", "medal", "bolt", "hex", "bowl", "box", "map" };
            string[] qTintBack = { "#DCEFE5", "#E7EEFA", "#FCE7DD", "#EFEBFA", "#DCEFE5", "#E1F2EF", "#FCE7DD", "#E7EEFA", "#E4F1E9" };
            string[] qTintFore = { "#1B6A51", "#3D62AC", "#C05A34", "#6A57A8", "#1B6A51", "#1C8078", "#C05A34", "#3D62AC", "#2C8A5E" };
            string[][] qSubs =
            {
                new[] { "补全全部日志条目", "ジャーナルを全開放" },
                new[] { "解锁图鉴及开启道具", "図鑑と解放アイテムを取得" },
                new[] { "全员升至 Lv 200", "全員を Lv 200 に" },
                new[] { "解锁全部角色称号", "全キャラの称号を解放" },
                new[] { "掌握全部 AD 技能", "全追加スキルを習得" },
                new[] { "FS 容量全部拉满", "全FSチャンバーを MAX" },
                new[] { "料理熟练度全部 MAX", "全料理をマスター" },
                new[] { "背包道具补至上限", "全アイテムを上限まで" },
                new[] { "解锁全部区域地图", "全マップを開放" },
            };
            _gQuickSubCn = new string[qSubs.Length]; _gQuickSubJp = new string[qSubs.Length];
            for (int i = 0; i < qbtns.Length; i++)
            {
                var b = qbtns[i];
                b.Kind = UiButtonKind.TileAction;
                b.IconName = qIcons[i];
                b.IconTileBack = Ui.Hex(qTintBack[i]);
                b.IconTileFore = Ui.Hex(qTintFore[i]);
                _gQuickSubCn[i] = qSubs[i][0]; _gQuickSubJp[i] = qSubs[i][1];
                b.SubText = LangText(qSubs[i][0], qSubs[i][1]);
                b.BackColor = Color.White;
                b.Visible = true;
                _gQuickCard.Controls.Add(b);
                _gQuickBtns.Add(b);
            }

            // 数据联动
            cmbLeader.SelectedIndexChanged += (s, e) => { RefreshGlobalSummary(); UpdateRosterCards(); };
            for (int i = 0; i < cmbPartySlot.Length; i++)
                cmbPartySlot[i].SelectedIndexChanged += (s, e) => { UpdateRosterCards(); };
            cmbDifficulty.SelectedIndexChanged += (s, e) => { RefreshGlobalSummary(); };
            numClearCount.ValueChanged += (s, e) => { RefreshGlobalSummary(); };
            // 隐藏的模型 ComboBox 留在控件树里（ApplyTree/ApplyCombo 负责翻译下拉项；UiSelect 只负责显示）
            page.Controls.Add(cmbDifficulty); cmbDifficulty.Visible = false;
            page.Controls.Add(cmbLeader); cmbLeader.Visible = false;
            foreach (var cb in cmbPartySlot) { page.Controls.Add(cb); cb.Visible = false; }
            foreach (var sel in _gSlotSelects) sel.Invalidate();

            // 小窗口分区翻页：存档信息 / 可编辑数据 / 队伍编排 / 快捷修改
            _gPager = new UiPager { Visible = false, BackColor = Ui.Paper };
            _gPager.PageChanged += (s, e) => { _gPage = _gPager.PageIndex; LayoutGlobalPage(); };
            page.Controls.Add(_gPager);
            _gPager.BringToFront();
        }

        private void PaintPartySlot(Graphics g, RectangleF r, int idx, UiSelect sel)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool hover = r.Contains(PointToClient(Cursor.Position).X - sel.Left - (sel.Parent != null ? sel.Parent.Left : 0), PointToClient(Cursor.Position).Y - sel.Top - (sel.Parent != null ? sel.Parent.Top : 0));
            var rr = new RectangleF(0.5f, 0.5f, r.Width - 1f, r.Height - 1f);
            int selIdx = sel.Source != null ? sel.Source.SelectedIndex : -1;
            bool compact = _gSlotCompact || r.Width < Ui.SF(92);
            string pos = string.Format(LangText("位置 {0}", "枠 {0}"), idx + 1);
            if (selIdx <= 0)
            {
                using (var path = Ui.Round(rr, Ui.SF(11)))
                using (var pen = new Pen(Ui.Hex("#DCD5C5"), 1.4f) { DashPattern = new float[] { 2.4f, 2.2f } })
                    g.DrawPath(pen, path);
                float ex = compact ? Ui.SF(6) : Ui.SF(9);
                Ui.DrawTextEllipsis(g, pos, Ui.Font(compact ? 8.8f : 9.5f, true), Ui.Hex("#8F9C96"), new RectangleF(ex, Ui.SF(compact ? 15 : 14), r.Width - ex - Ui.SF(4), Ui.SF(13)), Ui.LeftMid);
                Ui.DrawTextEllipsis(g, LangText("（空）", "（空）"), Ui.Font(compact ? 10.5f : 11.5f, true), Ui.Hex("#A6B0AA"), new RectangleF(ex, Ui.SF(compact ? 32 : 31), r.Width - ex - Ui.SF(4), Ui.SF(16)), Ui.LeftMid);
                return;
            }
            Ui.FillRound(g, rr, Ui.SF(11), hover ? Color.White : Ui.Card2);
            Ui.DrawRound(g, rr, Ui.SF(11), hover ? Ui.Hex("#D9D2C2") : Ui.Line3, 1f);
            Image img = null;
            if (selIdx >= 1 && selIdx <= 7 && _charPortraits != null) img = _charPortraits[selIdx - 1];
            float av = compact ? Ui.SF(21) : Ui.SF(25);
            float ax = compact ? Ui.SF(5) : Ui.SF(7);
            Ui.DrawAvatar(g, new RectangleF(ax, (r.Height - av) / 2f, av, av), img, Ui.Hex("#2A5B49"), 1.5f * Ui.Scale);
            float tx = ax + av + (compact ? Ui.SF(4) : Ui.SF(5));
            var sf = Ui.Font(compact ? 8.8f : 9.5f, true);
            Ui.DrawTextEllipsis(g, pos, sf, Ui.Hex("#8F9C96"), new RectangleF(tx, Ui.SF(compact ? 14 : 13), r.Width - tx - Ui.SF(3), Ui.SF(13)), Ui.LeftMid);
            int leaderId = -1;
            try { if (_saveData != null) leaderId = _saveData.ReadU8(SaveOffsets.BODY_LEADER); } catch { }
            if (leaderId < 1 && cmbLeader != null) leaderId = cmbLeader.SelectedIndex + 1;   // 下拉索引0..6 ↔ 角色ID 1..7
            string name = Convert.ToString(sel.Source.Items[selIdx]);
            float ntx = tx;
            float nameY = compact ? Ui.SF(31) : Ui.SF(30);
            if (leaderId == selIdx)
            {
                Ui.DrawText(g, "★", Ui.Font(compact ? 8.4f : 10f, true), Ui.Gold, new RectangleF(tx, nameY, Ui.SF(10), Ui.SF(15)), Ui.LeftMid);
                ntx += Ui.SF(compact ? 8 : 11);
            }
            // 窄槽位下角色名按可用宽度自动缩字（日文片假名较长也不再截成「ル…」）
            float nameW = Math.Max(Ui.SF(12), r.Width - ntx - Ui.SF(2));
            float namePx = compact ? 9.7f : 11.5f;
            var nameFont = Ui.Font(namePx, true);
            while (namePx > 7.8f && Ui.TextWidth(name, nameFont) > nameW)
            {
                namePx -= 0.4f;
                nameFont = Ui.Font(namePx, true);
            }
            Ui.DrawTextEllipsis(g, name, nameFont, Ui.Ink, new RectangleF(ntx, nameY, nameW, Ui.SF(16)), Ui.LeftMid);
        }

        private void PaintSlotPopupItem(Graphics g, RectangleF r, int idx, string text, bool hov, bool isSel)
        {
            if (idx >= 1 && idx <= 7 && _charPortraits != null)
                Ui.DrawAvatar(g, new RectangleF(r.X + Ui.SF(8), r.Y + (r.Height - Ui.SF(26)) / 2f, Ui.SF(26), Ui.SF(26)), _charPortraits[idx - 1], Ui.Hex("#2A5B49"), 1.5f * Ui.Scale);
            Ui.DrawTextEllipsis(g, text, Ui.Font(12.5f, isSel || hov), isSel ? Ui.Ink : Ui.Hex("#2C3A33"), new RectangleF(r.X + Ui.SF(42), r.Y, r.Width - Ui.SF(70), r.Height), Ui.LeftMid);
            if (idx == 0)
                Ui.DrawText(g, LangText("空位", "空き"), Ui.Font(10f, false), Ui.Faint2, new RectangleF(r.Right - Ui.SF(44), r.Y, Ui.SF(38), r.Height), Ui.RightMid);
            if (isSel) UiIcon.Draw(g, "check", new RectangleF(r.Right - Ui.SF(24), r.Y + (r.Height - Ui.SF(12)) / 2f, Ui.SF(12), Ui.SF(12)), Ui.Accent, 2.4f);
        }

        // ---------------- 全局页数值编辑（单一共享编辑器，双击进入） ----------------
        /// <summary>点击编辑器以外的区域时提交并退出编辑状态（不可聚焦控件不会触发 LostFocus）。</summary>
        private sealed class GlobalEditClickFilter : IMessageFilter
        {
            private readonly MainForm _owner;
            public GlobalEditClickFilter(MainForm owner) { _owner = owner; }

            public bool PreFilterMessage(ref Message m)
            {
                // WM_LBUTTONDOWN / WM_RBUTTONDOWN / WM_MBUTTONDOWN
                if (m.Msg == 0x0201 || m.Msg == 0x0204 || m.Msg == 0x0207)
                {
                    var ed = _owner._gNumEditor;
                    if (ed != null && ed.Visible && m.HWnd != ed.Handle)
                        _owner.CommitGlobalNumberEdit();
                }
                return false;
            }
        }

        private void PlaceGlobalNumberEditor(UiValueTile tile)
        {
            if (tile == null || _gNumEditor == null) return;
            if (_gNumEditor.Parent != tile.Parent && tile.Parent != null)
            {
                tile.Parent.Controls.Add(_gNumEditor);
                _gNumEditor.BringToFront();
            }
            _gNumEditor.Bounds = new Rectangle(
                tile.Left + Ui.S(9), tile.Top + Ui.S(29),
                Math.Max(Ui.S(40), tile.Width - Ui.S(48)), Ui.S(34));
        }

        private void BeginGlobalNumberEdit(UiValueTile tile)
        {
            if (tile == null || tile.Number == null || _gNumEditor == null) return;
            if (_gNumEditor.Enabled == false || !tile.Number.Enabled) return;
            if (_gEditingTile != null && _gEditingTile != tile) CommitGlobalNumberEdit();
            _gEditingTile = tile;
            tile.Editing = true;
            tile.Invalidate();
            PlaceGlobalNumberEditor(tile);
            _gNumEditor.Text = tile.DisplayText;
            _gNumEditor.Visible = true;
            _gNumEditor.BringToFront();
            _gNumEditor.Focus();
            _gNumEditor.SelectAll();
        }

        private void GNumEditor_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true; e.Handled = true;
                CommitGlobalNumberEdit();
            }
            else if (e.KeyCode == Keys.Escape)
            {
                e.SuppressKeyPress = true; e.Handled = true;
                CancelGlobalNumberEdit();
            }
        }

        /// <summary>提交共享编辑器：解析并夹到该字段的最小/最大值；非法输入保持原值。</summary>
        private void CommitGlobalNumberEdit()
        {
            var tile = _gEditingTile;
            if (tile == null)
            {
                if (_gNumEditor != null) _gNumEditor.Visible = false;
                return;
            }
            if (_gNumEditor != null && _gNumEditor.Visible && tile.Number != null)
            {
                string raw = (_gNumEditor.Text ?? "").Trim().Replace(",", "").Replace(" ", "");
                decimal val;
                if (decimal.TryParse(raw, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out val))
                {
                    if (val < tile.Number.Minimum) val = tile.Number.Minimum;
                    if (val > tile.Number.Maximum) val = tile.Number.Maximum;
                    try { if (tile.Number.Value != val) tile.Number.Value = val; } catch { }
                }
            }
            _gEditingTile = null;
            tile.Editing = false;
            tile.Invalidate();
            if (_gNumEditor != null) _gNumEditor.Visible = false;
        }

        /// <summary>放弃编辑（Esc）：不写回任何值。</summary>
        private void CancelGlobalNumberEdit()
        {
            var tile = _gEditingTile;
            _gEditingTile = null;
            if (tile != null) { tile.Editing = false; tile.Invalidate(); }
            if (_gNumEditor != null) _gNumEditor.Visible = false;
        }

        private void LayoutGlobalPage()
        {
            if (_gLeft == null || tabGlobal == null) return;
            int W = tabGlobal.ClientSize.Width, H = tabGlobal.ClientSize.Height;
            UiLog("LayoutGlobalPage W=" + W + " H=" + H);
            if (W < 100 || H < 100) return;
            if (IsCompactLayout(W, H)) { LayoutGlobalCompact(W, H); return; }
            _gPager.Visible = false;
            _gLeft.Visible = _gEditCard.Visible = _gPartyCard.Visible = _gQuickCard.Visible = true;
            _gNoteLeft.Visible = true; _gSecFlags.Visible = true; _gLineFlags.Visible = true; _gFootHint.Visible = true;
            int padL = Ui.S(14), padT = Ui.S(12), padB = Ui.S(10), padR = Ui.S(14), gap = Ui.S(14);
            int leftW = Ui.S(384), leftH = H - padT - padB;
            _gLeft.SetBounds(padL, padT, leftW, leftH);

            // 左卡内部（按可用高度自适应压缩 kv 行距 / 开关行距 / 说明条）
            _gHeader.SetBounds(0, 0, leftW, Ui.S(88));
            int ix = Ui.S(18), iw = leftW - Ui.S(36);
            int footH = Ui.S(56);
            int footTop = leftH - footH;
            int bodyTop = Ui.S(88) + Ui.S(10);
            int bodyBottom = footTop - Ui.S(8);
            int availForBody = bodyBottom - bodyTop;
            int gapAfterKv = Ui.S(8);
            int togStep = availForBody < Ui.S(430) ? Ui.S(30) : Ui.S(35);
            int noteMin = Ui.S(30), noteMax = Ui.S(46);
            // 依次：存档信息标题(18+6) + 9 行 kv + 间隔 8 + 功能解锁标题(18+2) + 3 行开关 + 说明间隔 6 + 说明条
            int baseUsed = (Ui.S(18) + Ui.S(6)) + gapAfterKv + (Ui.S(18) + Ui.S(2)) + 3 * togStep + Ui.S(6) + noteMin;
            int kvH = Math.Max(Ui.S(22), Math.Min(Ui.S(33), (availForBody - baseUsed) / 9));
            int usedBody = (Ui.S(18) + Ui.S(6)) + 9 * kvH + gapAfterKv + (Ui.S(18) + Ui.S(2)) + 3 * togStep + Ui.S(6);
            int noteH = Math.Min(noteMax, Math.Max(noteMin, availForBody - usedBody));

            int y = bodyTop;
            _gSecInfo.SetBounds(ix, y, Ui.S(120), Ui.S(18));
            _gLineInfo.SetBounds(ix + Ui.S(72), y + Ui.S(9), iw - Ui.S(72), 1);
            y += Ui.S(18) + Ui.S(6);
            for (int i = 0; i < 9; i++)
            {
                _gKvKeys[i].SetBounds(ix, y, Ui.S(110), kvH);
                _gKvVals[i].SetBounds(ix + Ui.S(110), y, iw - Ui.S(110), kvH);
                y += kvH;
            }
            // 功能解锁
            y += Ui.S(8);
            _gSecFlags.SetBounds(ix, y, Ui.S(160), Ui.S(18));
            _gLineFlags.SetBounds(ix + Ui.S(72), y + Ui.S(9), iw - Ui.S(72), 1);
            y += Ui.S(18) + Ui.S(2);
            chkCCore.SetBounds(ix, y, iw, togStep);
            y += togStep;
            chkFSChamber.SetBounds(ix, y, iw, togStep);
            y += togStep;
            chkDropRate.SetBounds(ix, y, iw, togStep);
            y += togStep;

            // 底部（按钮宽度按当前语言文字自适应，保证文字居中完整显示）
            _gFootLine.SetBounds(0, footTop, leftW, 1);
            int discW = Math.Max(Ui.S(56), _gBtnDiscard.PreferredWidth(26));
            int saveW = Math.Max(Ui.S(118), _gBtnSave.PreferredWidth(28));
            int btnY = footTop + Ui.S(11);
            _gBtnSave.SetBounds(leftW - Ui.S(18) - saveW, btnY, saveW, Ui.S(34));
            _gBtnDiscard.SetBounds(leftW - Ui.S(18) - saveW - Ui.S(7) - discW, btnY, discW, Ui.S(34));
            int footHintW = Math.Max(Ui.S(70), _gBtnDiscard.Left - Ui.S(10) - ix);
            _gFootHint.SetBounds(ix, footTop + Ui.S(10), footHintW, Ui.S(36));
            // 说明条紧跟在功能解锁下方，按剩余高度自适应（不再与开关重叠）
            _gNoteLeft.SetBounds(ix, y + Ui.S(6), iw, noteH);
            _gNoteLeft.Visible = true;

            // 右列
            int rx = padL + leftW + gap;
            int rw = W - rx - padR;
            bool compactH = leftH < Ui.S(606);
            int th = compactH ? Ui.S(68) : Ui.S(80);
            int editH = Ui.S(46) + th * 2 + Ui.S(9) + Ui.S(13);
            int slotHt = compactH ? Ui.S(54) : Ui.S(64);
            int partyH = Ui.S(14) + Ui.S(28) + Ui.S(10) + slotHt + Ui.S(14);
            int quickTop = padT + editH + gap + partyH + gap;
            int quickH = leftH - editH - gap - partyH - gap;
            _gEditCard.SetBounds(rx, padT, rw, editH);
            _gPartyCard.SetBounds(rx, padT + editH + gap, rw, partyH);
            _gQuickCard.SetBounds(rx, quickTop, rw, quickH);

            // 可编辑数据卡
            int px = Ui.S(16);
            _gEditTitle.SetBounds(px, Ui.S(13), Ui.S(160), Ui.S(18));
            int editTitleW = Math.Max(Ui.S(80), Ui.TextWidth(_gEditTitle.Text ?? "", _gEditTitle.Font) + Ui.S(12));
            int editHintW = FitRightHint(_gEditHint, rw - Ui.S(16) - (px + editTitleW + Ui.S(10)), Ui.S(300));
            _gEditHint.SetBounds(rw - Ui.S(16) - editHintW, Ui.S(13), editHintW, Ui.S(18));
            _gLineEdit.SetBounds(px + Ui.S(96), Ui.S(22), rw - px - Ui.S(16) - Ui.S(96), 1);
            int tw = (rw - Ui.S(32) - Ui.S(27)) / 4;
            for (int i = 0; i < _gTiles.Count; i++)
            {
                int col = i % 4, row = i / 4;
                var tile = _gTiles[i];
                int tx = px + col * (tw + Ui.S(9));
                int ty = Ui.S(46) + row * (th + Ui.S(9));
                tile.SetBounds(tx, ty, tw, th);
                if (tile == _gEditingTile) PlaceGlobalNumberEditor(tile);
                if (tile.SelectCtl != null)
                {
                    tile.SelectCtl.SetBounds(Ui.S(8), Ui.S(28), tw - Ui.S(14), Ui.S(34));
                }
            }

            // 队伍编排卡
            _gPartyTitle.SetBounds(px, Ui.S(13), Ui.S(120), Ui.S(18));
            _gLineParty.SetBounds(px + Ui.S(74), Ui.S(22), rw - px - Ui.S(16) - Ui.S(74) - Ui.S(132), 1);
            int selW = Ui.S(Math.Max(96, Ui.TextWidth(cmbLeader != null && cmbLeader.SelectedIndex >= 0 ? Convert.ToString(cmbLeader.SelectedItem) : "", Ui.Font(12f, true)) + 56));
            int lcapW = Math.Max(Ui.S(28), Ui.TextWidth(_gLeaderCap.Text, _gLeaderCap.Font) + Ui.S(10));
            _gLeaderSelect.SetBounds(rw - Ui.S(16) - selW, Ui.S(8), selW, Ui.S(28));
            _gLeaderCap.SetBounds(rw - Ui.S(16) - selW - Ui.S(7) - lcapW, Ui.S(9), lcapW, Ui.S(26));
            int slotCount = Math.Max(1, _gSlotSelects.Count);   // 6 槽（与 BODY_PARTY_ORDER_COUNT 一致）
            int sw = (rw - Ui.S(32) - Ui.S(7) * (slotCount - 1)) / slotCount, sh = slotHt;
            _gSlotCompact = compactH || sw < Ui.S(90);
            for (int i = 0; i < _gSlotSelects.Count && i < 6; i++)
                _gSlotSelects[i].SetBounds(px + i * (sw + Ui.S(7)), Ui.S(46), sw, sh);
            _gSlotSelects[0].BackColor = Color.White;

            // 快捷修改卡
            _gQuickTitle.SetBounds(px, Ui.S(13), Ui.S(120), Ui.S(18));
            int quickTitleW = Math.Max(Ui.S(80), Ui.TextWidth(_gQuickTitle.Text ?? "", _gQuickTitle.Font) + Ui.S(12));
            int quickHintW = FitRightHint(_gQuickHint, rw - Ui.S(16) - (px + quickTitleW + Ui.S(10)), Ui.S(300));
            _gQuickHint.SetBounds(rw - Ui.S(16) - quickHintW, Ui.S(13), quickHintW, Ui.S(18));
            _gLineQuick.SetBounds(px + Ui.S(74), Ui.S(22), rw - px - Ui.S(16) - Ui.S(74) - (quickHintW + Ui.S(4)), 1);
            int gx = px, gy = Ui.S(44);
            int gw = rw - Ui.S(32), gh = _gQuickCard.Height - gy - Ui.S(14);
            int cellW = (gw - Ui.S(16)) / 3;
            int cellH = (gh - Ui.S(16)) / 3;
            for (int i = 0; i < _gQuickBtns.Count; i++)
            {
                int col = i % 3, row = i / 3;
                _gQuickBtns[i].SetBounds(gx + col * (cellW + Ui.S(8)), gy + row * (cellH + Ui.S(8)), cellW, cellH);
            }
            _gNoteLeft.Visible = true;
        }

        /// <summary>小窗口：全局页拆为「存档信息 / 可编辑数据 / 队伍编排 / 快捷修改」4 页，一次只显示一张满宽卡片。</summary>
        private void LayoutGlobalCompact(int W, int H)
        {
            int pad = Ui.S(12);
            int pagerH = Ui.S(34);
            _gPager.Visible = true;
            _gPager.Labels = new[]
            {
                LangText("存档信息", "セーブ情報"),
                LangText("可编辑数据", "編集可能データ"),
                LangText("队伍编排", "パーティ編成"),
                LangText("快捷修改", "クイック編集"),
            };
            _gPager.PageCount = 4;
            _gPager.PageIndex = _gPage = Math.Max(0, Math.Min(3, _gPage));
            _gPager.SetBounds(pad, Ui.S(6), W - pad * 2, pagerH);
            _gPager.BringToFront();
            int top = Ui.S(6) + pagerH + Ui.S(6);
            int areaY = top, areaW = W - pad * 2, areaH = Math.Max(Ui.S(120), H - top - Ui.S(8));
            int page = _gPage;
            _gLeft.Visible = page == 0;
            _gEditCard.Visible = page == 1;
            _gPartyCard.Visible = page == 2;
            _gQuickCard.Visible = page == 3;
            if (page == 0) { _gLeft.SetBounds(pad, areaY, areaW, areaH); LayoutGlobalLeftCompact(areaW, areaH); }
            else if (page == 1) { _gEditCard.SetBounds(pad, areaY, areaW, areaH); LayoutGlobalEditCompact(areaW, areaH); }
            else if (page == 2) { _gPartyCard.SetBounds(pad, areaY, areaW, areaH); LayoutGlobalPartyCompact(areaW, areaH); }
            else { _gQuickCard.SetBounds(pad, areaY, areaW, areaH); LayoutGlobalQuickCompact(areaW, areaH); }
        }

        private void LayoutGlobalLeftCompact(int w, int h)
        {
            _gHeader.SetBounds(0, 0, w, Ui.S(84));
            int ix = Ui.S(16), iw = Math.Max(Ui.S(120), w - Ui.S(32));
            int footH = Ui.S(48);
            int footTop = h - footH;
            _gSecFlags.Visible = false; _gLineFlags.Visible = false;
            _gNoteLeft.Visible = false; _gFootHint.Visible = false;
            int y = Ui.S(92);
            _gSecInfo.SetBounds(ix, y, Ui.S(120), Ui.S(18));
            _gLineInfo.SetBounds(ix + Ui.S(72), y + Ui.S(9), Math.Max(10, iw - Ui.S(72)), 1);
            y += Ui.S(24);
            int colGap = Ui.S(12);
            int colW = (iw - colGap) / 2;
            int keyW = Math.Min(Ui.S(96), Math.Max(Ui.S(50), colW / 2));
            int kvAvail = Math.Max(Ui.S(100), footTop - Ui.S(48) - y);
            int kvH = Math.Max(Ui.S(20), Math.Min(Ui.S(28), kvAvail / 5));
            for (int i = 0; i < 9; i++)
            {
                int col = i < 5 ? 0 : 1;
                int row = i < 5 ? i : i - 5;
                int x = ix + col * (colW + colGap);
                int yy = y + row * kvH;
                _gKvKeys[i].SetBounds(x, yy, keyW, kvH);
                _gKvVals[i].SetBounds(x + keyW, yy, Math.Max(Ui.S(40), colW - keyW), kvH);
            }
            int togY = y + 5 * kvH + Ui.S(6);
            int togH = Math.Max(Ui.S(22), Math.Min(Ui.S(30), footTop - togY - Ui.S(6)));
            int togGap = Ui.S(8);
            int tgW = Math.Max(Ui.S(90), (iw - togGap * 2) / 3);
            if (togY + togH > footTop - Ui.S(2)) togY = Math.Max(y + 5 * kvH, footTop - Ui.S(2) - togH);
            chkCCore.SetBounds(ix, togY, tgW, togH);
            chkFSChamber.SetBounds(ix + tgW + togGap, togY, tgW, togH);
            chkDropRate.SetBounds(ix + 2 * (tgW + togGap), togY, tgW, togH);

            _gFootLine.SetBounds(0, footTop, w, 1);
            int discW = Math.Max(Ui.S(58), _gBtnDiscard.PreferredWidth(22));
            int saveW = Math.Max(Ui.S(108), _gBtnSave.PreferredWidth(24));
            int btnY = footTop + Ui.S(7);
            _gBtnSave.SetBounds(w - Ui.S(16) - saveW, btnY, saveW, Ui.S(34));
            _gBtnDiscard.SetBounds(w - Ui.S(16) - saveW - Ui.S(8) - discW, btnY, discW, Ui.S(34));
        }

        private void LayoutGlobalEditCompact(int w, int h)
        {
            int px = Ui.S(16);
            _gEditTitle.SetBounds(px, Ui.S(12), Ui.S(160), Ui.S(18));
            int editTitleW = Math.Max(Ui.S(80), Ui.TextWidth(_gEditTitle.Text ?? "", _gEditTitle.Font) + Ui.S(12));
            int editHintW = FitRightHint(_gEditHint, w - Ui.S(16) - (px + editTitleW + Ui.S(10)), Ui.S(120));
            _gEditHint.SetBounds(w - Ui.S(16) - editHintW, Ui.S(14), editHintW, Ui.S(18));
            _gLineEdit.SetBounds(px + Ui.S(96), Ui.S(22), Math.Max(10, w - px - Ui.S(16) - Ui.S(96)), 1);
            int cols = w < Ui.S(560) ? 2 : 3;
            int rows = Math.Max(1, (_gTiles.Count + cols - 1) / cols);
            int top = Ui.S(44);
            int cellH = Math.Max(Ui.S(58), Math.Min(Ui.S(98), (h - top - Ui.S(16) - (rows - 1) * Ui.S(8)) / rows));
            int cellW = (w - px * 2 - (cols - 1) * Ui.S(8)) / cols;
            for (int i = 0; i < _gTiles.Count; i++)
            {
                int col = i % cols, row = i / cols;
                var tile = _gTiles[i];
                int tx = px + col * (cellW + Ui.S(8));
                int ty = top + row * (cellH + Ui.S(8));
                tile.SetBounds(tx, ty, cellW, cellH);
                if (tile == _gEditingTile) PlaceGlobalNumberEditor(tile);
                if (tile.SelectCtl != null)
                {
                    tile.SelectCtl.SetBounds(Ui.S(8), Ui.S(28), Math.Max(Ui.S(50), cellW - Ui.S(20)),
                        Math.Min(Ui.S(34), Math.Max(Ui.S(22), cellH - Ui.S(36))));
                }
            }
        }

        private void LayoutGlobalPartyCompact(int w, int h)
        {
            int px = Ui.S(16);
            _gPartyTitle.SetBounds(px, Ui.S(12), Ui.S(120), Ui.S(18));
            int selW = Ui.S(Math.Max(96, Ui.TextWidth(cmbLeader != null && cmbLeader.SelectedIndex >= 0 ? Convert.ToString(cmbLeader.SelectedItem) : "", Ui.Font(12f, true)) + 56));
            int lcapW = Math.Max(Ui.S(28), Ui.TextWidth(_gLeaderCap.Text ?? "", _gLeaderCap.Font) + Ui.S(10));
            _gLeaderSelect.SetBounds(w - Ui.S(16) - selW, Ui.S(8), selW, Ui.S(28));
            _gLeaderCap.SetBounds(w - Ui.S(16) - selW - Ui.S(7) - lcapW, Ui.S(9), lcapW, Ui.S(26));
            _gLineParty.SetBounds(px + Ui.S(74), Ui.S(22),
                Math.Max(10, w - px - Ui.S(16) - Ui.S(74) - (selW + lcapW + Ui.S(24))), 1);
            int cols = 3, top = Ui.S(48);
            int sw = (w - px * 2 - Ui.S(8) * (cols - 1)) / cols;
            int sh = Math.Max(Ui.S(50), Math.Min(Ui.S(74), (h - top - Ui.S(16) - Ui.S(8)) / 2));
            _gSlotCompact = true;
            for (int i = 0; i < _gSlotSelects.Count && i < 6; i++)
            {
                int col = i % cols, row = i / cols;
                _gSlotSelects[i].SetBounds(px + col * (sw + Ui.S(8)), top + row * (sh + Ui.S(8)), sw, sh);
            }
            _gSlotSelects[0].BackColor = Color.White;
        }

        private void LayoutGlobalQuickCompact(int w, int h)
        {
            int px = Ui.S(16);
            _gQuickTitle.SetBounds(px, Ui.S(12), Ui.S(120), Ui.S(18));
            int quickTitleW = Math.Max(Ui.S(80), Ui.TextWidth(_gQuickTitle.Text ?? "", _gQuickTitle.Font) + Ui.S(12));
            int quickHintW = FitRightHint(_gQuickHint, w - Ui.S(16) - (px + quickTitleW + Ui.S(10)), Ui.S(120));
            _gQuickHint.SetBounds(w - Ui.S(16) - quickHintW, Ui.S(13), quickHintW, Ui.S(18));
            _gLineQuick.SetBounds(px + Ui.S(74), Ui.S(22),
                Math.Max(10, w - px - Ui.S(16) - Ui.S(74) - (quickHintW + Ui.S(4))), 1);
            int gx = px, gy = Ui.S(42);
            int gw = w - px * 2, gh = Math.Max(Ui.S(120), h - gy - Ui.S(14));
            int cols = 3, rows = 3;
            int cellW = (gw - Ui.S(8) * (cols - 1)) / cols;
            int cellH = (gh - Ui.S(8) * (rows - 1)) / rows;
            for (int i = 0; i < _gQuickBtns.Count; i++)
            {
                int col = i % cols, row = i / cols;
                _gQuickBtns[i].SetBounds(gx + col * (cellW + Ui.S(8)), gy + row * (cellH + Ui.S(8)), cellW, cellH);
            }
        }

        /// <summary>右对齐提示文字：按文本宽度自适应；空间不足时逐级缩小字号，返回可用宽度。</summary>
        private int FitRightHint(Label lbl, int availW, int minW)
        {
            if (lbl == null) return Math.Max(Ui.S(60), Math.Max(minW, availW));
            string t = lbl.Text ?? "";
            float px = 11f;
            lbl.Font = Ui.Font(px, false);
            int tw = Ui.TextWidth(t, lbl.Font) + Ui.S(6);
            while (tw > availW && px > 8.5f)
            {
                px -= 0.5f;
                lbl.Font = Ui.Font(px, false);
                tw = Ui.TextWidth(t, lbl.Font) + Ui.S(6);
            }
            int w = Math.Min(Math.Max(minW, tw), Math.Max(Ui.S(60), availW));
            return w;
        }

        /// <summary>刷新左卡抬头（领队头像/姓名/标签）与 9 行 kv、章节/事件。</summary>
        private void RefreshGlobalSummary()
        {
            if (_gHeader == null) return;
            string plat = _saveData != null && _saveData.Platform == Platform.Ps2 ? "PS2" : "3DS";
            _gPlatVal.Text = _saveData == null ? "-" : plat;
            _gSlotVal.Text = _saveData == null ? "-" : GetSlotText(_saveData.FilePath);
            _gChapterVal.Text = "-";
            _gEventVal.Text = "-";
            if (_saveData != null && _saveData.Type == SaveType.ToaXxx)
            {
                try
                {
                    uint eventId = _saveData.ReadU32(SaveOffsets.BODY_EVENT_ID);
                    string desc = StoryJumpDatabase.GetEventDescription(eventId);
                    _gEventVal.Text = string.IsNullOrEmpty(desc) ? ("#" + eventId) : desc;
                    int chapter = StoryJumpDatabase.EventIdToChapter(eventId);
                    _gChapterVal.Text = chapter > 0 ? string.Format(LangText("第 {0} 章", "第{0}章"), chapter) : LangText("未知/特殊", "不明/特殊");
                }
                catch { }
                try { _gClearVal.Text = string.Format(LangText("{0} 次", "回数 {0}"), numClearCount.Value.ToString("0")); } catch { }
            }
            else if (_saveData != null)
            {
                _gChapterVal.Text = "-"; _gEventVal.Text = "-"; _gClearVal.Text = "-";
            }
            else
            {
                _gPlatVal.Text = "-"; _gSlotVal.Text = "-"; _gClearVal.Text = "-";
            }

            // 抬头：领队（0 等同卢克=1）
            int leaderId = 0;
            try { if (_saveData != null) { leaderId = _saveData.ReadU8(SaveOffsets.BODY_LEADER); if (leaderId < 1 || leaderId > 7) leaderId = 1; } } catch { leaderId = 1; }
            Image img = (leaderId >= 1 && leaderId <= 7 && _charPortraits != null) ? _charPortraits[leaderId - 1] : null;
            string name = "-";
            int lv = 0;
            if (cmbLeader != null && cmbLeader.SelectedIndex >= 0 && cmbLeader.SelectedIndex < cmbLeader.Items.Count)
                name = Convert.ToString(cmbLeader.Items[cmbLeader.SelectedIndex]);
            if (leaderId >= 1 && leaderId < CharNames.Length)
            {
                try
                {
                    int off = _saveData.GetCharBaseOffset(leaderId);
                    lv = (int)(_saveData.ReadU32(off + SaveOffsets.CHAR_LEVEL) & 0xFF);
                    if (string.IsNullOrEmpty(name) || name == "-") name = Lang.T(CharNames[leaderId]);
                }
                catch { }
            }
            int csState = ChecksumViewState();
            var chips = new List<UiCharHeader.ChipInfo>();
            if (_saveData != null)
            {
                chips.Add(new UiCharHeader.ChipInfo { Text = LangText("领队", "リーダー"), Bg = Ui.ChipLeadBg, Fg = Ui.ChipLeadFg });
                if (lv > 0) chips.Add(new UiCharHeader.ChipInfo { Text = "Lv " + lv, Bg = Ui.ChipDarkBg, Fg = Color.White });
                string diff = lblDifficulty != null ? lblDifficulty.Text : "-";
                if (!string.IsNullOrEmpty(diff) && diff != "-") chips.Add(new UiCharHeader.ChipInfo { Text = diff, Bg = Ui.ChipPlainBg, Fg = Ui.ChipPlainFg });
            }
            _gHeader.ValidState = csState;
            _gHeader.SetData(img, _saveData == null ? "-" : name, ChecksumStateText(csState, false),
                _saveData != null, chips.ToArray());
        }
    }
}
