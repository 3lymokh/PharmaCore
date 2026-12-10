
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Data;

namespace PharmaCore
{
    public partial class  MedicinesForm : Form
    {
        private readonly BindingSource rows = new BindingSource();
        private readonly CheckBox low = new CheckBox
        {
            Text = "Low stock only",
            AutoSize = true
        };
        public MedicinesForm()
        {
            InitializeComponent();
            PageLayout.StretchColumns(dgvMedicines);
            Controls.Add(low);
            PageLayout.Attach(this, page =>
            {
                page.Heading(label1, label2);
                page.Row(txtSearchMedicine, btnSearchMedicine, low);
                page.Row(btnAddMedicine, btnEditMedicine, btnDeleteMedicine);
                page.Fill(dgvMedicines);
            });
            low.CheckedChanged += (s, e) => LoadMedicineData();
            txtSearchMedicine.MaxLength = 100;
            dgvMedicines.DataSource = rows;
            Disposed += (s, e) => rows.Dispose();
            dgvMedicines.ReadOnly = true;
            dgvMedicines.AllowUserToAddRows = false;
            dgvMedicines.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMedicines.MultiSelect = false;
            dgvMedicines.CellFormatting += dgvMedicines_CellFormatting;
            LoadMedicineData();
        }

        private void LoadMedicineData()
        {
            PharmacyClient.Run(() => {
                rows.DataSource = PharmacyClient.Service.Medicines(txtSearchMedicine.Text.Trim(),
                    low.Checked);
                ApplyGridStyle();
                dgvMedicines.Columns["SupplierId"].Visible = false;
                dgvMedicines.Columns["Version"].Visible = false;
            });
        }

        private void ApplyGridStyle()
        {
            dgvMedicines.BackgroundColor = Color.White;
            dgvMedicines.BorderStyle = BorderStyle.None;
            dgvMedicines.RowHeadersVisible = false;
            dgvMedicines.EnableHeadersVisualStyles = false;
            dgvMedicines.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(31, 41, 55);
            dgvMedicines.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dgvMedicines.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            dgvMedicines.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 251);

            if (dgvMedicines.Columns.Contains("Id"))
            {
                dgvMedicines.Columns["Id"].Visible = true;
                dgvMedicines.Columns["Id"].HeaderText = "Medicine ID";
            }
            if (dgvMedicines.Columns.Contains("BatchNumber"))
                dgvMedicines.Columns["BatchNumber"].HeaderText = "Batch Number";
            if (dgvMedicines.Columns.Contains("UnitPrice"))
            {
                dgvMedicines.Columns["UnitPrice"].HeaderText = "Unit Price";
                dgvMedicines.Columns["UnitPrice"].DefaultCellStyle.Format = "N2";
            }
            if (dgvMedicines.Columns.Contains("ProductionDate"))
            {
                dgvMedicines.Columns["ProductionDate"].HeaderText = "Production Date";
                dgvMedicines.Columns["ProductionDate"].DefaultCellStyle.Format = "yyyy-MM-dd";
            }
            if (dgvMedicines.Columns.Contains("ExpiryDate"))
            {
                dgvMedicines.Columns["ExpiryDate"].HeaderText = "Expiry Date";
                dgvMedicines.Columns["ExpiryDate"].DefaultCellStyle.Format = "yyyy-MM-dd";
            }
        }

        private void dgvMedicines_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvMedicines.Columns[e.ColumnIndex].Name != "Status") return;

            string status = Convert.ToString(e.Value);
            if (status == "In Stock")
                e.CellStyle.ForeColor = Color.FromArgb(22, 128, 61);
            else if (status == "Expiring Soon")
                e.CellStyle.ForeColor = Color.FromArgb(180, 83, 9);
            else
                e.CellStyle.ForeColor = Color.FromArgb(185, 28, 28);
        }

        private DataRowView SelectedMedicine()
        {
            return dgvMedicines.CurrentRow?.DataBoundItem as DataRowView;
        }

        private void btnSearchMedicine_Click(object sender, EventArgs e) { LoadMedicineData(); }
        private void txtSearchMedicine_TextChanged(object sender, EventArgs e) { LoadMedicineData(); }

        private void btnAddMedicine_Click(object sender, EventArgs e)
        {
            using (AddMedicineForm form = new AddMedicineForm())
                if (form.ShowDialog() == DialogResult.OK) LoadMedicineData();
        }

        private void btnEditMedicine_Click(object sender, EventArgs e)
        {
            DataRowView medicine = SelectedMedicine();
            if (medicine == null)
            {
                MessageBox.Show("Select a medicine first.");
                return;
            }
            using (AddMedicineForm form = new AddMedicineForm(medicine))
                if (form.ShowDialog() == DialogResult.OK) LoadMedicineData();
        }

        private void btnDeleteMedicine_Click(object sender, EventArgs e)
        {
            DataRowView medicine = SelectedMedicine();
            if (medicine == null)
            {
                MessageBox.Show("Select a medicine first.");
                return;
            }
            DialogResult answer = MessageBox.Show("Delete " + medicine["Name"] + "?", "Confirm delete",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes)
            {
                PharmacyClient.Run(() => PharmacyClient.Service.DeleteMedicine((int)medicine["Id"], (byte[])medicine["Version"]));
                LoadMedicineData();
            }
        }

        private void dgvMedicines_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
        }

        private void lbladmin_Click(object sender, EventArgs e)
        {

        }
    }
}
