using System;
using System.Collections.Generic;
using System.Data;
using System.ServiceModel;
using System.Xml;

namespace PharmaCore.Protocol
{
    [ServiceContract(SessionMode = SessionMode.Required)]
    public interface IPharmacy
    {
        [OperationContract] bool SignIn(string username, string password);
        [OperationContract] void ChangePassword(string current, string replacement);
        [OperationContract] DataTable Medicines(string query, bool low);
        [OperationContract] void SaveMedicine(MedicineEdit item);
        [OperationContract] void DeleteMedicine(int id, byte[] version);
        [OperationContract] List<Medicine> Sellable();
        [OperationContract] int Checkout(List<SaleItem> items);
        [OperationContract] DataTable Summary();
        [OperationContract] decimal DailySales(DateTime today);
        [OperationContract] DataTable Inventory();
        [OperationContract] DataTable Customers();
        [OperationContract] void SaveCustomer(int? id, string name, string phone);
        [OperationContract] void DeleteCustomer(int id);
        [OperationContract] DataTable Suppliers();
        [OperationContract] DataTable SupplierChoices();
        [OperationContract] void SaveSupplier(int? id, string name, string phone, string company);
        [OperationContract] void DeleteSupplier(int id);
        [OperationContract] DataTable ReportSales();
        [OperationContract] DataTable ReportExpiring(DateTime today);
    }

    public sealed class MedicineEdit
    {
        public int? Id { get; set; }
        public byte[] Version { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Batch { get; set; }
        public int Supplier { get; set; }
        public int Quantity { get; set; }
        public decimal Price { get; set; }
        public DateTime Produced { get; set; }
        public DateTime Expires { get; set; }
    }

    public static class PharmacyEndpoint
    {
        public static Uri Address(string host, int port)
        {
            return new UriBuilder("net.tcp", host, port, "PharmaCore").Uri;
        }

        public static NetTcpBinding Binding()
        {
            return new NetTcpBinding(SecurityMode.Transport)
            {
                OpenTimeout = TimeSpan.FromSeconds(6),
                ReceiveTimeout = TimeSpan.FromHours(8),
                MaxReceivedMessageSize = 32 * 1024 * 1024,
                ReaderQuotas = new XmlDictionaryReaderQuotas {
                    MaxStringContentLength = 32 * 1024 * 1024,
                    MaxArrayLength = 32 * 1024 * 1024
                }
            };
        }
    }
}
