using System;
using System.Configuration;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PharmaCore.Server
{
    internal sealed class ServerForm : Form
    {
        private readonly TextBox host = new TextBox {
            Text = "127.0.0.1", Width = 125 };
        private readonly NumericUpDown port = new NumericUpDown {
            Minimum = 1, Maximum = 65535, Value = 5050, Width = 75 };
        private readonly Button start = new Button { Text = "Start" };
        private readonly Button stop = new Button { Text = "Stop" };
        private readonly Label status = new Label { AutoSize = true };
        private readonly ListBox clients = new ListBox { Dock = DockStyle.Fill };
        private readonly ListBox history = new ListBox {
            Dock = DockStyle.Fill, HorizontalScrollbar = true };
        private StockServer current;
        private Task lifetime = Task.CompletedTask;
        private bool closing, canClose;

        internal ServerForm()
        {
            Text = "PharmaCore | Stock server";
            ClientSize = new Size(820, 540);
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill };
            row.Controls.AddRange(new Control[] {
                new Label { Text = "Bind address", AutoSize = true },
                host, new Label { Text = "Port", AutoSize = true },
                port, start, stop, status
            });

            var grid = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5,
                Padding = new Padding(8)
            };
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
            grid.Controls.Add(row, 0, 0);
            grid.Controls.Add(new Label { Text = "Connected clients",
                                          AutoSize = true }, 0, 1);
            grid.Controls.Add(clients, 0, 2);
            grid.Controls.Add(new Label { Text = "Server log" }, 0, 3);
            grid.Controls.Add(history, 0, 4);
            Controls.Add(grid);
            SetRunning(false);
            start.Click += async (s, e) => await StartAsync();
            stop.Click += async (s, e) => await StopAsync();
            FormClosing += ClosingAsync;
        }

        private void SetRunning(bool running)
        {
            host.Enabled = port.Enabled = start.Enabled = !running && !closing;
            stop.Enabled = running && !closing;
            status.Text = running ? "Listening" : "Stopped";
        }

        private void Append(string line)
        {
            history.Items.Add(line);
            if (history.Items.Count > 1000) history.Items.RemoveAt(0);
            history.TopIndex = history.Items.Count - 1;
        }

        private async Task StartAsync()
        {
            if (current != null || closing) return;
            IPAddress address;
            if (!IPAddress.TryParse(host.Text.Trim(), out address))
            {
                status.Text = "Enter a local IP address";
                return;
            }
            StockServer owner = null;
            try
            {
                var entry = ConfigurationManager.ConnectionStrings["Pharma"];
                if (entry == null || string.IsNullOrWhiteSpace(entry.ConnectionString))
                    throw new ConfigurationErrorsException("Missing Pharma setting");
                var events = new Progress<string>(line =>
                {
                    if (IsDisposed || Disposing || current != owner ||
                        owner == null) return;
                    Append(line);
                    clients.Items.Clear();
                    clients.Items.AddRange(owner.ClientNames());
                });
                owner = new StockServer(address, (int)port.Value,
                                        entry.ConnectionString, events);
                current = owner;
                SetRunning(true);
                lifetime = owner.RunAsync();
                await lifetime;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                Append("Port " + port.Value + " is already in use on " + address +
                       ". Stop the other listener or choose another port.");
            }
            catch (SocketException ex)
            {
                Append("Cannot listen on " + address + ":" + port.Value + " (" +
                       ex.SocketErrorCode + "): " + ex.Message);
            }
            catch (Exception ex) { Append("Server error: " + ex.Message); }
            finally
            {
                current = null;
                owner?.Release();
                clients.Items.Clear();
                SetRunning(false);
            }
        }

        private async Task StopAsync()
        {
            var owner = current;
            if (owner == null) return;
            stop.Enabled = false;
            status.Text = "Stopping";
            try
            {
                owner.RequestStop();
                await lifetime;
            }
            catch (Exception ex) { Append("Stop error: " + ex.Message); }
        }

        private async void ClosingAsync(object sender, FormClosingEventArgs e)
        {
            if (canClose) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
            start.Enabled = false;
            await StopAsync();
            canClose = true;
            BeginInvoke(new Action(Close));
        }
    }
}
