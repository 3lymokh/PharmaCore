using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.ServiceModel;
using PharmaCore.Protocol;

namespace PharmaCore.Server
{
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerSession,
        UseSynchronizationContext = false)]
    public sealed class PharmacyService : IPharmacy
    {
        private string user;

        private static T Database<T>(Func<T> work)
        {
            try { return work(); }
            catch (SqlException ex)
            {
                if (ex.Number == 547) throw new FaultException("Related record or invalid value.");
                if (ex.Number == 2601 || ex.Number == 2627) throw new FaultException("Duplicate record.");
                throw new FaultException("Database operation failed (" + ex.Number + ").");
            }
            catch (InvalidOperationException ex) { throw new FaultException(ex.Message); }
            catch (ArgumentException ex) { throw new FaultException(ex.Message); }
        }

        private T Read<T>(Func<T> work)
        {
            if (user == null) throw new FaultException("Please sign in.");
            return Database(work);
        }

        private void Write(Action work)
        {
            Read(() => { work(); return true; });
        }

        public bool SignIn(string username, string password)
        {
            user = null;
            if (string.IsNullOrWhiteSpace(username) || password == null ||
                !Database(() => Accounts.SignIn(username, password))) return false;
            user = username;
            return true;
        }

        public void ChangePassword(string current, string replacement)
        {
            Write(() => {
                if (current == null || string.IsNullOrWhiteSpace(replacement) || replacement.Length < 4)
                    throw new ArgumentException("Choose a password with at least 4 characters.");
                Accounts.ChangePassword(user, current, replacement);
            });
        }

        public DataTable Medicines(string query, bool low) => Read(() => Stock.List(query, low));
        public void SaveMedicine(MedicineEdit item) => Write(() => Stock.Save(item));
        public void DeleteMedicine(int id, byte[] version) => Write(() => Stock.Delete(id, version));
        public List<Medicine> Sellable() => Read(Stock.Sellable);
        public int Checkout(List<SaleItem> items) => Read(() => Server.Checkout.Save(items));
        public DataTable Summary() => Read(Stock.Summary);

        public decimal DailySales(DateTime today) => Read(() =>
            (decimal)Db.Scalar(@"SELECT COALESCE(SUM(Total), 0) FROM dbo.SaleTotals
                WHERE SaleDate >= @today AND SaleDate < DATEADD(day, 1, @today)",
                Db.P("@today", SqlDbType.Date, today)));

        public DataTable Inventory() => Read(() => Db.Table(@"SELECT Name AS Medicine,
            CASE WHEN Quantity = 0 THEN 'Out of Stock'
                 WHEN Quantity <= 10 THEN 'Low Stock' ELSE 'In Stock' END AS Status
            FROM dbo.Medicines ORDER BY Name, Id"));

        public DataTable Customers() => Read(() => Db.Table(
            "SELECT Id, Name, Phone FROM dbo.Customers ORDER BY Id"));

        public void SaveCustomer(int? id, string name, string phone) => Write(() =>
            Db.Change(id.HasValue ? "UPDATE dbo.Customers SET Name=@name, Phone=@phone WHERE Id=@id"
                : "INSERT dbo.Customers (Name, Phone) VALUES (@name,@phone)",
                Db.P("@id", SqlDbType.Int, id), Db.P("@name", SqlDbType.NVarChar, name, 100),
                Db.P("@phone", SqlDbType.NVarChar, phone, 24)));

        public void DeleteCustomer(int id) => Write(() => Db.Change(
            "DELETE dbo.Customers WHERE Id=@id", Db.P("@id", SqlDbType.Int, id)));

        public DataTable Suppliers() => Read(() => Db.Table(
            "SELECT Id, Name, Phone, Company FROM dbo.Suppliers ORDER BY Id"));

        public DataTable SupplierChoices() => Read(() => Db.Table(
            @"SELECT Id, COALESCE(Company, Name) AS DisplayName
              FROM dbo.Suppliers ORDER BY DisplayName, Id"));

        public void SaveSupplier(int? id, string name, string phone, string company) => Write(() =>
            Db.Change(id.HasValue ? "UPDATE dbo.Suppliers SET Name=@name, Phone=@phone, Company=@company WHERE Id=@id"
                : "INSERT dbo.Suppliers (Name, Phone, Company) VALUES (@name,@phone,@company)",
                Db.P("@id", SqlDbType.Int, id), Db.P("@name", SqlDbType.NVarChar, name, 100),
                Db.P("@phone", SqlDbType.NVarChar, phone, 24),
                Db.P("@company", SqlDbType.NVarChar, company, 100)));

        public void DeleteSupplier(int id) => Write(() => Db.Change(
            "DELETE dbo.Suppliers WHERE Id=@id", Db.P("@id", SqlDbType.Int, id)));

        public DataTable ReportSales() => Read(() => Db.Table(
            "SELECT Id AS ID, SaleDate AS [DATE], Total AS TOTAL FROM dbo.SaleTotals ORDER BY SaleDate DESC, Id DESC"));

        public DataTable ReportExpiring(DateTime today) => Read(() => Db.Table(
            @"SELECT Name AS NAME, Quantity AS QUANTITY, ExpiryDate AS [EXPIRY DATE],
                CASE WHEN ExpiryDate < @today THEN 'Expired' ELSE 'Expiring Soon' END AS STATUS
              FROM dbo.Medicines WHERE ExpiryDate <= DATEADD(day, 30, @today)
              ORDER BY ExpiryDate, Name, Id", Db.P("@today", SqlDbType.Date, today)));
    }
}
