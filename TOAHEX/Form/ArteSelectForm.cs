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
        private int _currentId = 0;

        public ArteSelectForm()
        {
            _charIndex = -1;
            InitUi();
        }

        public ArteSelectForm(int charIndex, int currentId = 0)
        {
            _charIndex = charIndex;
            _currentId = currentId;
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

                string kw = (keyword ?? "").Trim();
                bool keywordEmpty = kw.Length == 0;
                if (_charIndex > 0)
                {
                    var arteIds = ArteDatabase.GetArteIdsForChar(_charIndex);
                    foreach (var arteId in arteIds)
                    {
                        var entry = ArteDatabase.GetById(arteId);
                        string enName = ArteDatabase.GetName(arteId);
                        if (keywordEmpty ||
                            entry.jp.ToLowerInvariant().Contains(kw.ToLowerInvariant()) ||
                            entry.cn.ToLowerInvariant().Contains(kw.ToLowerInvariant()) ||
                            (enName != null && enName.ToLowerInvariant().Contains(kw.ToLowerInvariant())))
                        {
                            if (en) table.Rows.Add(arteId, enName);
                            else table.Rows.Add(arteId, entry.jp, entry.cn);
                        }
                    }
                }
                else
                {
                    var artes = keywordEmpty ? ArteDatabase.GetAll() : ArteDatabase.Search(kw);
                    if (artes != null)
                    {
                        foreach (var a in artes)
                        {
                            if (en) table.Rows.Add(a.id, ArteDatabase.GetName(a.id));
                            else table.Rows.Add(a.id, a.jp, a.cn);
                        }
                    }
                }

                // 末尾追加「(空)」= ID 0，可清空快捷槽
                string noneText = LangText("(空)", "(空)");
                if (en) table.Rows.Add(0, noneText);
                else table.Rows.Add(0, noneText, noneText);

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
                // 预选：无搜索词时选当前快捷术技（找不到退首选），有关键字时选第一条匹配（跳过"(空)"）
                SelectBestRow(keywordEmpty);
            }
            catch { }
        }

        private void SelectBestRow(bool preferCurrent)
        {
            try
            {
                if (dgvArtes.Rows.Count == 0) return;
                int pick = -1;
                if (preferCurrent)
                {
                    for (int i = 0; i < dgvArtes.Rows.Count; i++)
                    {
                        if (Convert.ToInt32(dgvArtes.Rows[i].Cells["ID"].Value) == _currentId) { pick = i; break; }
                    }
                }
                if (pick < 0)
                {
                    for (int i = 0; i < dgvArtes.Rows.Count; i++)
                    {
                        if (Convert.ToInt32(dgvArtes.Rows[i].Cells["ID"].Value) != 0) { pick = i; break; }
                    }
                }
                if (pick < 0) pick = 0;
                dgvArtes.ClearSelection();
                dgvArtes.Rows[pick].Selected = true;
                dgvArtes.CurrentCell = dgvArtes.Rows[pick].Cells["ID"];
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
