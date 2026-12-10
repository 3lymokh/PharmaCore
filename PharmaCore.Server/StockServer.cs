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

            catch (IOException ex) when (!token.IsCancellationRequested)
            {
                log.Add("Stream error " + s.Address + ": " + ex.GetBaseException().Message);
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
