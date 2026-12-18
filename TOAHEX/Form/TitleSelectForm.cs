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
        public int SelectedTitleIndex { get; private set; }

        public TitleSelectForm(int charSlotIndex)
        {
            _charSlotIndex = charSlotIndex;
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

                var titles = TitleDatabase.GetAllTitles(_charSlotIndex);
                foreach (var t in titles)
                {
                    string enName = en ? Lang.TContent(t.Cn) : null;
                    if (kw.Length > 0)
                    {
                        bool hit = t.Index.ToString().IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                            || (t.Jp ?? "").IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0
                            || (t.Cn ?? "").IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0;
                        if (en && enName != null && enName.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0) hit = true;
                        if (!hit) continue;
                    }
                    if (en) table.Rows.Add(t.Index, enName);
                    else table.Rows.Add(t.Index, t.Jp, t.Cn);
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
                // 默认选中首行，便于直接回车确定
                if (dgvTitles.Rows.Count > 0)
                {
                    dgvTitles.ClearSelection();
                    dgvTitles.Rows[0].Selected = true;
                    dgvTitles.CurrentCell = dgvTitles.Rows[0].Cells[0];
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
