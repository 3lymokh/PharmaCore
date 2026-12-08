using System.Windows.Forms;

namespace PharmaCore.Server
{
    internal sealed class ServerForm : Form
    {
        public ServerForm()
        {
            Text = "PharmaCore Stock Server";
            Controls.Add(new Label
            {
                Text = "Stock server is offline.",
                Dock = DockStyle.Fill,
                TextAlign = System.Drawing.ContentAlignment.MiddleCenter
            });
        }
    }
}
