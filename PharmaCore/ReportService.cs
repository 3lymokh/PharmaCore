using Microsoft.Data.SqlClient;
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
        private const string SummarySql = @"
DECLARE @d date = CAST(GETDATE() AS date);
SELECT @d AS Today,
       COUNT(CASE WHEN ExpiryDate < @d THEN 1 END) AS Expired,
       COUNT(CASE WHEN Quantity <= 10 THEN 1 END) AS LowStock,
       COUNT(CASE WHEN ExpiryDate BETWEEN @d AND DATEADD(day, 30, @d) THEN 1 END) AS ExpiringSoon
FROM dbo.Medicines";

        private const string SalesSql = @"
SELECT Id AS ID, SaleDate AS [DATE], Total AS TOTAL
FROM dbo.SaleTotals
ORDER BY SaleDate DESC, Id DESC";

        private const string ExpirySql = @"
SELECT Name AS NAME, Quantity AS QUANTITY,
       ExpiryDate AS [EXPIRY DATE],
       CASE WHEN ExpiryDate < @today THEN 'Expired'
            ELSE 'Expiring Soon' END AS STATUS
FROM dbo.Medicines
WHERE ExpiryDate <= DATEADD(day, 30, @today)
ORDER BY ExpiryDate, Name, Id";

        private static async Task<DataTable> ReadAsync(
            string sql, CancellationToken token, params SqlParameter[] args)
        {
            using (var cn = Db.Connection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(args);
                await cn.OpenAsync(token).ConfigureAwait(false);

                using (var r = await cmd.ExecuteReaderAsync(token).ConfigureAwait(false))
                {
                    var table = new DataTable();
                    for (int i = 0; i < r.FieldCount; i++)
                    {
                        table.Columns.Add(r.GetName(i), r.GetFieldType(i));
                    }

                    while (await r.ReadAsync(token).ConfigureAwait(false))
                    {
                        token.ThrowIfCancellationRequested();
                        var values = new object[r.FieldCount];
                        r.GetValues(values);
                        table.Rows.Add(values);
                    }

                    return table;
                }
            }
        }

        internal static async Task<ReportData> BuildAsync(
            IProgress<int> progress, CancellationToken token)
        {
            var summary = await ReadAsync(SummarySql, token).ConfigureAwait(false);
            var row = summary.Rows[0];
            var today = (DateTime)row["Today"];

            var result = new ReportData
            {
                Expired = (int)row["Expired"],
                LowStock = (int)row["LowStock"],
                ExpiringSoon = (int)row["ExpiringSoon"]
            };

            result.Sales = await ReadAsync(SalesSql, token).ConfigureAwait(false);
            result.Expiring = await ReadAsync(
                ExpirySql, token, Db.P("@today", SqlDbType.Date, today)).ConfigureAwait(false);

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