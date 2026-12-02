
using System;
using System.Data;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class SuppliersForm : Form
    {
        private int? editingId = null;

        public SuppliersForm()
        {
            InitializeComponent();
            PrepareEditor();
            LoadSuppliers();
        }

        private void PrepareEditor()
        {
            dgvSuppliers.ReadOnly = true;
            dgvSuppliers.AllowUserToAddRows = false;
            dgvSuppliers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvSuppliers.MultiSelect = false;

            txtSupplierName.MaxLength = 100;
            txtSupplierPhone.MaxLength = 24;
            txtCompany.MaxLength = 100;

            dgvSuppliers.CellDoubleClick += dgvSuppliers_CellDoubleClick;

            this.KeyPreview = true;
            this.KeyDown += SuppliersForm_KeyDown;
        }

        private void ClearEditor()
        {
            editingId = null;
            txtSupplierName.Clear();
            txtSupplierPhone.Clear();
            txtCompany.Clear();
            btnSaveSupplier.Text = "Save";
            dgvSuppliers.ClearSelection();
        }

        private void LoadSuppliers()
        {
            Db.Run(() =>
            {
                dgvSuppliers.DataSource = Db.Table(
                    "SELECT Id, Name, Phone, Company FROM dbo.Suppliers ORDER BY Id"
                );
            });
        }

        private void btnSaveSupplier_Click(object sender, EventArgs e)
        {
            string name = txtSupplierName.Text.Trim();
            string phone = txtSupplierPhone.Text.Trim();
            string company = txtCompany.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Supplier name is required.");
                txtSupplierName.Focus();
                return;
            }

            if (!string.IsNullOrWhiteSpace(phone) &&
                !Regex.IsMatch(phone, @"^\+?[0-9][0-9 ()-]{5,22}$"))
            {
                MessageBox.Show("Please enter a valid phone number.");
                txtSupplierPhone.Focus();
                return;
            }

            bool success = Db.Run(() =>
            {
                if (editingId.HasValue)
                {
                    Db.Change(
                        "UPDATE dbo.Suppliers SET Name=@name, Phone=@phone, Company=@company WHERE Id=@id",
                        Db.P("@name", SqlDbType.NVarChar, name, 100),
                        Db.P("@phone", SqlDbType.NVarChar,
                            string.IsNullOrWhiteSpace(phone) ? null : phone, 24),
                        Db.P("@company", SqlDbType.NVarChar,
                            string.IsNullOrWhiteSpace(company) ? null : company, 100),
                        Db.P("@id", SqlDbType.Int, editingId.Value)
                    );
                }
                else
                {
                    Db.Change(
                        "INSERT INTO dbo.Suppliers (Name, Phone, Company) VALUES (@name, @phone, @company)",
                        Db.P("@name", SqlDbType.NVarChar, name, 100),
                        Db.P("@phone", SqlDbType.NVarChar,
                            string.IsNullOrWhiteSpace(phone) ? null : phone, 24),
                        Db.P("@company", SqlDbType.NVarChar,
                            string.IsNullOrWhiteSpace(company) ? null : company, 100)
                    );
                }
            });

            if (success)
            {
                MessageBox.Show(
                    editingId.HasValue ? "Supplier updated successfully." :
                    "Supplier added successfully."
                );

                ClearEditor();
                LoadSuppliers();
            }
        }

        private void btnDeleteSupplier_Click(object sender, EventArgs e)
        {
            if (dgvSuppliers.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a supplier first.");
                return;
            }

            int id = Convert.ToInt32(
                dgvSuppliers.SelectedRows[0].Cells["Id"].Value
            );

            DialogResult result = MessageBox.Show(
                "Are you sure you want to delete this supplier?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
                return;

            bool success = Db.Run(() =>
            {
                Db.Change(
                    "DELETE FROM dbo.Suppliers WHERE Id=@id",
                    Db.P("@id", SqlDbType.Int, id)
                );
            });

            if (success)
            {
                ClearEditor();
                LoadSuppliers();
            }
        }

        private void dgvSuppliers_CellDoubleClick(
            object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataGridViewRow row = dgvSuppliers.Rows[e.RowIndex];

            editingId = Convert.ToInt32(row.Cells["Id"].Value);
            txtSupplierName.Text = Convert.ToString(row.Cells["Name"].Value);
            txtSupplierPhone.Text = Convert.ToString(row.Cells["Phone"].Value);
            txtCompany.Text = Convert.ToString(row.Cells["Company"].Value);

            btnSaveSupplier.Text = "Update";
        }

        private void SuppliersForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                ClearEditor();
                e.Handled = true;
            }
        }

        private void txtSupplierName_TextChanged(object sender, EventArgs e)
        {
        }
    }
}
