using System;
using System.Data;
using System.Security.Cryptography;

namespace BakBakProject
{
    /// <summary>
    /// PBKDF2-SHA256 password hashing. Stored in Users.PasswordHash as:
    ///   PBKDF2$iterations$saltBase64$hashBase64
    /// (about 90 characters, well inside VARCHAR(255)).
    /// </summary>
    internal static class PasswordHasher
    {
        private const int Iterations = 100000;
        private const int SaltSize = 16;
        private const int KeySize = 32;

        public static string Hash(string password)
        {
            byte[] salt = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(salt);

            byte[] key = Derive(password, salt, Iterations, KeySize);
            return "PBKDF2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(key);
        }

        public static bool Verify(string password, string stored)
        {
            if (string.IsNullOrEmpty(stored)) return false;

            string[] parts = stored.Split('$');
            if (parts.Length != 4 || parts[0] != "PBKDF2") return false;

            int iterations;
            if (!int.TryParse(parts[1], out iterations) || iterations <= 0) return false;

            byte[] salt, expected;
            try
            {
                salt = Convert.FromBase64String(parts[2]);
                expected = Convert.FromBase64String(parts[3]);
            }
            catch (FormatException)
            {
                return false;
            }

            byte[] actual = Derive(password, salt, iterations, expected.Length);

            // constant-time comparison
            int diff = 0;
            for (int i = 0; i < expected.Length; i++)
                diff |= expected[i] ^ actual[i];
            return diff == 0;
        }

        private static byte[] Derive(string password, byte[] salt, int iterations, int length)
        {
            using (var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                return kdf.GetBytes(length);
        }
    }

    internal enum LoginResult { Ok, Invalid, Locked }

    internal static class Auth
    {
        public const int MaxAttempts = 5;
        public const int LockMinutes = 5;

        /// <summary>
        /// Checks username + password + selected role against the Users table.
        /// After <see cref="MaxAttempts"/> wrong passwords the account is locked for
        /// <see cref="LockMinutes"/> minutes (stored in the database, so restarting the app doesn't help).
        /// Throws if the database can't be reached (the caller shows the error).
        /// </summary>
        public static LoginResult TryLogin(UserRole role, string username, string password,
                                           out int userId, out string fullName, out int minutesLeft)
        {
            userId = 0;
            fullName = "";
            minutesLeft = 0;

            DataTable table = Db.Query(
                "SELECT UserID, FullName, PasswordHash, Role, Status, " +
                "CASE WHEN LockedUntil > GETDATE() THEN DATEDIFF(MINUTE, GETDATE(), LockedUntil) + 1 ELSE 0 END AS LockLeft " +
                "FROM Users WHERE Username = @u AND IsArchived = 0",
                Db.P("@u", username));

            if (table.Rows.Count == 0) return LoginResult.Invalid;
            DataRow row = table.Rows[0];
            int id = Convert.ToInt32(row["UserID"]);

            int lockLeft = Convert.ToInt32(row["LockLeft"]);
            if (lockLeft > 0)
            {
                minutesLeft = lockLeft;
                return LoginResult.Locked;
            }

            if (!PasswordHasher.Verify(password, Convert.ToString(row["PasswordHash"])))
            {
                // count the miss; lock on the 5th
                Db.Execute(
                    "UPDATE Users SET " +
                    "LockedUntil = CASE WHEN FailedAttempts + 1 >= @max THEN DATEADD(MINUTE, @mins, GETDATE()) ELSE LockedUntil END, " +
                    "FailedAttempts = CASE WHEN FailedAttempts + 1 >= @max THEN 0 ELSE FailedAttempts + 1 END " +
                    "WHERE UserID = @id",
                    Db.P("@max", MaxAttempts), Db.P("@mins", LockMinutes), Db.P("@id", id));

                object left = Db.Scalar(
                    "SELECT CASE WHEN LockedUntil > GETDATE() THEN DATEDIFF(MINUTE, GETDATE(), LockedUntil) + 1 ELSE 0 END " +
                    "FROM Users WHERE UserID = @id", Db.P("@id", id));
                minutesLeft = Convert.ToInt32(left);

                Repo.Log(id, "Login failed", username + (minutesLeft > 0 ? " (account locked)" : ""));
                return minutesLeft > 0 ? LoginResult.Locked : LoginResult.Invalid;
            }

            if (Convert.ToString(row["Status"]) != "Active") return LoginResult.Invalid;

            UserRole actual = Convert.ToString(row["Role"]) == "Admin" ? UserRole.Admin : UserRole.Staff;
            if (actual != role) return LoginResult.Invalid;

            Db.Execute("UPDATE Users SET FailedAttempts = 0, LockedUntil = NULL WHERE UserID = @id", Db.P("@id", id));

            userId = id;
            fullName = Convert.ToString(row["FullName"]);
            return LoginResult.Ok;
        }
    }
}
