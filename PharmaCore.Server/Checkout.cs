using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;
using System.Data.SqlClient;

namespace PharmaCore.Server
{
    internal static class Checkout
    {
        internal static int Save(List<SaleItem> items)
        {
            if (items == null || items.Count == 0 || items.Any(i => i == null || i.Quantity <= 0))
                throw new ArgumentException("Check the cart quantities.");

            using (var cn = Db.Connection())
            {
                cn.Open();
                using (var tx = cn.BeginTransaction())
                {
                    try
                    {
                        int id;
                        using (var head = new SqlCommand(
                            "INSERT dbo.Sales OUTPUT INSERTED.Id DEFAULT VALUES",
                            cn, tx))
                            id = (int)head.ExecuteScalar();

                        foreach (var line in items.OrderBy(i => i.MedicineId))
                            AddLine(cn, tx, id, line);

                        tx.Commit();
                        return id;
                    }
                    catch
                    {
                        if (tx.Connection != null) tx.Rollback();
                        throw;
                    }
                }
            }
        }

        private static void AddLine(SqlConnection cn, SqlTransaction tx,
            int saleId, SaleItem line)
        {
            const string take = @"UPDATE dbo.Medicines SET Quantity=Quantity-@q
WHERE Id=@m AND Quantity>=@q AND UnitPrice=@price
AND ExpiryDate>=CAST(GETDATE() AS date)";

            const string add = @"INSERT dbo.SaleItems
(SaleId, MedicineId, Quantity, UnitPrice) VALUES (@s,@m,@q,@price)";

            using (var cmd = new SqlCommand(take, cn, tx))
            {
                cmd.Parameters.Add(Db.P("@m", SqlDbType.Int, line.MedicineId));
                cmd.Parameters.Add(Db.P("@q", SqlDbType.Int, line.Quantity));
                cmd.Parameters.Add(Db.Price(line.UnitPrice));

                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException(
                        "Availability or price changed. Rebuild the cart.");

                cmd.CommandText = add;
                cmd.Parameters.Add(Db.P("@s", SqlDbType.Int, saleId));
                cmd.ExecuteNonQuery();
            }
        }
    }
}
