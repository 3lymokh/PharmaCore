using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class DashboardForm
    {
        private readonly Button btnBranch = new Button();
        private readonly SemaphoreSlim navigation = new SemaphoreSlim(1, 1);
        private bool closing, allowClose;

        private void SetupBranchNavigation()
        {
            btnBranch.Text = "Branch stock";
            btnBranch.AutoSize = true;
            btnBranch.FlatStyle = FlatStyle.Flat;
            btnBranch.FlatAppearance.BorderSize = 0;
            btnBranch.ForeColor = Color.White;
            btnBranch.Font = btnSettings.Font;
            btnBranch.Location = new Point(btnSettings.Left,
                                           btnSettings.Bottom + 18);
            pnlSidebar.Controls.Add(btnBranch);
            btnBranch.Click += async (s, e) =>
                await NavigateAsync(btnBranch, () => new StockClientForm());
            FormClosing += DashboardClosing;
        }

        private async Task ReleaseChildAsync()
        {
            var child = activeChild;
            if (child == null) return;
            child.Enabled = false;
            try
            {
                if (child is IAsyncScreen screen) await screen.StopAsync();
                child.Close();
                child.Dispose();
                activeChild = null;
            }
            catch
            {
                if (!child.IsDisposed) child.Enabled = true;
                throw;
            }
        }

        private async Task NavigateAsync(Button button, Func<Form> create)
        {
            if (closing || !navigation.Wait(0)) return;
            try
            {
                await ReleaseChildAsync();
                if (closing) return;
                if (create == null) ShowOverview();
                else OpenChildForm(create());
                SetActiveButton(button);
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "PharmaCore"); }
            finally { navigation.Release(); }
        }

        private async void DashboardClosing(object sender,
                                           FormClosingEventArgs e)
        {
            if (allowClose) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
            pnlSidebar.Enabled = false;
            try
            {
                await navigation.WaitAsync();
                try { await ReleaseChildAsync(); }
                finally { navigation.Release(); }
                allowClose = true;
                BeginInvoke(new Action(Close));
            }
            catch (Exception ex)
            {
                closing = false;
                pnlSidebar.Enabled = true;
                MessageBox.Show(ex.Message, "PharmaCore");
            }
        }
    }
}
