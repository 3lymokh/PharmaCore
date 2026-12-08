using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Policy;

namespace PharmaCore
{
    internal static class Stock
    {
        internal static DataTable List(string query, bool low)
        {
            return Db.Table(@"SELECT m.Id, m.Name, m.Category, m.BatchNumber,
                m.Quantity, m.UnitPrice, m.ProductionDate, m.ExpiryDate,
                m.SupplierId, COALESCE(s.Company, s.Name) AS Supplier, m.Version,
                CASE WHEN m.ExpiryDate < CAST(GETDATE() AS date) THEN 'Expired'
                     WHEN m.Quantity <= 10 THEN 'Low Stock'
                     WHEN m.ExpiryDate <= DATEADD(day, 30, CAST(GETDATE() AS date))
                     THEN 'Expiring Soon' ELSE 'In Stock' END AS Status
                FROM dbo.Medicines m JOIN dbo.Suppliers s ON s.Id = m.SupplierId
                WHERE (@low = 0 OR m.Quantity <= 10)
                  AND (CHARINDEX(@q, m.Name) > 0 OR CHARINDEX(@q, m.Category) > 0
                       OR CHARINDEX(@q, m.BatchNumber) > 0 OR @q = '')
                ORDER BY m.Name, m.Id",
                Db.P("@q", SqlDbType.NVarChar, query, 100),
                Db.P("@low", SqlDbType.Bit, low));
        }

        internal static void Save(DataRowView old, string name, string category,
            string batch, int supplier, int qty, decimal price,
            DateTime produced, DateTime expires)
        {
            var args = new List<SqlParameter>
            {
                Db.P("@n", SqlDbType.NVarChar, name, 100),
                Db.P("@cat", SqlDbType.NVarChar, category, 50),
                Db.P("@b", SqlDbType.NVarChar, batch, 40),
                Db.P("@s", SqlDbType.Int, supplier),
                Db.P("@q", SqlDbType.Int, qty),
                Db.Price(price),
                Db.P("@p", SqlDbType.Date, produced.Date),
                Db.P("@e", SqlDbType.Date, expires.Date)
            };

            string sql = @"INSERT dbo.Medicines (Name, Category, BatchNumber,
                SupplierId, Quantity, UnitPrice, ProductionDate, ExpiryDate)
                VALUES (@n, @cat, @b, @s, @q, @price, @p, @e)";

            if (old != null)
            {
                sql = @"UPDATE dbo.Medicines SET Name = @n, Category = @cat,
                    BatchNumber = @b, SupplierId = @s, Quantity = @q, UnitPrice = @price,
                    ProductionDate = @p, ExpiryDate = @e
                    WHERE Id = @id AND Version = @v";
                args.Add(Db.P("@id", SqlDbType.Int, old["Id"]));
                args.Add(Db.P("@v", SqlDbType.Binary, old["Version"], 8));
            }

            Db.Change(sql, args.ToArray());
        }

        internal static void Delete(DataRowView row)
        {
            Db.Change("DELETE dbo.Medicines WHERE Id = @id AND Version = @v",
                Db.P("@id", SqlDbType.Int, row["Id"]),
                Db.P("@v", SqlDbType.Binary, row["Version"], 8));
        }

        internal static DataRow Summary()
        {
            return Db.Table(@"DECLARE @today date = CAST(GETDATE() AS date);
                SELECT @today AS Today, COUNT(*) AS Medicines,
                    COUNT(CASE WHEN Quantity <= 10 THEN 1 END) AS LowStock,
                    COUNT(CASE WHEN ExpiryDate < @today THEN 1 END) AS Expired,
                    COUNT(CASE WHEN ExpiryDate BETWEEN @today AND DATEADD(day, 30, @today)
                               THEN 1 END) AS ExpiringSoon
                FROM dbo.Medicines").Rows[0];
        }

        internal static List<Medicine> Sellable()
        {
            const string sql = @"SELECT Id, Name, Quantity, UnitPrice
                FROM dbo.Medicines WHERE Quantity > 0
                AND ExpiryDate >= CAST(GETDATE() AS date) ORDER BY Name, Id";

            var items = new List<Medicine>();
            using (var cn = Db.Connection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cn.Open();
                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        items.Add(new Medicine
                        {
                            Id = r.GetInt32(0),
                            Name = r.GetString(1),
                            Quantity = r.GetInt32(2),
                            UnitPrice = r.GetDecimal(3)
                        });
                    }
                }
            }
            return items;
        }
    }
}
