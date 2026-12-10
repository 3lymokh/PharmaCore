using System;
using System.Data;
using System.Security.Cryptography;

namespace PharmaCore.Server
{
    internal static class Accounts
    {
        private const int Iterations = 600000;

        private static byte[] Hash(string password, byte[] salt)
        {
            using (var derive = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
                return derive.GetBytes(32);
        }

        private static DataRow VerifiedAccount(string username, string password)
        {
            if (username.Length == 0 || username.Length > 100)
                return null;
            var rows = Db.Table(@"SELECT PasswordSalt, PasswordHash FROM dbo.AppUsers
                WHERE Username = @user", Db.P("@user", SqlDbType.NVarChar, username, 100)).Rows;
            if (rows.Count == 0) return null;

            var account = rows[0];
            byte[] expected = (byte[])account["PasswordHash"];
            byte[] actual = Hash(password, (byte[])account["PasswordSalt"]);
            int difference = 0;
            for (int i = 0; i < actual.Length; i++)
                difference |= actual[i] ^ expected[i];
            return difference == 0 ? account : null;
        }

        internal static bool SignIn(string username, string password)
        {
            return VerifiedAccount(username, password) != null;
        }

        internal static void ChangePassword(string username, string current, string replacement)
        {
            var account = VerifiedAccount(username, current);
            if (account == null)
                throw new InvalidOperationException("Current password is incorrect.");
            byte[] salt = new byte[16];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(salt);
            Db.Change(@"UPDATE dbo.AppUsers SET PasswordSalt = @salt, PasswordHash = @hash
                WHERE Username = @user AND PasswordHash = @previous",
                Db.P("@salt", SqlDbType.Binary, salt, 16),
                Db.P("@hash", SqlDbType.Binary, Hash(replacement, salt), 32),
                Db.P("@user", SqlDbType.NVarChar, username, 100),
                Db.P("@previous", SqlDbType.Binary, account["PasswordHash"], 32));
        }
    }
}
