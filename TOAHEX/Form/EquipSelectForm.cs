using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace TOAHEX
{
    /// <summary>
    /// 装备选择器对话框：
    /// 槽位 0-3 = 武器/防具/饰品1/饰品2（按道具掩码 + 槽位类型过滤，EquipService.GetCandidateIds）；
    /// 槽位 4 = 響律符（C·コア 92..121）。列表显示"背包(未装备份数)"与"穿戴者"，
    /// 顶部搜索框实时过滤，"(无)"与当前已装备项恒保留可见。确定/双击返回 SelectedEquipId。
    /// 仅负责选择；背包增减与属性重算由 EquipService.ChangeEquipment 统一完成。
    /// </summary>
    public class EquipSelectForm : Form
    {
        private TextBox txtSearch;
        private DataGridView dgvItems;
        private Label lblHint;
        private UiButton btnOK;
        private UiButton btnCancel;
        public int SelectedEquipId { get; private set; }

        private readonly int _charIndex;
        private readonly int _slotIndex;
        private readonly int _currentId;
        private readonly SaveData _save;

        public EquipSelectForm(int charIndex, int slotIndex, int currentId, SaveData save = null)
        {
            _charIndex = charIndex;
            _slotIndex = slotIndex;
            _currentId = currentId;
            _save = save;
            SelectedEquipId = -1;
            InitUi();
        }

        private void InitUi()
        {
            Text = LangText("选择装备", "装備選択") + " - " + SlotName(_slotIndex);
            UiDialogKit.PrepareForm(this, 580, 520);

            txtSearch = new TextBox();
            txtSearch.TextChanged += TxtSearch_TextChanged;

            dgvItems = new UiDataGridView();
            dgvItems.AllowUserToAddRows = false;
            dgvItems.AllowUserToDeleteRows = false;
            dgvItems.ReadOnly = true;
            dgvItems.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvItems.MultiSelect = false;
            dgvItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvItems.CellDoubleClick += DgvItems_CellDoubleClick;

            lblHint = new Label();
            lblHint.Text = LangText("「背包」为未装备份数；选背包 0 的装备将凭空生成 1 份，旧装备自动退回背包。",
                "「バッグ」は未装備の数。0の装備を選ぶと新規生成され、旧装備はバッグへ戻ります。");

            btnOK = new UiButton { Text = LangText("确定", "OK") };
            btnOK.Click += BtnOK_Click;
            btnCancel = new UiButton { Text = LangText("取消", "キャンセル") };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            UiDialogKit.LayoutPicker(this, txtSearch, dgvItems, lblHint, btnOK, btnCancel);
            AcceptButton = btnOK;
            CancelButton = btnCancel;

            BuildTable("");
        }

        public static string SlotName(int slotIndex)
        {
            switch (slotIndex)
            {
                case 0: return Lang.T("武器", "武器");
                case 1: return Lang.T("防具", "防具");
                case 2: return Lang.T("饰品1", "アクセ1");
                case 3: return Lang.T("饰品2", "アクセ2");
                case 4: return Lang.T("响律符", "響律符");
                default: return "?";
            }
        }

        private string LangText(string cn, string jp)
        {
            // 统一走词典：Dictory/ 下按语言加载，缺失时回退 jp / 中文原文
            return Lang.T(cn, jp);
        }

        // 构建列表：首项"(无)"(Id=0)；其余按角色/槽位权威候选；搜索时"(无)"与当前装备项恒保留
        private void BuildTable(string keyword)
        {
            try
            {
                string nameCol = LangText("名称", "名称");
                string bagCol = LangText("背包", "バッグ");
                string noteCol = LangText("备注", "備考");

                var table = new DataTable();
                table.Columns.Add("Icon", typeof(Image));
                table.Columns.Add("ID", typeof(int));
                table.Columns.Add(nameCol, typeof(string));
                table.Columns.Add(bagCol, typeof(string));
                table.Columns.Add(noteCol, typeof(string));

                string noneText = LangText("(无)", "(なし)");
                bool keywordEmpty = string.IsNullOrEmpty(keyword);
                table.Rows.Add(null, 0, noneText, "", "");

                var added = new HashSet<int>();
                foreach (int id in EquipIndexDatabase.GetEquipItemIdsForSlot(_charIndex, _slotIndex))
                {
                    if (id == _currentId) continue; // 当前装备项由末尾统一补回
                    string name = ResolveName(id);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (!keywordEmpty && name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    AddRow(table, added, id, name);
                }

                // 当前已装备项恒在列表末尾可见（即使不匹配搜索词）
                if (_currentId != 0 && !added.Contains(_currentId))
                {
                    table.Rows.Add(ItemIcons.GetIcon(_currentId), _currentId, ResolveName(_currentId), BagText(_currentId), NoteText(_currentId));
                    added.Add(_currentId);
                }

                // 图标列是 Image 类型：关闭自动生成并手工建列，避免退化成文本列
                dgvItems.AutoGenerateColumns = false;
                dgvItems.DataSource = null;
                dgvItems.Columns.Clear();
                dgvItems.Columns.Add(ItemIcons.CreateIconColumn());
                dgvItems.Columns.Add(PickerTextColumn("ID", "ID", 0, 50));
                dgvItems.Columns.Add(PickerTextColumn(nameCol, nameCol, 230, 0));
                dgvItems.Columns.Add(PickerTextColumn(bagCol, bagCol, 60, 0));
                dgvItems.Columns.Add(PickerTextColumn(noteCol, noteCol, 140, 0));
                dgvItems.DataSource = table;

                // 空搜索预选当前装备项；有关键字时选第一条命中候选（跳过"(无)"与末尾补回的当前装备），
                // 否则回车/确定永远选中旧装备，搜索形同虚设。
                if (keywordEmpty) SelectCurrent();
                else SelectFirstMatch();
            }
            catch { }
        }

        private static DataGridViewTextBoxColumn PickerTextColumn(string colName, string header, int fillWeight, int width)
        {
            var col = new DataGridViewTextBoxColumn
            {
                Name = colName,
                DataPropertyName = colName,
                HeaderText = header,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            };
            if (fillWeight > 0) col.FillWeight = fillWeight;
            if (width > 0)
            {
                // 固定宽度列（ID）：不参与 Fill 权重，避免被压到只剩 "2..."
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                col.Width = Ui.S(width);
            }
            return col;
        }

        private void AddRow(DataTable table, HashSet<int> added, int id, string name)
        {
            if (!added.Add(id)) return;
            table.Rows.Add(ItemIcons.GetIcon(id), id, name, BagText(id), NoteText(id));
        }

        private string BagText(int id)
        {
            if (id <= 0 || _save == null) return "";
            return _save.ReadItemQty(id).ToString();
        }

        private string NoteText(int id)
        {
            if (id <= 0) return "";
            int qty = _save != null ? _save.ReadItemQty(id) : 0;
            var notes = new List<string>();
            if (_save != null)
            {
                var wearers = EquipService.GetWearerChars(_save, id, _slotIndex);
                var others = new List<string>();
                foreach (int c in wearers)
                {
                    if (c == _charIndex) continue;
                    others.Add(EquipService.CharName(c));
                }
                if (others.Count > 0)
                    notes.Add(string.Format(LangText("穿戴:{0}", "装備:{0}"), string.Join(",", others.ToArray())));
                else if (wearers.Contains(_charIndex))
                    notes.Add(LangText("当前穿戴", "装備中"));
            }
            if (_slotIndex != EquipService.SlotCore && qty == 0)
                notes.Add(LangText("背包0（将生成）", "バッグ0(生成)"));
            if (_slotIndex == EquipService.SlotCore && qty == 0)
                notes.Add(LangText("背包0（将补1）", "バッグ0(補填)"));
            return string.Join(" · ", notes.ToArray());
        }

        private string ResolveName(int id)
        {
            if (id == 0) return LangText("(无)", "(なし)");
            if (_slotIndex == 4)
            {
                string n = KyouritsufuDatabase.GetName(id);
                if (!string.IsNullOrEmpty(n)) return n;
            }
            string name = ItemDatabase.GetById(id)?.Name;
            return string.IsNullOrEmpty(name) ? string.Format("(ID:{0})", id) : name;
        }

        private void SelectCurrent()
        {
            try
            {
                for (int i = 0; i < dgvItems.Rows.Count; i++)
                {
                    if ((int)dgvItems.Rows[i].Cells["ID"].Value == _currentId)
                    {
                        dgvItems.ClearSelection();
                        dgvItems.Rows[i].Selected = true;
                        dgvItems.CurrentCell = dgvItems.Rows[i].Cells["ID"];
                        return;
                    }
                }
                if (dgvItems.Rows.Count > 0)
                {
                    dgvItems.ClearSelection();
                    dgvItems.Rows[0].Selected = true;
                    dgvItems.CurrentCell = dgvItems.Rows[0].Cells["ID"];
                }
            }
            catch { }
        }

        private void SelectFirstMatch()
        {
            try
            {
                int currentRow = -1;
                for (int i = 0; i < dgvItems.Rows.Count; i++)
                {
                    int id = Convert.ToInt32(dgvItems.Rows[i].Cells["ID"].Value);
                    if (id == _currentId) { currentRow = i; continue; }
                    if (id == 0) continue;
                    dgvItems.ClearSelection();
                    dgvItems.Rows[i].Selected = true;
                    dgvItems.CurrentCell = dgvItems.Rows[i].Cells["ID"];
                    return;
                }
                int pick = currentRow >= 0 ? currentRow : 0;   // 只命中当前装备时保留当前项，避免误选"(无)"
                if (dgvItems.Rows.Count > 0)
                {
                    dgvItems.ClearSelection();
                    dgvItems.Rows[pick].Selected = true;
                    dgvItems.CurrentCell = dgvItems.Rows[pick].Cells["ID"];
                }
            }
            catch { }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            BuildTable(txtSearch.Text);
        }

        private void DgvItems_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) SelectRow(e.RowIndex);
        }

        private void BtnOK_Click(object sender, EventArgs e)
        {
            if (dgvItems.SelectedRows.Count > 0) SelectRow(dgvItems.SelectedRows[0].Index);
        }

        private void SelectRow(int rowIndex)
        {
            try
            {
                var row = dgvItems.Rows[rowIndex];
                if (row.Cells["ID"].Value != null)
                {
                    SelectedEquipId = (int)row.Cells["ID"].Value;
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch { }
        }

#if DEBUG
        /// <summary>DEBUG 自检：导出表格列与全部行（供主窗体自检钩子写日志）。</summary>
        internal string DebugDump()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("title=" + Text + " cols=" + dgvItems.Columns.Count + " rows=" + dgvItems.Rows.Count);
            var heads = new List<string>();
            foreach (DataGridViewColumn c in dgvItems.Columns) heads.Add(c.HeaderText);
            sb.AppendLine("HEAD|" + string.Join("|", heads.ToArray()));
            for (int i = 0; i < dgvItems.Rows.Count; i++)
            {
                var cells = new List<string>();
                for (int c = 0; c < dgvItems.Columns.Count; c++)
                    cells.Add(Convert.ToString(dgvItems.Rows[i].Cells[c].Value));
                sb.AppendLine("ROW|" + string.Join("|", cells.ToArray()));
            }
            return sb.ToString();
        }
        #endif
    }
}
