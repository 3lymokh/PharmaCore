using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace PharmaCore.Server
{
    internal sealed class AuditLog
    {
        private readonly BlockingCollection<string> lines =
            new BlockingCollection<string>();
        private readonly TaskCompletionSource<bool> ended =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly IProgress<string> events;

        internal AuditLog(IProgress<string> events)
        {
            this.events = events;
            var worker = new Thread(WriteLoop) {
                Name = "PharmaCore audit", IsBackground = true
            };
            worker.Start();
        }

        internal void Add(string message)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff")
                        + "  " + message;
            events.Report(line);
            lines.Add(line);
        }

        private void WriteLoop()
        {
            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                    "PharmaCore", "Logs");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, Guid.NewGuid() + ".log");
                using (var writer = new StreamWriter(path))
                {
                    writer.AutoFlush = true;
                    foreach (string line in lines.GetConsumingEnumerable())
                        writer.WriteLine(line);
                }
            }
            catch (Exception ex)
            {
                events.Report("Audit file unavailable: " + ex.Message);
                foreach (string line in lines.GetConsumingEnumerable())
                    System.Diagnostics.Trace.WriteLine(line);
            }
            finally { ended.TrySetResult(true); }
        }

        internal async Task FinishAsync()
        {
            lines.CompleteAdding();
            await ended.Task.ConfigureAwait(false);
            lines.Dispose();
        }
    }
}
