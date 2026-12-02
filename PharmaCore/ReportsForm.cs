using PharmaCore;
using System;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PharmaCore
{

    public partial class ReportsForm : Form
    {
        public ReportsForm()
        {
            InitializeComponent();

            SetupStatCardsIcons();
            if (!Db.Run(LoadReports))
            {
                lblTotalSalesValue.Text = lblExpiredValue.Text =
                    lblLowStockValue.Text = lblExpiringSoonValue.Text = "—";
                salesChart.Visible = false;
            }
        }
        private void AddStatIconToCard(Control card, StatIconType iconType)
        {
            if (card == null) return;

            foreach (Control c in card.Controls)
            {
                if (c is StatIconBox existing)
                {
                    existing.IconType = iconType;
                    return;
                }
            }

            int iconSize = Math.Max(36, Math.Min(52, card.Height - 36));
            int leftMargin = 14;
            int topMargin = (card.Height - iconSize) / 2;

            var iconBox = new StatIconBox
            {
                IconType = iconType,
                BackColor = card.BackColor,
                Size = new Size(iconSize, iconSize),
                Location = new Point(leftMargin, topMargin),
                Anchor = AnchorStyles.Left
            };

            // زحزح النصوص (Labels) لليمين عشان متدخلش فوق الأيقونة
            int shiftX = iconSize + 12;
            foreach (Control ctrl in card.Controls)
            {
                if (ctrl is Label)
                {
                    ctrl.Left += shiftX;
                }
            }

            card.Controls.Add(iconBox);
            iconBox.BringToFront();
        }
        private void SetupStatCardsIcons()
        {
            AddStatIconToCard(pnlTotalSales, StatIconType.Sales);
            AddStatIconToCard(pnlExpired, StatIconType.Expired);
            AddStatIconToCard(pnlLowStock, StatIconType.LowStock);
            AddStatIconToCard(pnlExpiringSoon, StatIconType.ExpiringSoon);
        }
        private void LoadReports()
        {
            var summary = Stock.Summary();
            DateTime today = (DateTime)summary["Today"];
            var sales = Db.Table(@"SELECT Id AS ID, SaleDate AS [DATE], Total AS TOTAL
                FROM dbo.SaleTotals ORDER BY SaleDate DESC, Id DESC");
            var expiring = Db.Table(@"SELECT Name AS NAME, Quantity AS QUANTITY,
                ExpiryDate AS [EXPIRY DATE],
                CASE WHEN ExpiryDate < @today THEN 'Expired' ELSE 'Expiring Soon' END AS STATUS
                FROM dbo.Medicines WHERE ExpiryDate <= DATEADD(day, 30, @today)
                ORDER BY ExpiryDate, Name, Id", Db.P("@today", SqlDbType.Date, today));

            dgvSales.AutoGenerateColumns = false;
            dgvSales.DataSource = sales;
            colSaleTotal.DefaultCellStyle.Format = "0.00";
            dgvExpiring.AutoGenerateColumns = false;
            dgvExpiring.DataSource = expiring;
            colExpiryDate.DefaultCellStyle.Format = "d";

            lblExpiredValue.Text = summary["Expired"].ToString();
            lblLowStockValue.Text = summary["LowStock"].ToString();
            lblExpiringSoonValue.Text = summary["ExpiringSoon"].ToString();

            DateTime firstDay = today.AddDays(-6);
            decimal total = 0m;
            decimal[] dailyTotals = new decimal[7];
            foreach (DataRow sale in sales.Rows)
            {
                decimal amount = (decimal)sale["TOTAL"];
                total += amount;
                int day = (((DateTime)sale["DATE"]).Date - firstDay).Days;
                if (day >= 0 && day < dailyTotals.Length)
                    dailyTotals[day] += amount;
            }
            lblTotalSalesValue.Text = "$" + total.ToString("0.00");
            var labels = Enumerable.Range(0, dailyTotals.Length)
                .Select(day => firstDay.AddDays(day).ToString("ddd")).ToArray();
            salesChart.SetData(labels, dailyTotals);
        }

        private void lblTotalSalesValue_Click(object sender, EventArgs e)
        {
        }

        private void label4_Click(object sender, EventArgs e)
        {
        }

        private void ReportsForm_Load(object sender, EventArgs e)
        {
        }

    }
}
