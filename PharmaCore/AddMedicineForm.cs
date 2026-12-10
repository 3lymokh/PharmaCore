using System;
using System.Linq;
using System.Windows.Forms;
using System.Data;

namespace PharmaCore
{
    public partial class AddMedicineForm : Form
    {
        private readonly DataRowView editingMedicine;
        public AddMedicineForm() : this(null) { }
        public AddMedicineForm(DataRowView row)
        {
            InitializeComponent();
            PageLayout.FitWindow(this, 760, 540, 320, 300);
            PageLayout.Attach(this, page =>
            {
                page.Fields(2, lblmedciine, txtMedicineName, lblCategory, cmbCategory,
                    lblBatch, txtBatchNumber, lblQuantity, nudQuantity, lblUnit, nudUnitPrice,
                    lblProduction, dtpProductionDate, lblExpiry, dtpExpiryDate, lblSupplier, cmbSupplier);
                page.Row(btnSave, btnCancel);
            }, maxWidth: 760);
            editingMedicine = row;
            txtMedicineName.MaxLength = 100;
            txtBatchNumber.MaxLength = 40;
            cmbCategory.MaxLength = 50;
            cmbCategory.Items.AddRange(new[] {
                "Analgesics", "Antibiotics", "Vitamins", "General" });
            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSupplier.DisplayMember = "DisplayName";
            cmbSupplier.ValueMember = "Id";
            PharmacyClient.Run(() => {
                cmbSupplier.DataSource = PharmacyClient.Service.SupplierChoices();
            });
            if (row != null) LoadExistingMedicine();
        }

        private void LoadExistingMedicine()
        {
            var r = editingMedicine;
            txtMedicineName.Text = (string)r["Name"];
            cmbCategory.Text = (string)r["Category"];
            txtBatchNumber.Text = (string)r["BatchNumber"];
            nudQuantity.Value = (int)r["Quantity"];
            nudUnitPrice.Value = (decimal)r["UnitPrice"];
            dtpProductionDate.Value = (DateTime)r["ProductionDate"];
            dtpExpiryDate.Value = (DateTime)r["ExpiryDate"];
            cmbSupplier.SelectedValue = r["SupplierId"];
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            string name = txtMedicineName.Text.Trim();
            string batch = txtBatchNumber.Text.Trim();
            string category = cmbCategory.Text.Trim();
            if (name.Length == 0 || batch.Length == 0 ||
                category.Length == 0 || !(cmbSupplier.SelectedValue is int))
            {
                MessageBox.Show("Enter name, batch, category and supplier.");
                return;
            }
            if (nudUnitPrice.Value <= 0 ||
                dtpExpiryDate.Value.Date < dtpProductionDate.Value.Date)
            {
                MessageBox.Show("Check the price and the production/expiry dates.");
                return;
            }
            bool saved = PharmacyClient.Run(() => PharmacyClient.Service.SaveMedicine(new Protocol.MedicineEdit
            {
                Id = editingMedicine == null ? (int?)null : (int)editingMedicine["Id"],
                Version = editingMedicine == null ? null : (byte[])editingMedicine["Version"],
                Name = name, Category = category, Batch = batch, Supplier = (int)cmbSupplier.SelectedValue,
                Quantity = (int)nudQuantity.Value, Price = nudUnitPrice.Value,
                Produced = dtpProductionDate.Value.Date, Expires = dtpExpiryDate.Value.Date
            }));
            if (saved) { DialogResult = DialogResult.OK; Close(); }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void AddMedicineForm_Load(object sender, EventArgs e)
        {

        }
    }
}
