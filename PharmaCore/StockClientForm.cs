using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using PharmaCore.Protocol;

namespace PharmaCore
{
    internal sealed class StockClientForm : Form, IAsyncScreen
    {
        private sealed class Session
        {
            internal readonly TcpClient Client = new TcpClient();
            internal readonly CancellationTokenSource Stop = new CancellationTokenSource();
            internal readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
            internal NetworkStream Stream;
            internal Task Writing = Task.CompletedTask;

            internal void Abort()
            {
                if (!Stop.IsCancellationRequested) Stop.Cancel();
                Client.Close();
            }
        }

        private Session current;
        private Task lifetime = Task.CompletedTask;
        private bool leaving;
        private static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;
        private readonly TextBox host = new TextBox { Text = PharmacyClient.Host, Width = 155 };
        private readonly NumericUpDown port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = PharmacyClient.Port("StockPort", 5050), Width = 80 };
        private readonly TextBox medicine = new TextBox { Width = 90 };
        private readonly Button connect = new Button { Text = "Connect" };
        private readonly Button disconnect = new Button { Text = "Disconnect", AutoSize = true };
        private readonly Button query = new Button { Text = "Get stock" };
        private readonly Label status = new Label { AutoSize = true };
        private readonly ListBox history = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true };

        internal StockClientForm()
        {
            Text = "Branch stock";
            ClientSize = new Size(760, 430);

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            top.Controls.AddRange(new Control[]
            {
                new Label { Text = "Server", AutoSize = true }, host,
                new Label { Text = "Port", AutoSize = true }, port,
                connect, disconnect,
                new Label { Text = "Medicine ID", AutoSize = true }, medicine,
                query, status
            });

            Controls.Add(history);
            Controls.Add(top);

            connect.Click += async (s, e) => await BeginConnectAsync();
            disconnect.Click += async (s, e) => await DisconnectAsync();
            query.Click += async (s, e) => await BeginSendAsync();

            Display("Disconnected");
        }
        private void Display(string state)
        {
            status.Text = state;
            host.Enabled = port.Enabled = connect.Enabled = state == "Disconnected" && !leaving;
            disconnect.Enabled = !leaving && (state == "Connected" || state == "Connecting" || state == "Awaiting approval");
            medicine.Enabled = query.Enabled = !leaving && state == "Connected";
        }

        private void AddHistory(string text)
        {
            history.Items.Add(DateTime.Now.ToString("HH:mm:ss") + " " + text);
            if (history.Items.Count > 1000) history.Items.RemoveAt(0);
            history.TopIndex = history.Items.Count - 1;
        }

        private Task BeginConnectAsync()
        {
            if (current != null || leaving) return lifetime;
            string address = host.Text.Trim();
            if (address.Length == 0)
            {
                AddHistory("Enter server address");
                host.Focus();
                return Task.CompletedTask;
            }
            var session = new Session();
            current = session;
            Display("Connecting");
            lifetime = RunSessionAsync(session, address, (int)port.Value);
            return lifetime;
        }
        private async Task RunSessionAsync(Session s, string address, int p)
        {
            try
            {
                await s.Client.ConnectAsync(address, p);
                s.Stop.Token.ThrowIfCancellationRequested();
                s.Stream = s.Client.GetStream();
                Display("Connected");
                AddHistory("Connected " + address + ":" + p);

                while (!s.Stop.IsCancellationRequested)
                {
                    string reply = await Wire.ReceiveAsync(s.Stream, s.Stop.Token);
                    if (reply == null)
                    {
                        AddHistory("Server closed the connection");
                        break;
                    }
                    AddHistory(Describe(reply));
                    if (!s.Stop.IsCancellationRequested && !reply.StartsWith(Wire.NoticePrefix, StringComparison.Ordinal)
                        && reply != "ERR|BUSY") Display("Connected");
                }
            }
            catch (OperationCanceledException) when (s.Stop.IsCancellationRequested)
            {
                AddHistory("Connection cancelled");
            }
            catch (SocketException ex) when (!s.Stop.IsCancellationRequested)
            {
                AddHistory("Connection to " + address + ":" + p + " failed (" +
                    ex.SocketErrorCode + "): " + ex.Message);
            }
            catch (IOException ex) when (!s.Stop.IsCancellationRequested)
            {
                AddHistory("Failed to read the server response: " + ex.GetBaseException().Message);
            }
            catch (Exception ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Network error: " + ex.Message);
            }
            finally
            {
                Display("Disconnecting");
                s.Abort();
                await s.Writing;
                s.Stream?.Dispose();
                s.Gate.Dispose();
                s.Stop.Dispose();
                current = null;
                Display("Disconnected");
                AddHistory("Disconnected");
            }
        }
        private static string Describe(string reply)
        {
            if (reply.StartsWith(Wire.NoticePrefix, StringComparison.Ordinal))
                return "Stock announcement: " + reply.Substring(Wire.NoticePrefix.Length);
            string[] f = reply.Split('|');
            if (reply == "ERR|DB") return "Stock database unavailable";
            if (reply == "ERR|BAD_REQUEST") return "Invalid stock request";
            if (reply == "ERR|BUSY") return "A stock request is already pending";
            int id, qty;
            if (f.Length >= 2 && int.TryParse(f[1], NumberStyles.None, Numbers, out id) && id > 0)
            {
                if (f.Length == 2 && f[0] == "REJECTED")
                    return "Server rejected the stock request for medicine " + id;
                if (f.Length == 2 && f[0] == "MISSING")
                    return "Medicine " + id + " was not found";
                if (f.Length == 3 && f[0] == "QTY" && int.TryParse(f[2], NumberStyles.None, Numbers, out qty))
                    return "Medicine " + id + " | Quantity " + qty;
            }
            throw new InvalidDataException("Unexpected server response");
        }
        private Task BeginSendAsync()
        {
            var s = current;
            if (s == null || s.Stream == null || s.Stop.IsCancellationRequested ||
                !s.Writing.IsCompleted || leaving) return Task.CompletedTask;

            int id;
            if (!int.TryParse(medicine.Text.Trim(), NumberStyles.None, Numbers, out id) || id < 1)
            {
                AddHistory("Enter a positive medicine ID");
                medicine.Focus();
                return Task.CompletedTask;
            }

            s.Writing = SendAsync(s, "STOCK|" + id.ToString(Numbers));
            return s.Writing;
        }

        private async Task SendAsync(Session s, string message)
        {
            Display("Awaiting approval");
            try
            {
                await Wire.SendAsync(s.Stream, s.Gate, message, s.Stop.Token);
                AddHistory("Requested medicine " + message.Substring(6) + " for server review");
            }
            catch (IOException ex)
            {
                AbortSend(s, "Could not write request: " + ex.GetBaseException().Message);
            }
            catch (Exception ex)
            {
                AbortSend(s, "Send failed: " + ex.Message);
            }
        }
        private void AbortSend(Session s, string message)
        {
            if (!s.Stop.IsCancellationRequested) AddHistory(message);
            s.Abort();
        }

        private async Task DisconnectAsync()
        {
            var s = current;
            if (s == null) return;
            Display("Disconnecting");
            s.Abort();
            await lifetime;
        }

        public async Task StopAsync()
        {
            leaving = true;
            await DisconnectAsync();
            Display("Disconnected");
        }
    }
}
