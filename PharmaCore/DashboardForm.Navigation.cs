
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class DashboardForm
    {
        private readonly SemaphoreSlim navigationLock = new SemaphoreSlim(1, 1);
        private bool isNavigating;
        private bool allowDashboardClose;

        private async Task ReleaseChildAsync()
        {
            Form oldChild = activeChild;

            if (oldChild == null)
                return;

            IAsyncScreen asyncScreen = oldChild as IAsyncScreen;

            if (asyncScreen != null)
                await asyncScreen.StopAsync();

            activeChild = null;
            pnlChildHost.Controls.Clear();

            oldChild.Close();
            oldChild.Dispose();
        }

        private async Task NavigateAsync(Form nextScreen)
        {
            await navigationLock.WaitAsync();

            try
            {
                isNavigating = true;

                await ReleaseChildAsync();

                activeChild = nextScreen;

                nextScreen.TopLevel = false;
                nextScreen.FormBorderStyle = FormBorderStyle.None;
                nextScreen.Dock = DockStyle.Fill;

                pnlChildHost.Controls.Add(nextScreen);
                pnlChildHost.Tag = nextScreen;

                nextScreen.BringToFront();
                nextScreen.Show();

                pnlOverview.Visible = false;
                pnlChildHost.Visible = true;
            }
            finally
            {
                isNavigating = false;
                navigationLock.Release();
            }
        }

        private async void DashboardForm_FormClosing(
            object sender,
            FormClosingEventArgs e)
        {
            if (allowDashboardClose)
                return;

            e.Cancel = true;

            if (isNavigating)
                return;

            await navigationLock.WaitAsync();

            try
            {
                isNavigating = true;

                await ReleaseChildAsync();

                allowDashboardClose = true;
                Close();
            }
            finally
            {
                isNavigating = false;
                navigationLock.Release();
            }
        }
    }
}
