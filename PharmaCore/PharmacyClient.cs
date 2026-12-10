using System;
using System.Configuration;
using System.ServiceModel;
using System.Windows.Forms;
using PharmaCore.Protocol;

namespace PharmaCore
{
    internal static class PharmacyClient
    {
        internal static string Host => ConfigurationManager.AppSettings["ServerHost"] ?? "localhost";
        internal static int Port(string setting, int fallback)
        {
            var value = ConfigurationManager.AppSettings[setting];
            if (value == null) return fallback;
            int parsed;
            if (!int.TryParse(value, out parsed) || parsed < 1 || parsed > 65535)
                throw new ConfigurationErrorsException("Invalid port in " + setting);
            return parsed;
        }

        private static ChannelFactory<IPharmacy> factory;
        private static IPharmacy session;
        internal static IPharmacy Service => session ??
            throw new InvalidOperationException("Please sign in again.");

        internal static bool SignIn(string username, string password)
        {
            SignOut();
            try
            {
                var address = PharmacyEndpoint.Address(Host, Port("ServicePort", 5051));
                factory = new ChannelFactory<IPharmacy>(PharmacyEndpoint.Binding(), new EndpointAddress(address));
                session = factory.CreateChannel();
                if (session.SignIn(username, password)) return true;
                SignOut();
                return false;
            }
            catch { SignOut(); throw; }
        }

        internal static void SignOut()
        {
            (session as IClientChannel)?.Abort();
            factory?.Abort();
            session = null;
            factory = null;
        }

        internal static bool Run(Action action)
        {
            try { action(); return true; }
            catch (FaultException ex) { MessageBox.Show(ex.Message, "PharmaCore"); }
            catch (CommunicationException) { MessageBox.Show("Cannot reach the pharmacy service. Check the server and sign in again.", "PharmaCore"); }
            catch (TimeoutException) { MessageBox.Show("The server timed out. Refresh to check the result.", "PharmaCore"); }
            catch (ConfigurationErrorsException ex) { MessageBox.Show(ex.Message, "PharmaCore"); }
            catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "PharmaCore"); }
            catch (ArgumentException ex) { MessageBox.Show(ex.Message, "PharmaCore"); }
            return false;
        }
    }
}
