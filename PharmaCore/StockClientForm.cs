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
            private int aborted;

            internal void Abort()
            {
                if (Interlocked.Exchange(ref aborted, 1) != 0) return;
                try { Stop.Cancel(); }
                catch (ObjectDisposedException ex)
                { System.Diagnostics.Trace.WriteLine(ex.Message); }
                Task.Run(() =>
                {
                    try { Client.Close(); }
                    catch (Exception ex)
                    { System.Diagnostics.Trace.WriteLine(ex.Message); }
                });
            }
        }

        private Session current;
        private Task lifetime = Task.CompletedTask;
        private bool leaving;
        private static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;
        private readonly TextBox host = new TextBox { Text = "127.0.0.1", Width = 155 };
        private readonly NumericUpDown port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = 5050, Width = 80 };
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

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 88, AutoScroll = true };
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
            disconnect.Enabled = !leaving && (state == "Connected" || state == "Connecting");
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
                Task connecting = s.Client.ConnectAsync(address, p);
                connecting.ContinueWith(t => { var ignored = t.Exception; },
                    TaskContinuationOptions.OnlyOnFaulted);
                Task first = await Task.WhenAny(connecting, Task.Delay(5000));
                if (first != connecting)
                    throw new TimeoutException("Connection timed out");
                await connecting;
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
                }
            }
            catch (OperationCanceledException)
            {
                AddHistory("Connection cancelled");
            }
            catch (TimeoutException ex)
            {
                AddHistory("Connection failed: " + ex.Message);
            }
            catch (SocketException ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Connection failed: " + ex.Message);
            }
            catch (IOException ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Connection lost: " + ex.Message);
            }
            catch (ObjectDisposedException)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Connection closed");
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
                await Task.WhenAny(s.Writing, Task.Delay(2000));
                try { s.Stream?.Dispose(); }
                catch (Exception ex)
                { System.Diagnostics.Trace.WriteLine(ex.Message); }
                if (s.Writing.IsCompleted)
                {
                    s.Gate.Dispose();
                    s.Stop.Dispose();
                }
                if (current == s) current = null;
                Display("Disconnected");
                AddHistory("Disconnected");
            }
        }
        private static string Describe(string reply)
        {
            if (reply.StartsWith("MSG|", StringComparison.Ordinal) && reply.Length > 4)
                return "Server broadcast: " + reply.Substring(4);
            string[] f = reply.Split('|');
            if (reply == "ERR|DB") return "Stock database unavailable";
            if (reply == "ERR|BAD_REQUEST") return "Invalid stock request";
            int id, qty;
            if (f.Length >= 2 && int.TryParse(f[1], NumberStyles.None, Numbers, out id) && id > 0)
            {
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
            query.Enabled = false;
            try
            {
                await Wire.SendAsync(s.Stream, s.Gate, message, s.Stop.Token);
                AddHistory("Sent " + message);
            }
            catch (OperationCanceledException)
            {
                AddHistory("Send cancelled");
                s.Abort();
            }
            catch (IOException ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Send failed: " + ex.Message);
                s.Abort();
            }
            catch (SocketException ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Send failed: " + ex.Message);
                s.Abort();
            }
            catch (Exception ex)
            {
                if (!s.Stop.IsCancellationRequested)
                    AddHistory("Send failed: " + ex.Message);
                s.Abort();
            }
            finally
            {
                query.Enabled = !leaving && !s.Stop.IsCancellationRequested;
            }
        }
        private async Task DisconnectAsync()
        {
            var s = current;
            if (s == null) return;
            Display("Disconnecting");
            s.Abort();
            Task done = lifetime;
            if (await Task.WhenAny(done, Task.Delay(3000)) != done)
            {
                AddHistory("Disconnect timed out, connection abandoned");
                if (current == s) current = null;
                Display("Disconnected");
            }
        }

        public async Task StopAsync()
        {
            leaving = true;
            await DisconnectAsync();
            Display("Disconnected");
        }
    }
}
