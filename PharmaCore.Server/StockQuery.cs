using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace PharmaCore.Server
{
    internal static class StockQuery
    {
        internal static bool TryParse(string request, out int id)
        {
            id = 0;
            string[] fields = request.Split('|');
            return fields.Length == 2 && fields[0] == "STOCK" &&
                int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
        }

        internal static async Task<string> ReplyAsync(string cs, int id, CancellationToken token)
        {
            var culture = CultureInfo.InvariantCulture;
            string key = id.ToString(culture);
            using (var cn = new SqlConnection(cs))
            using (var cmd = new SqlCommand(
                "SELECT Quantity FROM dbo.Medicines WHERE Id=@id", cn))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                await cn.OpenAsync(token).ConfigureAwait(false);
                object qty = await cmd.ExecuteScalarAsync(token)
                                      .ConfigureAwait(false);
                return qty == null ? "MISSING|" + key :
                    "QTY|" + key + "|" + Convert.ToString(qty, culture);
            }
        }
    }
}
