using System;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class ReportsForm : Form
    {
        public ReportsForm()
        {
            InitializeComponent();
            SetupReportTools();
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