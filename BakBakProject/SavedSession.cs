using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace BakBakProject
{
    internal static class SavedSession
    {
        private static string FilePath
        {
            get { return Path.Combine(ErrorLog.Folder, "session.dat"); }
        }

        private static string HashOf(string token)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(token)));
        }

        public static void Save(int userId)
        {
            try
            {
                if (!StoreInfo.KeepSignedIn) { Forget(userId); return; }

                var bytes = new byte[32];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                string token = Convert.ToBase64String(bytes);

                Db.Execute("UPDATE Users SET SessionHash = @h, SessionAt = GETDATE() WHERE UserID = @id",
                    Db.P("@h", HashOf(token)), Db.P("@id", userId));
                Directory.CreateDirectory(ErrorLog.Folder);
                File.WriteAllText(FilePath, userId + "\n" + token);
            }
            catch (Exception ex)
            {
                ErrorLog.Write(ex);
            }
        }

        public static void Forget(int userId)
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch (Exception) { }
            try
            {
                if (userId > 0)
                    Db.Execute("UPDATE Users SET SessionHash = NULL, SessionAt = NULL WHERE UserID = @id", Db.P("@id", userId));
            }
            catch (Exception) { }
        }

        public static bool TryResume()
        {
            try
            {
                if (!StoreInfo.KeepSignedIn || !File.Exists(FilePath)) return false;

                string[] parts = File.ReadAllText(FilePath).Split('\n');
                int userId;
                if (parts.Length < 2 || !int.TryParse(parts[0].Trim(), out userId) || userId <= 0) return false;
                string token = parts[1].Trim();
                if (token.Length == 0) return false;

                DataTable t = Db.Query(
                    "SELECT UserID, FullName, Username, Role FROM Users " +
                    "WHERE UserID = @id AND SessionHash = @h AND Status = 'Active' AND IsArchived = 0 " +
                    "AND SessionAt > DATEADD(day, -" + StoreInfo.SessionDays + ", GETDATE()) " +
                    "AND (LockedUntil IS NULL OR LockedUntil < GETDATE())",
                    Db.P("@id", userId), Db.P("@h", HashOf(token)));
                if (t.Rows.Count == 0) { Forget(0); return false; }

                DataRow r = t.Rows[0];
                UserRole role = string.Equals(Convert.ToString(r["Role"]), "Admin", StringComparison.OrdinalIgnoreCase)
                    ? UserRole.Admin : UserRole.Staff;
                Session.SignIn(userId, role, Convert.ToString(r["Username"]), Convert.ToString(r["FullName"]));
                Repo.Log(userId, "Login", Session.Username + " (" + role + ", resumed)");
                Db.Execute("UPDATE Users SET SessionAt = GETDATE() WHERE UserID = @id", Db.P("@id", userId));
                try { Repo.FixProductStatuses(); } catch (Exception) { }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
