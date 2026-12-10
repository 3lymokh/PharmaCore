using System.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using PharmaCore.Protocol;

namespace PharmaCore.Server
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

        internal static void Save(MedicineEdit item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.Name) ||
                string.IsNullOrWhiteSpace(item.Batch) || string.IsNullOrWhiteSpace(item.Category) ||
                item.Quantity < 0 || item.Price <= 0 || item.Expires.Date < item.Produced.Date)
                throw new ArgumentException("Check the medicine details.");

            var args = new List<SqlParameter>
            {
                Db.P("@n", SqlDbType.NVarChar, item.Name, 100),
                Db.P("@cat", SqlDbType.NVarChar, item.Category, 50),
                Db.P("@b", SqlDbType.NVarChar, item.Batch, 40),
                Db.P("@s", SqlDbType.Int, item.Supplier),
                Db.P("@q", SqlDbType.Int, item.Quantity),
                Db.Price(item.Price),
                Db.P("@p", SqlDbType.Date, item.Produced.Date),
                Db.P("@e", SqlDbType.Date, item.Expires.Date)
            };

            string sql = @"INSERT dbo.Medicines (Name, Category, BatchNumber,
                SupplierId, Quantity, UnitPrice, ProductionDate, ExpiryDate)
                VALUES (@n, @cat, @b, @s, @q, @price, @p, @e)";

            if (item.Id.HasValue)
            {
                sql = @"UPDATE dbo.Medicines SET Name = @n, Category = @cat,
                    BatchNumber = @b, SupplierId = @s, Quantity = @q, UnitPrice = @price,
                    ProductionDate = @p, ExpiryDate = @e
                    WHERE Id = @id AND Version = @v";
                args.Add(Db.P("@id", SqlDbType.Int, item.Id.Value));
                args.Add(Db.P("@v", SqlDbType.Binary, item.Version, 8));
            }

            Db.Change(sql, args.ToArray());
        }

        internal static void Delete(int id, byte[] version)
        {
            Db.Change("DELETE dbo.Medicines WHERE Id = @id AND Version = @v",
                Db.P("@id", SqlDbType.Int, id),
                Db.P("@v", SqlDbType.Binary, version, 8));
        }

        internal static DataTable Summary()
        {
            return Db.Table(@"DECLARE @today date = CAST(GETDATE() AS date);
                SELECT @today AS Today, COUNT(*) AS Medicines,
                    COUNT(CASE WHEN Quantity <= 10 THEN 1 END) AS LowStock,
                    COUNT(CASE WHEN ExpiryDate < @today THEN 1 END) AS Expired,
                    COUNT(CASE WHEN ExpiryDate BETWEEN @today AND DATEADD(day, 30, @today)
                               THEN 1 END) AS ExpiringSoon
                FROM dbo.Medicines");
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
