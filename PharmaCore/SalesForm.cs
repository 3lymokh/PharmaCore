using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class SalesForm : Form
    {
        private readonly List<CartRow> cart = new List<CartRow>();

        private class CartRow
        {
            public int MedicineId { get; set; }
            public string MedicineName { get; set; }
            public int Quantity { get; set; }
            public decimal UnitPrice { get; set; }
            public decimal LineTotal { get { return Quantity * UnitPrice; } }
        }

        public SalesForm()
        {
            InitializeComponent();
            PageLayout.StretchColumns(dgvCart);
            var arrange = PageLayout.Attach(this, page =>
            {
                page.Heading(lblPharmacyManagementSales, lblSales);
                page.Fields(2, lblMedicine, cmbMedicines, lblQuantity, nudQty);
                page.Row(btnAddToCart, btnRemoveFromCart);
                page.Fill(dgvCart, 140, 56);
                page.Row(lblWordTotal, lblTotal, btnCheckout);
            });
            lblTotal.TextChanged += (s, e) => arrange();
            nudQty.Minimum = 1;
            nudQty.Maximum = 9999;
            dgvCart.ReadOnly = true;
            dgvCart.AllowUserToAddRows = false;
            dgvCart.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            LoadMedicines();
            RefreshCart();
        }

        private void LoadMedicines()
        {
            cmbMedicines.DataSource = null;
            cmbMedicines.DisplayMember = "Name";
            cmbMedicines.ValueMember = "Id";
            PharmacyClient.Run(() => { cmbMedicines.DataSource = PharmacyClient.Service.Sellable(); });
        }

        private void RefreshCart()
        {
            dgvCart.DataSource = null;
            dgvCart.DataSource = cart.ToList();
            lblTotal.Text = cart.Sum(r => r.LineTotal).ToString("C");
        }

        private void btnAddToCart_Click(object sender, EventArgs e)
        {
            Medicine medicine = cmbMedicines.SelectedItem as Medicine;
            int quantity = Decimal.ToInt32(nudQty.Value);

            if (medicine == null)
            {
                MessageBox.Show("No medicines are available for sale.");
                return;
            }

            CartRow existing = cart.FirstOrDefault(r => r.MedicineId == medicine.Id);
            int alreadyInCart = existing == null ? 0 : existing.Quantity;

            if (quantity + alreadyInCart > medicine.Quantity)
            {
                MessageBox.Show("Requested quantity exceeds available stock.");
                return;
            }

            if (existing == null)
                cart.Add(new CartRow
                {
                    MedicineId = medicine.Id,
                    MedicineName = medicine.Name,
                    Quantity = quantity,
                    UnitPrice = medicine.UnitPrice
                });
            else
                existing.Quantity += quantity;

            RefreshCart();
        }

        private void btnRemoveFromCart_Click(object sender, EventArgs e)
        {
            if (dgvCart.CurrentRow == null) return;
            CartRow row = dgvCart.CurrentRow.DataBoundItem as CartRow;
            if (row != null) cart.Remove(row);
            RefreshCart();
        }

        private void btnCheckout_Click(object sender, EventArgs e)
        {
            if (cart.Count == 0) { MessageBox.Show("The cart is empty."); return; }
            var items = cart.Select(r => new SaleItem
            {
                MedicineId = r.MedicineId,
                Quantity = r.Quantity,
                UnitPrice = r.UnitPrice
            }).ToList();
            int id = 0;
            if (PharmacyClient.Run(() => { id = PharmacyClient.Service.Checkout(items); }))
            {
                MessageBox.Show("Sale #" + id + " saved. Total: "
                    + cart.Sum(r => r.LineTotal).ToString("C"));
                cart.Clear();
                RefreshCart();
                LoadMedicines();
            }
        }
        private void SalesForm_Load(object sender, EventArgs e)
        {
        }

        private void lbl_Click(object sender, EventArgs e)
        {

        }
    }
}
