using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace PharmaCore.Server
{
    internal static class Db
    {
        internal static SqlConnection Connection()
        {
            var item = ConfigurationManager.ConnectionStrings["Pharma"];
            if (item == null)
                throw new ConfigurationErrorsException("Missing Pharma setting.");
            return new SqlConnection(item.ConnectionString);
        }

        internal static SqlParameter P(string name, SqlDbType type,
            object value, int size = 0)
        {
            return new SqlParameter(name, type, size)
            {
                Value = value ?? DBNull.Value
            };
        }

        internal static SqlParameter Price(decimal value)
        {
            return new SqlParameter("@price", SqlDbType.Decimal)
            {
                Precision = 12,
                Scale = 2,
                Value = value
            };
        }

        internal static DataTable Table(string sql, params SqlParameter[] args)
        {
            using (var cn = Connection())
            using (var cmd = new SqlCommand(sql, cn))
            using (var adapter = new SqlDataAdapter(cmd))
            {
                cmd.Parameters.AddRange(args);
                var table = new DataTable("Rows");
                adapter.Fill(table);
                return table;
            }
        }

        internal static object Scalar(string sql, params SqlParameter[] args)
        {
            using (var cn = Connection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(args);
                cn.Open();
                return cmd.ExecuteScalar();
            }
        }

        internal static void Change(string sql, params SqlParameter[] args)
        {
            using (var cn = Connection())
            using (var cmd = new SqlCommand(sql, cn))
            {
                cmd.Parameters.AddRange(args);
                cn.Open();
                if (cmd.ExecuteNonQuery() != 1)
                    throw new InvalidOperationException(
                        "Record changed or disappeared. Reload and try again.");
            }
        }

    }
}
