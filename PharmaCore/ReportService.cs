using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PharmaCore
{
    internal sealed class ReportData
    {
        internal DataTable Sales;
        internal DataTable Expiring;
        internal int Expired;
        internal int LowStock;
        internal int ExpiringSoon;
        internal decimal Total;
        internal string[] Labels;
        internal decimal[] Daily = new decimal[7];
    }

    internal static class ReportService
    {
        private static async Task<DataTable> ReadAsync(Func<DataTable> read, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var response = Task.Run(read, token);
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(response, cancelled.Task).ConfigureAwait(false) != response)
                {
                    // The shared service channel also serves other screens. Let its read finish.
                    _ = response.ContinueWith(t => { var error = t.Exception; },
                        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                    token.ThrowIfCancellationRequested();
                }
                return await response.ConfigureAwait(false);
            }
        }

        internal static async Task<ReportData> BuildAsync(
            IProgress<int> progress, CancellationToken token)
        {
            var service = PharmacyClient.Service;
            var summary = await ReadAsync(service.Summary, token).ConfigureAwait(false);
            var row = summary.Rows[0];
            var today = (DateTime)row["Today"];

            var result = new ReportData
            {
                Expired = (int)row["Expired"],
                LowStock = (int)row["LowStock"],
                ExpiringSoon = (int)row["ExpiringSoon"]
            };

            result.Sales = await ReadAsync(service.ReportSales, token).ConfigureAwait(false);
            result.Expiring = await ReadAsync(() => service.ReportExpiring(today), token).ConfigureAwait(false);

            await Task.Run(() => Aggregate(result, today, progress, token), token)
                .ConfigureAwait(false);

            return result;
        }

        private static void Aggregate(
            ReportData data, DateTime today, IProgress<int> progress, CancellationToken token)
        {
            DateTime first = today.Date.AddDays(-6);
            data.Labels = Enumerable.Range(0, 7)
                .Select(n => first.AddDays(n).ToString("ddd"))
                .ToArray();

            int count = data.Sales.Rows.Count;
            int last = -1;

            for (int i = 0; i < count; i++)
            {
                token.ThrowIfCancellationRequested();
                var row = data.Sales.Rows[i];
                var value = (decimal)row["TOTAL"];
                data.Total += value;

                int day = (((DateTime)row["DATE"]).Date - first).Days;
                if (day >= 0 && day < 7)
                {
                    data.Daily[day] += value;
                }

                int percent = (int)(100L * (i + 1) / count);
                if (percent != last && progress != null)
                {
                    progress.Report(percent);
                    last = percent;
                }
            }

            if (count == 0 && progress != null)
            {
                progress.Report(100);
            }
        }
    }
}
