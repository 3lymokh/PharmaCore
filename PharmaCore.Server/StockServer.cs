using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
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
        internal sealed class StockRequest
        {
            internal readonly string Address;
            internal readonly int MedicineId;
            internal readonly TaskCompletionSource<bool> Decision = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            internal StockRequest(string address, int id) { Address = address; MedicineId = id; }
            public override string ToString() => Address + "    |    Medicine " + MedicineId;
        }

        private readonly List<StockRequest> pending = new List<StockRequest>();

        internal StockRequest[] PendingRequests()
        {
            lock (sync) return pending.ToArray();
        }

        internal void Decide(StockRequest request, bool accepted)
        {
            lock (sync)
            {
                if (stop.IsCancellationRequested || !pending.Remove(request)) return;
                log.Add((accepted ? "Accepted " : "Rejected ") + request);
                request.Decision.TrySetResult(accepted);
            }
        }

        private sealed class Session
        {
            internal readonly Guid Id = Guid.NewGuid();
            internal readonly TcpClient Client;
            internal readonly string Address;
            internal readonly NetworkStream Stream;
            internal bool Disconnecting;
            internal Task NoticeDone = Task.CompletedTask;
            internal readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
            internal readonly TaskCompletionSource<bool> Done =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            internal Session(TcpClient client)
            {
                Client = client;
                Address = client.Client.RemoteEndPoint.ToString();
                Stream = client.GetStream();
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
                return active.Values.Where(x => !x.Disconnecting).Select(x => x.Address + "  " +
                    x.Id.ToString("N").Substring(0, 8)).ToArray();
        }

        internal async Task<int> BroadcastAsync(string message)
        {
            string frame = Wire.CreateNotice(message);
            var done = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Session[] targets;
            lock (sync)
            {
                if (stopping != 0) throw new InvalidOperationException("Server is stopping.");
                targets = active.Values.Where(s => !s.Disconnecting).ToArray();
                if (targets.Length == 0)
                    throw new InvalidOperationException("No branches are connected.");
                if (targets.Any(s => !s.NoticeDone.IsCompleted))
                    throw new InvalidOperationException("A broadcast is already running.");
                // Keep each write gate alive even if its client disconnects mid-broadcast.
                foreach (var s in targets) s.NoticeDone = done.Task;
            }
            try
            {
                var results = await Task.WhenAll(targets.Select(s => SendNoticeAsync(s, frame)))
                                        .ConfigureAwait(false);
                int sent = results.Count(success => success);
                log.Add("Broadcast sent to " + sent + "/" + targets.Length +
                        " branches: " + frame.Substring(Wire.NoticePrefix.Length));
                return sent;
            }
            finally { done.TrySetResult(true); }
        }

        private async Task<bool> SendNoticeAsync(Session s, string frame)
        {
            try
            {
                await Wire.SendAsync(s.Stream, s.Gate, frame, stop.Token)
                          .ConfigureAwait(false);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException ||
                                       ex is ObjectDisposedException || ex is OperationCanceledException)
            {
                if (!stop.IsCancellationRequested)
                    log.Add("Broadcast failed for " + s.Address + ": " + ex.Message);
                s.Client.Close();
                return false;
            }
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
            catch (SocketException ex) when (!stop.IsCancellationRequested)
            {
                log.Add("Accept failed (" + ex.SocketErrorCode + "): " + ex.Message);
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

        private void RegisterAndStart(TcpClient client)
        {
            Session s;
            try { s = new Session(client); }
            catch (Exception ex) when (ex is SocketException || ex is InvalidOperationException)
            {
                client.Close();
                log.Add("Connection lost during accept: " + ex.Message);
                return;
            }
            lock (sync) active.Add(s.Id, s);
            log.Add("Connected " + s.Address);
            _ = HandleAsync(s);
        }

        private async Task ReviewAsync(Session session, NetworkStream stream, int medicineId,
            CancellationToken token)
        {
            var request = new StockRequest(session.Address, medicineId);
            lock (sync) pending.Add(request);
            log.Add("Pending stock request " + request);
            try
            {
                using (token.Register(() => request.Decision.TrySetCanceled()))
                {
                    bool accepted = await request.Decision.Task.ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    string reply = "REJECTED|" + medicineId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (accepted)
                    {
                        try
                        {
                            reply = await StockQuery.ReplyAsync(connectionString, medicineId, token)
                                .ConfigureAwait(false);
                        }
                        catch (SqlException ex) when (!token.IsCancellationRequested)
                        {
                            log.Add("Stock database error: " + ex.Message);
                            reply = "ERR|DB";
                        }
                    }
                    await Wire.SendAsync(stream, session.Gate, reply, token).ConfigureAwait(false);
                    log.Add("Sent " + session.Address + " " + reply);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested) log.Add("Stock request failed: " + ex.Message);
                session.Client.Close();
            }
            finally
            {
                lock (sync) pending.Remove(request);
            }
        }

        private async Task HandleAsync(Session s)
        {
            using (var sessionStop = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                var token = sessionStop.Token;
                Task review = Task.CompletedTask;
                try
                {
                    using (var stream = s.Stream)
                    {
                        while (!token.IsCancellationRequested)
                        {
                            string msg = await Wire.ReceiveAsync(stream, token).ConfigureAwait(false);
                            if (msg == null) break;
                            int medicineId;
                            if (!StockQuery.TryParse(msg, out medicineId))
                                await Wire.SendAsync(stream, s.Gate, "ERR|BAD_REQUEST", token).ConfigureAwait(false);
                            else if (!review.IsCompleted)
                                await Wire.SendAsync(stream, s.Gate, "ERR|BUSY", token).ConfigureAwait(false);
                            else
                                review = ReviewAsync(s, stream, medicineId, token);
                        }
                    }
                }
                catch (IOException ex) when (!token.IsCancellationRequested)
                {
                    log.Add("Stream error " + s.Address + ": " + ex.GetBaseException().Message);
                }
                catch (Exception ex)
                {
                    if (!token.IsCancellationRequested) log.Add("Connection error " + s.Address + ": " + ex.Message);
                }
                finally
                {
                    Task notice;
                    lock (sync)
                    {
                        s.Disconnecting = true;
                        notice = s.NoticeDone;
                    }
                    sessionStop.Cancel();
                    s.Client.Close();
                    await Task.WhenAll(review, notice).ConfigureAwait(false);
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
}
