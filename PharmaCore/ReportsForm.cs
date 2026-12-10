using System;
using System.Drawing;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class ReportsForm : Form
    {
        public ReportsForm()
        {
            InitializeComponent();
            SetupReportLayout();
            SetupReportTools();
        }

        private void SetupReportLayout()
        {
            Panel[] cards = { pnlTotalSales, pnlExpired, pnlLowStock, pnlExpiringSoon };
            Label[] titles = { lblTotalSalesTitle, label1, label3, label4 };
            Label[] values = { lblTotalSalesValue, lblExpiredValue, lblLowStockValue, lblExpiringSoonValue };
            Panel[] accents = { panel4, panel5, panel6, panel8 };
            StatIconType[] types = { StatIconType.Sales, StatIconType.Expired, StatIconType.LowStock, StatIconType.ExpiringSoon };
            var icons = new StatIconBox[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                cards[i].Controls.Add(accents[i]);
                accents[i].Dock = DockStyle.Top;
                icons[i] = new StatIconBox { IconType = types[i], BackColor = cards[i].BackColor };
                cards[i].Controls.Add(icons[i]);
            }
            lblStatus.AutoEllipsis = true;
            salesChart.MinimumSize = Size.Empty;
            PageLayout.Attach(this, page =>
            {
                page.Heading(lblPageSubtitle, lblPageTitle);
                page.Row(btnRefresh, btnCancel, Bar);
                page.Block(lblStatus);
                page.Tiles(200, 86, cards);
                for (int i = 0; i < cards.Length; i++)
                    PageLayout.StatCard(cards[i], titles[i], values[i], icons[i]);
                page.Tiles(320, 218, salesChart, panel3);
                PageLayout.GridCard(panel3, pnlExpiringCard, dgvExpiring);
                page.Fill(pnlSalesCard, 175);
                PageLayout.GridCard(pnlSalesCard, lblSalesTitle, dgvSales);
            });
        }

        private async void ReportsForm_Load(object sender, EventArgs e)
        {
            await StartReportAsync();
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await StartReportAsync();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            run?.Cancel();
        }
    }
}