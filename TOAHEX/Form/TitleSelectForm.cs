using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace TOAHEX
{
    public class TitleSelectForm : Form
    {
        private TextBox txtSearch;
        private DataGridView dgvTitles;
        private UiButton btnOK;
        private UiButton btnCancel;
        private int _charSlotIndex;
        private int _currentTitleIndex;
        /// <summary>选中的称号存档索引：0=无称号，1..N=称号槽位（与 CHAR_TITLE_INDEX 一致）。</summary>
        public int SelectedTitleIndex { get; private set; }

        public TitleSelectForm(int charSlotIndex, int currentTitleIndex = 0)
        {
            _charSlotIndex = charSlotIndex;
            _currentTitleIndex = currentTitleIndex;
            InitUi();
        }

        private void InitUi()
        {
            Text = LangText("选择称号", "称号選択");
            UiDialogKit.PrepareForm(this, 560, 520);

            txtSearch = new TextBox();
            txtSearch.TextChanged += TxtSearch_TextChanged;

            dgvTitles = new UiDataGridView();
            dgvTitles.AllowUserToAddRows = false;
            dgvTitles.AllowUserToDeleteRows = false;
            dgvTitles.ReadOnly = true;
            dgvTitles.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvTitles.MultiSelect = false;
            dgvTitles.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvTitles.CellDoubleClick += DgvTitles_CellDoubleClick;

            btnOK = new UiButton { Text = LangText("确定", "OK") };
            btnOK.Click += BtnOK_Click;
            btnCancel = new UiButton { Text = LangText("取消", "キャンセル") };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            UiDialogKit.LayoutPicker(this, txtSearch, dgvTitles, null, btnOK, btnCancel);
            AcceptButton = btnOK;
            CancelButton = btnCancel;

            BuildTitleTable("");
            SelectedTitleIndex = -1;
        }

        private string LangText(string cn, string jp)
        {
            // 统一走词典：Dictory/ 下按语言加载，缺失时回退 jp / 中文原文
            return Lang.T(cn, jp);
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            BuildTitleTable(txtSearch.Text);
        }

        private void BuildTitleTable(string keyword)
        {
            try
            {
                bool en = LanguageConfig.Current == Language.EN;
                string colName = LangText("名称", "名称");
                string kw = (keyword ?? "").Trim();
                var table = new DataTable();
                table.Columns.Add(LangText("索引", "索引"), typeof(int));
                if (en)
                {
                    table.Columns.Add(colName, typeof(string));
                }
                else
                {
                    table.Columns.Add(LangText("日文名", "日本語名"), typeof(string));
                    table.Columns.Add(LangText("中文名", "中国語名"), typeof(string));
                }

                // 首行「(无)」= 存档索引 0，可清除当前称号；称号编号 1..N 与角色页勾选列表一致（1 基）
                string noneText = LangText("(无)", "(なし)");
                bool noneHit = kw.Length == 0 || noneText.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                    || "无".IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0 || "0" == kw;
                if (noneHit)
                {
                    if (en) table.Rows.Add(0, noneText);
                    else table.Rows.Add(0, noneText, noneText);
                }
                var titles = TitleDatabase.GetAllTitles(_charSlotIndex);
                foreach (var t in titles)
                {
                    int saveIdx = t.Index + 1;
                    string enName = en ? Lang.TContent(t.Cn) : null;
                    if (kw.Length > 0)
                    {
                        bool hit = saveIdx.ToString().IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                            || (t.Jp ?? "").IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                            || (t.Cn ?? "").IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (en && enName != null && enName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) hit = true;
                        if (!hit) continue;
                    }
                    if (en) table.Rows.Add(saveIdx, enName);
                    else table.Rows.Add(saveIdx, t.Jp, t.Cn);
                }

                dgvTitles.DataSource = table;
                if (dgvTitles.Columns.Count > 0)
                {
                    string colIdx = LangText("索引", "索引");
                    string colJp = LangText("日文名", "日本語名");
                    string colCn = LangText("中文名", "中国語名");
                    if (dgvTitles.Columns.Contains(colIdx))
                        dgvTitles.Columns[colIdx].Width = 50;
                    if (dgvTitles.Columns.Contains(colName))
                        dgvTitles.Columns[colName].Width = 400;
                    if (dgvTitles.Columns.Contains(colJp))
                        dgvTitles.Columns[colJp].Width = 200;
                    if (dgvTitles.Columns.Contains(colCn))
                        dgvTitles.Columns[colCn].Width = 200;
                }
                // 无搜索词时预选当前称号（未找到退首行）；有关键字时选第一条结果
                int pick = 0;
                if (kw.Length == 0)
                {
                    for (int i = 0; i < dgvTitles.Rows.Count; i++)
                    {
                        if (Convert.ToInt32(dgvTitles.Rows[i].Cells[0].Value) == _currentTitleIndex) { pick = i; break; }
                    }
                }
                if (dgvTitles.Rows.Count > 0)
                {
                    if (pick >= dgvTitles.Rows.Count) pick = 0;
                    dgvTitles.ClearSelection();
                    dgvTitles.Rows[pick].Selected = true;
                    dgvTitles.CurrentCell = dgvTitles.Rows[pick].Cells[0];
                }
            }
            catch { }
        }

        private void DgvTitles_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) SelectRow(e.RowIndex);
        }

        private void BtnOK_Click(object sender, EventArgs e)
        {
            if (dgvTitles.SelectedRows.Count > 0) SelectRow(dgvTitles.SelectedRows[0].Index);
        }

        private void SelectRow(int rowIndex)
        {
            try
            {
                var row = dgvTitles.Rows[rowIndex];
                string colIdx = LangText("索引", "索引");
                if (dgvTitles.Columns.Contains(colIdx) && row.Cells[colIdx].Value != null)
                {
                    SelectedTitleIndex = (int)row.Cells[colIdx].Value;
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch { }
        }
    }
}
