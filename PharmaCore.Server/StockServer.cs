using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using PharmaCore.Protocol;

namespace PharmaCore.Server
{
    internal sealed class StockServer
    {
        private sealed class Session
        {
            internal readonly Guid Id = Guid.NewGuid();
            internal readonly TcpClient Client;
            internal readonly string Address;
            internal readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
            internal readonly TaskCompletionSource<bool> Done =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            internal Session(TcpClient client)
            {
                Client = client;
                Address = client.Client.RemoteEndPoint.ToString();
            }
        }

        private readonly object sync = new object();
        private readonly Dictionary<Guid, Session> active =
            new Dictionary<Guid, Session>();
        private readonly CancellationTokenSource stop =
            new CancellationTokenSource();
        private readonly TcpListener listener;
        private readonly string connectionString;
        private readonly AuditLog log;

        internal StockServer(IPAddress address, int port,
            string connectionString, IProgress<string> events)
        {
            this.connectionString = connectionString;
            listener = new TcpListener(address, port);
            try
            {
                listener.Start();
                log = new AuditLog(events);
            }
            catch
            {
                listener.Stop();
                stop.Dispose();
                throw;
            }
            log.Add("Listening " + listener.LocalEndpoint);
        }

        internal string[] ClientNames()
        {
            lock (sync)
                return active.Values.Select(x => x.Address + "  " +
                    x.Id.ToString("N").Substring(0, 8)).ToArray();
        }

        private int stopping;

        internal void RequestStop()
        {
            if (Interlocked.Exchange(ref stopping, 1) != 0) return;
            stop.Cancel();
            listener.Stop();
        }

        internal async Task RunAsync()
        {
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var client = await listener.AcceptTcpClientAsync()
                                               .ConfigureAwait(false);
                    if (stop.IsCancellationRequested)
                    {
                        client.Close();
                        break;
                    }
                    RegisterAndStart(client);
                }
            }
            catch (Exception ex)
            {
                if (!stop.IsCancellationRequested)
                    log.Add("Listener error: " + ex.Message);
            }
            finally
            {
                RequestStop();
                Session[] remaining;
                lock (sync) remaining = active.Values.ToArray();
                foreach (var s in remaining) s.Client.Close();
                await Task.WhenAll(remaining.Select(s => s.Done.Task))
                          .ConfigureAwait(false);
                log.Add("Server stopped");
                await log.FinishAsync().ConfigureAwait(false);
            }
        }

        internal void Release() { stop.Dispose(); }

        // Sends one message to every connected client at the same time.
        // Returns how many clients received it.
        internal async Task<int> BroadcastAsync(string text)
        {
            string message = "MSG|" + text;
            Session[] targets;
            lock (sync) targets = active.Values.ToArray();
            if (targets.Length == 0)
            {
                log.Add("Broadcast skipped, no clients connected");
                return 0;
            }

            using (var limit = CancellationTokenSource
                       .CreateLinkedTokenSource(stop.Token))
            {
                limit.CancelAfter(3000);
                bool[] results = await Task.WhenAll(
                    targets.Select(t => SendToAsync(t, message, limit.Token)))
                    .ConfigureAwait(false);
                int sent = results.Count(r => r);
                log.Add("Broadcast sent to " + sent + " of " +
                        targets.Length + " client(s): " + text);
                return sent;
            }
        }

        private async Task<bool> SendToAsync(Session s, string message,
            CancellationToken token)
        {
            try
            {
                var stream = s.Client.GetStream();
                await Wire.SendAsync(stream, s.Gate, message, token)
                          .ConfigureAwait(false);
                return true;
            }
            catch (Exception ex)
            {
                log.Add("Broadcast failed for " + s.Address + ": " +
                        ex.Message);
                return false;
            }
        }

        private void RegisterAndStart(TcpClient client)
        {
            Session s;
            try { s = new Session(client); }
            catch (SocketException ex)
            {
                client.Close();
                log.Add("Connection lost during accept: " + ex.Message);
                return;
            }
            lock (sync) active.Add(s.Id, s);
            log.Add("Connected " + s.Address);
            _ = HandleAsync(s);
        }

        private async Task HandleAsync(Session s)
        {
            var token = stop.Token;
            try
            {
                using (var stream = s.Client.GetStream())
                {
                    while (!token.IsCancellationRequested)
                    {
                        string msg = await Wire.ReceiveAsync(stream, token)
                                               .ConfigureAwait(false);
                        if (msg == null) break;
                        log.Add("Received " + s.Address + " " + msg);
                        string reply;
                        try
                        {
                            reply = await StockQuery.ReplyAsync(
                                connectionString, msg, token)
                                .ConfigureAwait(false);
                        }
                        catch (SqlException ex) when (!token.IsCancellationRequested)
                        {
                            log.Add("Database error: " + ex.Message);
                            reply = "ERR|DB";
                        }
                        await Wire.SendAsync(stream, s.Gate, reply, token)
                                  .ConfigureAwait(false);
                        log.Add("Sent " + s.Address + " " + reply);
                    }
                }
            }

            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                    log.Add("Connection error " + s.Address + ": " +
                            ex.Message);
            }
            finally
            {
                s.Client.Close();
                s.Gate.Dispose();
                lock (sync)
                {
                    active.Remove(s.Id);
                    log.Add("Disconnected " + s.Address);
                    s.Done.TrySetResult(true);
                }
            }
        }
    }
}
