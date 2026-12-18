using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace TOAHEX
{
    public class ArteSelectForm : Form
    {
        private TextBox txtSearch;
        private DataGridView dgvArtes;
        private UiButton btnOK;
        private UiButton btnCancel;
        public int SelectedArteId { get; private set; }
        private int _charIndex = -1;

        public ArteSelectForm()
        {
            _charIndex = -1;
            InitUi();
        }

        public ArteSelectForm(int charIndex)
        {
            _charIndex = charIndex;
            InitUi();
        }

        private void InitUi()
        {
            Text = LangText("选择术技", "アーツ選択");
            UiDialogKit.PrepareForm(this, 520, 480);

            txtSearch = new TextBox();
            txtSearch.TextChanged += TxtSearch_TextChanged;

            dgvArtes = new UiDataGridView();
            dgvArtes.AllowUserToAddRows = false;
            dgvArtes.AllowUserToDeleteRows = false;
            dgvArtes.ReadOnly = true;
            dgvArtes.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvArtes.MultiSelect = false;
            dgvArtes.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvArtes.CellDoubleClick += DgvArtes_CellDoubleClick;

            btnOK = new UiButton { Text = LangText("确定", "OK") };
            btnOK.Click += BtnOK_Click;
            btnCancel = new UiButton { Text = LangText("取消", "キャンセル") };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            UiDialogKit.LayoutPicker(this, txtSearch, dgvArtes, null, btnOK, btnCancel);
            AcceptButton = btnOK;
            CancelButton = btnCancel;

            BuildArteTable("");
            SelectedArteId = -1;
        }

        private string LangText(string cn, string jp)
        {
            // 统一走词典：Dictory/ 下按语言加载，缺失时回退 jp / 中文原文
            return Lang.T(cn, jp);
        }

        private void BuildArteTable(string keyword)
        {
            try
            {
                bool en = LanguageConfig.Current == Language.EN;
                string colName = LangText("名称", "名称");
                var table = new DataTable();
                table.Columns.Add("ID", typeof(int));
                if (en)
                {
                    table.Columns.Add(colName, typeof(string));
                }
                else
                {
                    table.Columns.Add(LangText("日文名", "日本語名"), typeof(string));
                    table.Columns.Add(LangText("中文名", "中国語名"), typeof(string));
                }

                if (_charIndex > 0)
                {
                    var arteIds = ArteDatabase.GetArteIdsForChar(_charIndex);
                    foreach (var arteId in arteIds)
                    {
                        var entry = ArteDatabase.GetById(arteId);
                        string enName = ArteDatabase.GetName(arteId);
                        if (string.IsNullOrEmpty(keyword) ||
                            entry.jp.ToLowerInvariant().Contains(keyword.ToLowerInvariant()) ||
                            entry.cn.ToLowerInvariant().Contains(keyword.ToLowerInvariant()) ||
                            (enName != null && enName.ToLowerInvariant().Contains(keyword.ToLowerInvariant())))
                        {
                            if (en) table.Rows.Add(arteId, enName);
                            else table.Rows.Add(arteId, entry.jp, entry.cn);
                        }
                    }
                }
                else
                {
                    var artes = string.IsNullOrEmpty(keyword) ? ArteDatabase.GetAll() : ArteDatabase.Search(keyword);
                    if (artes != null)
                    {
                        foreach (var a in artes)
                        {
                            if (en) table.Rows.Add(a.id, ArteDatabase.GetName(a.id));
                            else table.Rows.Add(a.id, a.jp, a.cn);
                        }
                    }
                }

                dgvArtes.DataSource = table;
                if (dgvArtes.Columns.Count > 0)
                {
                    dgvArtes.Columns["ID"].Width = 50;
                    string colJp = LangText("日文名", "日本語名");
                    string colCn = LangText("中文名", "中国語名");
                    if (dgvArtes.Columns.Contains(colName))
                        dgvArtes.Columns[colName].Width = 400;
                    if (dgvArtes.Columns.Contains(colJp))
                        dgvArtes.Columns[colJp].Width = 200;
                    if (dgvArtes.Columns.Contains(colCn))
                        dgvArtes.Columns[colCn].Width = 200;
                }
            }
            catch { }
        }

        private void TxtSearch_TextChanged(object sender, EventArgs e)
        {
            BuildArteTable(txtSearch.Text);
        }

        private void DgvArtes_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex >= 0) SelectRow(e.RowIndex);
        }

        private void BtnOK_Click(object sender, EventArgs e)
        {
            if (dgvArtes.SelectedRows.Count > 0) SelectRow(dgvArtes.SelectedRows[0].Index);
        }

        private void SelectRow(int rowIndex)
        {
            try
            {
                var row = dgvArtes.Rows[rowIndex];
                if (row.Cells["ID"].Value != null)
                {
                    SelectedArteId = (int)row.Cells["ID"].Value;
                    DialogResult = DialogResult.OK;
                    Close();
                }
            }
            catch { }
        }
    }
}
