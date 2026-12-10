
using System;
using System.Data;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class CustomersForm : Form
    {
        private int? editingId = null;

        public CustomersForm()
        {
            InitializeComponent();
            lblPhone.Visible = false;
            PageLayout.StretchColumns(dgvCustomers);
            PageLayout.Attach(this, page =>
            {
                page.Heading(lblSubtitle, lblTitle);
                page.Group(cardPanel, editor =>
                {
                    editor.Fields(2, lblName, txtCustomerName, label1, txtPhone);
                    editor.Row(btnSaveCustomer, btnDeleteCustomer);
                    editor.Fill(dgvCustomers);
                });
            });
            PrepareEditor();
            LoadCustomers();
        }

        private void PrepareEditor()
        {
            dgvCustomers.ReadOnly = true;
            dgvCustomers.AllowUserToAddRows = false;
            dgvCustomers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvCustomers.MultiSelect = false;

            txtCustomerName.MaxLength = 100;
            txtPhone.MaxLength = 24;

            dgvCustomers.CellDoubleClick += dgvCustomers_CellDoubleClick;

            this.KeyPreview = true;
            this.KeyDown += CustomersForm_KeyDown;
        }

        private void ClearEditor()
        {
            editingId = null;
            txtCustomerName.Clear();
            txtPhone.Clear();
            btnSaveCustomer.Text = "Save";
            dgvCustomers.ClearSelection();
        }

        private void LoadCustomers()
        {
            PharmacyClient.Run(() =>
            {
                dgvCustomers.DataSource = PharmacyClient.Service.Customers();
            });
        }

        private void btnSaveCustomer_Click(object sender, EventArgs e)
        {
            string name = txtCustomerName.Text.Trim();
            string phone = txtPhone.Text.Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Customer name is required.");
                txtCustomerName.Focus();
                return;
            }

            if (!string.IsNullOrWhiteSpace(phone) &&
                !Regex.IsMatch(phone, @"^\+?[0-9][0-9 ()-]{5,22}$"))
            {
                MessageBox.Show("Please enter a valid phone number.");
                txtPhone.Focus();
                return;
            }

            bool success = PharmacyClient.Run(() => PharmacyClient.Service.SaveCustomer(
                editingId, name, string.IsNullOrWhiteSpace(phone) ? null : phone));

            if (success)
            {
                MessageBox.Show(
                    editingId.HasValue ? "Customer updated successfully." :
                    "Customer added successfully."
                );

                ClearEditor();
                LoadCustomers();
            }
        }

        private void btnDeleteCustomer_Click(object sender, EventArgs e)
        {
            if (dgvCustomers.SelectedRows.Count == 0)
            {
                MessageBox.Show("Please select a customer first.");
                return;
            }

            int id = Convert.ToInt32(
                dgvCustomers.SelectedRows[0].Cells["Id"].Value
            );

            DialogResult result = MessageBox.Show(
                "Are you sure you want to delete this customer?",
                "Confirm Delete",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
                return;

            bool success = PharmacyClient.Run(() => PharmacyClient.Service.DeleteCustomer(id));

            if (success)
            {
                ClearEditor();
                LoadCustomers();
            }
        }

        private void dgvCustomers_CellDoubleClick(
            object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            DataGridViewRow row = dgvCustomers.Rows[e.RowIndex];

            editingId = Convert.ToInt32(row.Cells["Id"].Value);
            txtCustomerName.Text = Convert.ToString(row.Cells["Name"].Value);
            txtPhone.Text = Convert.ToString(row.Cells["Phone"].Value);

            btnSaveCustomer.Text = "Update";
        }

        private void CustomersForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                ClearEditor();
                e.Handled = true;
            }
        }

        private void CustomersForm_Load_1(object sender, EventArgs e)
        {
        }

        private void txtCustomerName_TextChanged(object sender, EventArgs e)
        {
        }

        private void txtPhone_MaskInputRejected(
            object sender, MaskInputRejectedEventArgs e)
        {
        }

        private void cardPanel_Paint(object sender, PaintEventArgs e)
        {
        }

        private void dataGridView1_CellContentClick(
            object sender, DataGridViewCellEventArgs e)
        {
        }
    }
}
