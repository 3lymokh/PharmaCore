using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class ReportsForm : IAsyncScreen
    {
        private CancellationTokenSource run;
        private Task loading = Task.CompletedTask;
        private bool leaving;

        private void SetupReportTools()
        {
            lblTotalSalesValue.Text =
                lblExpiredValue.Text =
                lblLowStockValue.Text =
                lblExpiringSoonValue.Text = "-";

            lblStatus.Text = "Ready";
            btnCancel.Enabled = false;
            Bar.Value = 0;
            Bar.Style = ProgressBarStyle.Continuous;
            Disposed += (s, e) => CancelForExit();
        }

        private Task StartReportAsync()
        {
            if (leaving || !loading.IsCompleted) return loading;
            loading = LoadReportAsync();
            return loading;
        }

        private async Task LoadReportAsync()
        {
            using (var source = new CancellationTokenSource())
            {
                run = source;
                try
                {
                    btnRefresh.Enabled = false;
                    btnCancel.Enabled = true;
                    Bar.Value = 0;
                    Bar.Style = ProgressBarStyle.Marquee;
                    lblStatus.Text = "Reading from server";

                    var progress = new Progress<int>(value =>
                    {
                        if (leaving || run != source || source.IsCancellationRequested) return;
                        Bar.Style = ProgressBarStyle.Continuous;
                        Bar.Value = value;
                        lblStatus.Text = "Processing sales " + value + "%";
                    });

                    var data = await ReportService.BuildAsync(progress, source.Token);
                    source.Token.ThrowIfCancellationRequested();

                    ApplyReport(data);
                    Bar.Value = 100;
                    lblStatus.Text = "Completed";
                }
                catch (OperationCanceledException) when (source.IsCancellationRequested)
                {
                    if (!leaving) lblStatus.Text = "Cancelled";
                }
                catch (Exception ex)
                {
                    if (!leaving) lblStatus.Text = "Failed: " + ex.Message;
                }
                finally
                {
                    run = null;
                    if (!leaving)
                    {
                        Bar.Style = ProgressBarStyle.Continuous;
                        btnCancel.Enabled = false;
                        btnRefresh.Enabled = true;
                    }
                }
            }
        }

        private void ApplyReport(ReportData data)
        {
            dgvSales.AutoGenerateColumns = false;
            dgvExpiring.AutoGenerateColumns = false;

            dgvSales.DataSource = data.Sales;
            dgvExpiring.DataSource = data.Expiring;

            colSaleTotal.DefaultCellStyle.Format = "0.00";
            colExpiryDate.DefaultCellStyle.Format = "d";

            lblExpiredValue.Text = data.Expired.ToString();
            lblLowStockValue.Text = data.LowStock.ToString();
            lblExpiringSoonValue.Text = data.ExpiringSoon.ToString();
            lblTotalSalesValue.Text = "$" + data.Total.ToString("0.00");

            salesChart.SetData(data.Labels, data.Daily);
        }

        private void CancelForExit()
        {
            leaving = true;
            run?.Cancel();
        }

        public Task StopAsync()
        {
            CancelForExit();
            return loading;
        }
    }
}
