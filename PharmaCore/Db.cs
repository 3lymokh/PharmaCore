using System;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace PharmaCore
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
                var table = new DataTable();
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

        internal static bool Run(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (SqlException ex)
            {
                string msg = ex.Number == 547
                    ? "Related record or invalid value."
                    : ex.Number == 2601 || ex.Number == 2627
                        ? "Duplicate record."
                        : "Database error " + ex.Number + ": " + ex.Message;
                MessageBox.Show(msg, "PharmaCore");
            }
            catch (ConfigurationErrorsException ex) { MessageBox.Show(ex.Message); }
            catch (ArgumentException ex) { MessageBox.Show(ex.Message); }
            catch (InvalidOperationException ex) { MessageBox.Show(ex.Message); }
            return false;
        }
    }
}