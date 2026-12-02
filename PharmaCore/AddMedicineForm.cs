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
            editingMedicine = row;
            txtMedicineName.MaxLength = 100;
            txtBatchNumber.MaxLength = 40;
            cmbCategory.MaxLength = 50;
            cmbCategory.Items.AddRange(new[] {
                "Analgesics", "Antibiotics", "Vitamins", "General" });
            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSupplier.DisplayMember = "DisplayName";
            cmbSupplier.ValueMember = "Id";
            Db.Run(() => {
                cmbSupplier.DataSource = Db.Table(
                    @"SELECT ID, COALESCE(Company, Name) AS DisplayName
                      FROM dbo.Suppliers ORDER BY DisplayName,Id");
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
            bool saved = Db.Run(() => Stock.Save(editingMedicine, name,
                category, batch, (int)cmbSupplier.SelectedValue,
                (int)nudQuantity.Value, nudUnitPrice.Value,
                dtpProductionDate.Value, dtpExpiryDate.Value));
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