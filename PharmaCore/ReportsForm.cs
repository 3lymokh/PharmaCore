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
            SetupStatCardsIcons();
            SetupReportTools();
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