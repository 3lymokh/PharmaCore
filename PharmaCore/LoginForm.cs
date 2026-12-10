using System;
using System.Windows.Forms;

namespace PharmaCore
{
    public partial class LoginForm : Form
    {
        public LoginForm()
        {
            InitializeComponent();
            PageLayout.FitWindow(this, 580, 650, 320, 300);
            pnlUsername.Padding = pnlPassword.Padding = new Padding(8, 5, 8, 4);
            txtUsername.Dock = txtPassword.Dock = DockStyle.Fill;
            PageLayout.Attach(this, page =>
            {
                page.Group(pnlLoginCard, card =>
                {
                    card.Block(picLogo, 90);
                    card.Block(lblLogo);
                    card.Block(lblSubtitle);
                    card.Block(lblUsername);
                    card.Block(pnlUsername, 36);
                    card.Block(lblPassword);
                    card.Block(pnlPassword, 36);
                    card.Block(lblError);
                    card.Block(btnSignIn, 40);
                    card.Block(lnkForgotPassword);
                }, 18);
            }, maxWidth: 410, centerVertically: true);
        }

        private void btnSignIn_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            bool authenticated = false;
            lblError.Visible = false;
            if (!PharmacyClient.Run(() => authenticated = PharmacyClient.SignIn(username, password)))
                return;

            if (authenticated)
            {
                Hide();
                try
                {
                    using (var dashboard = new DashboardForm(username))
                        dashboard.ShowDialog();
                }
                finally { PharmacyClient.SignOut(); }
                txtPassword.Clear();
                Show();
                txtPassword.Focus();
                return;
            }

            lblError.Text = "Invalid username or password.";
            lblError.Visible = true;
            txtPassword.Clear();
            txtPassword.Focus();
        }

        private void lnkForgotPassword_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            MessageBox.Show("Contact the project administrator to reset the password.",
                "Password recovery", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
