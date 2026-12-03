using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace BakBakProject
{
    /// <summary>All database queries and changes used by the screens.</summary>
    internal static class Repo
    {
        // "Original" + "2pcs" shown as one text in reports
        private const string ProductLabel =
            "p.Name + CASE WHEN p.SizeOrVariant IS NULL THEN '' ELSE ' (' + p.SizeOrVariant + ')' END";

        private static DataRow First(DataTable t)
        {
            return t.Rows.Count > 0 ? t.Rows[0] : null;
        }

        // =====================================================================
        // Activity log
        // =====================================================================

        /// <summary>Records who did what. Never throws: a logging problem must not stop real work.</summary>
        public static void Log(int? userId, string action, string detail)
        {
            try
            {
                if (detail != null && detail.Length > 300) detail = detail.Substring(0, 300);
                Db.Execute("INSERT INTO ActivityLog (UserID, Action, Detail) VALUES (@u, @a, @d)",
                    Db.P("@u", userId), Db.P("@a", action), Db.P("@d", detail));
            }
            catch (Exception)
            {
            }
        }

        public static void Log(string action, string detail)
        {
            Log(Session.UserId == 0 ? (int?)null : Session.UserId, action, detail);
        }

        public static DataTable UserNames()
        {
            return Db.Query("SELECT UserID, FullName FROM Users ORDER BY FullName");
        }

        public static DataTable ReportActivity(DateTime? from = null, DateTime? to = null)
        {
            return Db.Query(
                "SELECT TOP (3000) a.CreatedAt AS [When], ISNULL(u.FullName, '(not signed in)') AS [User], " +
                "a.Action AS [Action], ISNULL(a.Detail, '') AS [Detail] " +
                "FROM ActivityLog a LEFT JOIN Users u ON u.UserID = a.UserID " +
                "WHERE (@from IS NULL OR a.CreatedAt >= @from) AND (@to IS NULL OR a.CreatedAt < DATEADD(day, 1, @to)) " +
                "ORDER BY a.LogID DESC",
                Db.P("@from", from), Db.P("@to", to));
        }

        // =====================================================================
        // Products
        // =====================================================================

        private const string ProductSelect =
            "p.ProductID, p.ProductCode, p.Name, p.SizeOrVariant, c.CategoryName, s.Name AS SupplierName, p.UnitPrice, p.CurrentStock, p.MinimumStockThreshold, p.Status " +
            "FROM Products p " +
            "JOIN Categories c ON c.CategoryID = p.CategoryID " +
            "JOIN Suppliers s ON s.SupplierID = p.SupplierID ";

        public static DataTable Products(string search)
        {
            return Db.Query(
                "SELECT " + ProductSelect +
                "WHERE p.IsArchived = 0 AND (p.ProductCode LIKE @q OR p.Name LIKE @q OR p.SizeOrVariant LIKE @q OR c.CategoryName LIKE @q) " +
                "ORDER BY p.ProductID",
                Db.P("@q", Db.Like(search)));
        }

        public static DataTable RecentProducts(int count)
        {
            return Db.Query("SELECT TOP (@n) " + ProductSelect + "WHERE p.IsArchived = 0 ORDER BY p.ProductID DESC",
                Db.P("@n", count));
        }

        public static DataRow Product(int id)
        {
            return First(Db.Query("SELECT * FROM Products WHERE ProductID = @id", Db.P("@id", id)));
        }

        /// <summary>Saves the product and records any stock change in the stock log.</summary>
        public static void SaveProduct(int? id, string code, string name, string variant,
            int categoryId, int supplierId, decimal price, int stock, int minStock,
            DateTime? expiry, string status, int? originalStock = null)
        {
            // If the stock box was not changed, don't overwrite the stock: orders may have sold items while the
            // dialog was open, and writing the old number back would undo them.
            bool keepStock = id.HasValue && originalStock.HasValue && stock == originalStock.Value;

            int oldStock = 0;
            if (id.HasValue)
            {
                object o = Db.Scalar("SELECT CurrentStock FROM Products WHERE ProductID = @id", Db.P("@id", id.Value));
                if (o != null && o != DBNull.Value) oldStock = Convert.ToInt32(o);
            }

            if (status != "Discontinued") status = stock > 0 ? "Available" : "Out of Stock";   // status follows stock
            SaveProductCore(id, code, name, variant, categoryId, supplierId, price, keepStock ? (int?)null : stock, minStock, expiry, status);

            LogProductSaved(id.HasValue, code, name);

            int delta = keepStock ? 0 : stock - oldStock;
            if (delta == 0) return;

            int productId = id.HasValue
                ? id.Value
                : Convert.ToInt32(Db.Scalar("SELECT ProductID FROM Products WHERE ProductCode = @c", Db.P("@c", code)));
            Db.Execute("INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)",
                Db.P("@p", productId), Db.P("@q", delta),
                Db.P("@r", id.HasValue ? "Manual edit" : "Initial stock"), Db.P("@u", Session.UserId));
        }

        private static void LogProductSaved(bool edited, string code, string name)
        {
            Log(edited ? "Product edited" : "Product added", code + " " + name);
        }

        private static void SaveProductCore(int? id, string code, string name, string variant,
            int categoryId, int supplierId, decimal price, int? stock, int minStock,
            DateTime? expiry, string status)
        {
            // stock == null: leave CurrentStock as it is in the database and work the status out from that
            string sql = id.HasValue
                ? "UPDATE Products SET ProductCode=@code, Name=@name, SizeOrVariant=@variant, CategoryID=@cat, " +
                  "SupplierID=@sup, UnitPrice=@price, CurrentStock=ISNULL(@stock, CurrentStock), MinimumStockThreshold=@min, " +
                  "ExpirationDate=@exp, Status=CASE WHEN @status = 'Discontinued' THEN 'Discontinued' " +
                  "WHEN ISNULL(@stock, CurrentStock) > 0 THEN 'Available' ELSE 'Out of Stock' END WHERE ProductID=@id"
                : "INSERT INTO Products (ProductCode, Name, SizeOrVariant, CategoryID, SupplierID, UnitPrice, " +
                  "CurrentStock, MinimumStockThreshold, ExpirationDate, Status) " +
                  "VALUES (@code, @name, @variant, @cat, @sup, @price, @stock, @min, @exp, @status)";

            Db.Execute(sql,
                Db.P("@id", id), Db.P("@code", code), Db.P("@name", name), Db.P("@variant", variant),
                Db.P("@cat", categoryId), Db.P("@sup", supplierId), Db.P("@price", price),
                new SqlParameter("@stock", SqlDbType.Int) { Value = stock.HasValue ? (object)stock.Value : DBNull.Value },
                Db.P("@min", minStock),
                new SqlParameter("@exp", SqlDbType.Date) { Value = expiry.HasValue ? (object)expiry.Value.Date : DBNull.Value },
                Db.P("@status", status));
        }

        /// <summary>Adds delivered stock (and puts an Out of Stock item back on sale). Logged.</summary>
        public static void Restock(int productId, int qty, string note, int userId)
        {
            Db.InTransaction<int>((conn, tx) =>
            {
                using (var cmd = new SqlCommand(
                    "UPDATE Products SET CurrentStock = CurrentStock + @q, " +
                    "Status = CASE WHEN Status = 'Out of Stock' THEN 'Available' ELSE Status END " +
                    "WHERE ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)", conn, tx))
                {
                    string reason = "Restock" + (string.IsNullOrWhiteSpace(note) ? "" : ": " + note.Trim());
                    if (reason.Length > 100) reason = reason.Substring(0, 100);
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@r", reason));
                    cmd.Parameters.Add(Db.P("@u", userId));
                    cmd.ExecuteNonQuery();
                }
                return 0;
            });
            DataRow pr = Product(productId);
            Log("Restock", (pr == null ? "#" + productId : Ui.ProductName(pr["Name"], pr["SizeOrVariant"])) + " +" + qty);
        }

        /// <summary>"Delete" = archive: the row stays in the database (sales and stock history keep it) and can be restored.</summary>
        public static void ArchiveProduct(int id)
        {
            DataRow pr = Product(id);
            Db.Execute("UPDATE Products SET IsArchived = 1, ArchivedAt = GETDATE(), ArchivedBy = @u WHERE ProductID = @id",
                Db.P("@u", Actor), Db.P("@id", id));
            if (pr != null) Log("Product archived", Convert.ToString(pr["ProductCode"]) + " " + Ui.ProductName(pr["Name"], pr["SizeOrVariant"]));
        }

        public static void RestoreProduct(int id)
        {
            DataRow pr = Product(id);
            if (pr == null) return;
            if (Db.Count("SELECT COUNT(*) FROM Categories WHERE CategoryID = @c AND IsArchived = 1", Db.P("@c", pr["CategoryID"])) > 0)
                throw new InvalidOperationException("Its category is archived. Restore the category first.");
            if (Db.Count("SELECT COUNT(*) FROM Suppliers WHERE SupplierID = @s AND IsArchived = 1", Db.P("@s", pr["SupplierID"])) > 0)
                throw new InvalidOperationException("Its supplier is archived. Restore the supplier first.");

            Db.Execute("UPDATE Products SET IsArchived = 0, ArchivedAt = NULL, ArchivedBy = NULL WHERE ProductID = @id", Db.P("@id", id));
            Log("Product restored", Convert.ToString(pr["ProductCode"]) + " " + Ui.ProductName(pr["Name"], pr["SizeOrVariant"]));
        }

        public static void SetProductStatus(int id, string status)
        {
            Db.Execute("UPDATE Products SET Status = @s WHERE ProductID = @id",
                Db.P("@s", status), Db.P("@id", id));
            DataRow pr = Product(id);
            Log("Product status", (pr == null ? "#" + id : Ui.ProductName(pr["Name"], pr["SizeOrVariant"])) + " -> " + status);
        }

        public static void UpdatePrice(int productId, decimal price)
        {
            DataRow pr = Product(productId);
            Db.Execute("UPDATE Products SET UnitPrice = @p WHERE ProductID = @id",
                Db.P("@p", price), Db.P("@id", productId));
            if (pr != null)
                Log("Price change", Ui.ProductName(pr["Name"], pr["SizeOrVariant"]) + ": " +
                    Ui.Peso(Convert.ToDecimal(pr["UnitPrice"])) + " -> " + Ui.Peso(price));
        }

        /// <summary>Repairs any product whose status contradicts its stock (stock > 0 is never Out of Stock). Discontinued is left alone.</summary>
        public static void FixProductStatuses()
        {
            Db.Execute("UPDATE Products SET Status = 'Available' WHERE Status = 'Out of Stock' AND CurrentStock > 0");
            Db.Execute("UPDATE Products SET Status = 'Out of Stock' WHERE Status = 'Available' AND CurrentStock <= 0");
        }

        /// <summary>Everything the menu screens need to show a price and stock.</summary>
        public static DataTable MenuProducts()
        {
            return Db.Query(
                "SELECT p.ProductID, p.ProductCode, p.Name, p.SizeOrVariant, p.UnitPrice, p.CurrentStock, p.MinimumStockThreshold, p.Status, " +
                "c.CategoryCode, c.CategoryName " +
                "FROM Products p JOIN Categories c ON c.CategoryID = p.CategoryID WHERE p.IsArchived = 0");
        }

        // =====================================================================
        // Categories
        // =====================================================================

        public static DataTable Categories(string search)
        {
            return Db.Query(
                "SELECT CategoryID, CategoryCode, CategoryName FROM Categories " +
                "WHERE IsArchived = 0 AND (CategoryCode LIKE @q OR CategoryName LIKE @q) ORDER BY CategoryID",
                Db.P("@q", Db.Like(search)));
        }

        public static DataRow Category(int id)
        {
            return First(Db.Query("SELECT * FROM Categories WHERE CategoryID = @id", Db.P("@id", id)));
        }

        public static void SaveCategory(int? id, string code, string name)
        {
            string sql = id.HasValue
                ? "UPDATE Categories SET CategoryCode=@code, CategoryName=@name WHERE CategoryID=@id"
                : "INSERT INTO Categories (CategoryCode, CategoryName) VALUES (@code, @name)";
            Db.Execute(sql, Db.P("@id", id), Db.P("@code", code), Db.P("@name", name));
        }

        public static int ProductCountInCategory(int id)
        {
            return Db.Count("SELECT COUNT(*) FROM Products WHERE IsArchived = 0 AND CategoryID = @id", Db.P("@id", id));
        }

        /// <summary>Archives the category and the products in it.</summary>
        public static void ArchiveCategory(int id)
        {
            DataRow row = Category(id);
            Db.Execute(
                "SET XACT_ABORT ON; BEGIN TRAN; " +
                "UPDATE Products SET IsArchived = 1, ArchivedAt = GETDATE(), ArchivedBy = @u WHERE CategoryID = @id AND IsArchived = 0; " +
                "UPDATE Categories SET IsArchived = 1, ArchivedAt = GETDATE(), ArchivedBy = @u WHERE CategoryID = @id; " +
                "COMMIT;",
                Db.P("@u", Actor), Db.P("@id", id));
            if (row != null) Log("Category archived", Convert.ToString(row["CategoryName"]));
        }

        public static void RestoreCategory(int id)
        {
            DataRow row = Category(id);
            Db.Execute("UPDATE Categories SET IsArchived = 0, ArchivedAt = NULL, ArchivedBy = NULL WHERE CategoryID = @id", Db.P("@id", id));
            if (row != null) Log("Category restored", Convert.ToString(row["CategoryName"]));
        }

        // =====================================================================
        // Suppliers
        // =====================================================================

        public static DataTable Suppliers(string search)
        {
            return Db.Query(
                "SELECT SupplierID, SupplierCode, Name, ContactPerson, ContactNumber, City FROM Suppliers " +
                "WHERE IsArchived = 0 AND (SupplierCode LIKE @q OR Name LIKE @q OR ContactPerson LIKE @q OR City LIKE @q) " +
                "ORDER BY SupplierID",
                Db.P("@q", Db.Like(search)));
        }

        public static DataRow Supplier(int id)
        {
            return First(Db.Query("SELECT * FROM Suppliers WHERE SupplierID = @id", Db.P("@id", id)));
        }

        public static void SaveSupplier(int? id, string code, string name, string contact, string number, string city)
        {
            string sql = id.HasValue
                ? "UPDATE Suppliers SET SupplierCode=@code, Name=@name, ContactPerson=@contact, " +
                  "ContactNumber=@number, City=@city WHERE SupplierID=@id"
                : "INSERT INTO Suppliers (SupplierCode, Name, ContactPerson, ContactNumber, City) " +
                  "VALUES (@code, @name, @contact, @number, @city)";
            Db.Execute(sql, Db.P("@id", id), Db.P("@code", code), Db.P("@name", name),
                Db.P("@contact", contact), Db.P("@number", number), Db.P("@city", city));
        }

        public static int ProductCountForSupplier(int id)
        {
            return Db.Count("SELECT COUNT(*) FROM Products WHERE IsArchived = 0 AND SupplierID = @id", Db.P("@id", id));
        }

        /// <summary>Archives a supplier that no active product uses any more.</summary>
        public static void ArchiveSupplier(int id)
        {
            int products = ProductCountForSupplier(id);
            if (products > 0)
                throw new InvalidOperationException("This supplier still has " + products +
                    " active product(s). Archive them or give them another supplier first.");

            DataRow row = Supplier(id);
            Db.Execute("UPDATE Suppliers SET IsArchived = 1, ArchivedAt = GETDATE(), ArchivedBy = @u WHERE SupplierID = @id",
                Db.P("@u", Actor), Db.P("@id", id));
            if (row != null) Log("Supplier archived", Convert.ToString(row["Name"]));
        }

        public static void RestoreSupplier(int id)
        {
            DataRow row = Supplier(id);
            Db.Execute("UPDATE Suppliers SET IsArchived = 0, ArchivedAt = NULL, ArchivedBy = NULL WHERE SupplierID = @id", Db.P("@id", id));
            if (row != null) Log("Supplier restored", Convert.ToString(row["Name"]));
        }

        // =====================================================================
        // Users
        // =====================================================================

        public static DataTable Users(string search)
        {
            return Db.Query(
                "SELECT UserID, FullName, Username, Role, Status FROM Users " +
                "WHERE IsArchived = 0 AND (FullName LIKE @q OR Username LIKE @q OR Role LIKE @q) ORDER BY UserID",
                Db.P("@q", Db.Like(search)));
        }

        public static DataRow User(int id)
        {
            return First(Db.Query("SELECT UserID, FullName, Username, Role, Status FROM Users WHERE UserID = @id",
                Db.P("@id", id)));
        }

        /// <summary>Pass passwordHash = null to keep the current password.</summary>
        public static void SaveUser(int? id, string fullName, string username, string passwordHash,
                                    string role, string status)
        {
            SaveUserCore(id, fullName, username, passwordHash, role, status);
            Log(id.HasValue ? "User edited" : "User added", username + " (" + role + ", " + status + ")" +
                (id.HasValue && passwordHash != null ? ", password changed" : ""));
        }

        /// <summary>Changes the signed-in person's own password after checking the current one.</summary>
        public static bool ChangeOwnPassword(int userId, string current, string newPassword)
        {
            DataTable t = Db.Query("SELECT PasswordHash FROM Users WHERE UserID = @id", Db.P("@id", userId));
            if (t.Rows.Count == 0) return false;
            if (!PasswordHasher.Verify(current, Convert.ToString(t.Rows[0]["PasswordHash"]))) return false;
            Db.Execute("UPDATE Users SET PasswordHash = @p, SessionHash = NULL, SessionAt = NULL WHERE UserID = @id",
                Db.P("@p", PasswordHasher.Hash(newPassword)), Db.P("@id", userId));
            Log(userId, "Password changed", "Own password");
            return true;
        }

        private static void SaveUserCore(int? id, string fullName, string username, string passwordHash,
                                         string role, string status)
        {
            if (id.HasValue)
            {
                if (passwordHash == null)
                    Db.Execute("UPDATE Users SET FullName=@n, Username=@u, Role=@r, Status=@s WHERE UserID=@id",
                        Db.P("@n", fullName), Db.P("@u", username), Db.P("@r", role),
                        Db.P("@s", status), Db.P("@id", id.Value));
                else
                    Db.Execute("UPDATE Users SET FullName=@n, Username=@u, PasswordHash=@p, Role=@r, Status=@s, SessionHash=NULL, SessionAt=NULL WHERE UserID=@id",
                        Db.P("@n", fullName), Db.P("@u", username), Db.P("@p", passwordHash),
                        Db.P("@r", role), Db.P("@s", status), Db.P("@id", id.Value));
            }
            else
            {
                Db.Execute("INSERT INTO Users (FullName, Username, PasswordHash, Role, Status) VALUES (@n, @u, @p, @r, @s)",
                    Db.P("@n", fullName), Db.P("@u", username), Db.P("@p", passwordHash),
                    Db.P("@r", role), Db.P("@s", status));
            }
        }

        public static int ActiveAdminCount(int excludingUserId)
        {
            return Db.Count("SELECT COUNT(*) FROM Users WHERE Role='Admin' AND Status='Active' AND IsArchived = 0 AND UserID <> @id",
                Db.P("@id", excludingUserId));
        }

        public static void SetUserStatus(int id, string status)
        {
            Db.Execute("UPDATE Users SET Status = @s WHERE UserID = @id", Db.P("@s", status), Db.P("@id", id));
            DataRow row = User(id);
            Log("User status", (row == null ? "#" + id : Convert.ToString(row["Username"])) + " -> " + status);
        }

        /// <summary>Archived users can't sign in, but their orders and log entries keep their name.</summary>
        public static void ArchiveUser(int id)
        {
            DataRow row = User(id);
            Db.Execute("UPDATE Users SET IsArchived = 1, ArchivedAt = GETDATE(), ArchivedBy = @u WHERE UserID = @id",
                Db.P("@u", Actor), Db.P("@id", id));
            if (row != null) Log("User archived", Convert.ToString(row["Username"]));
        }

        public static void RestoreUser(int id)
        {
            DataRow row = User(id);
            Db.Execute("UPDATE Users SET IsArchived = 0, ArchivedAt = NULL, ArchivedBy = NULL WHERE UserID = @id", Db.P("@id", id));
            if (row != null) Log("User restored", Convert.ToString(row["Username"]));
        }

        // =====================================================================
        // Archive (what "delete" really does)
        // =====================================================================

        private static int? Actor
        {
            get { return Session.UserId == 0 ? (int?)null : Session.UserId; }
        }

        /// <summary>Archived rows of one kind: Products, Suppliers, Users or Categories. Columns: ID, Code, Name, Info, ArchivedAt, ArchivedBy.</summary>
        public static DataTable Archived(string kind)
        {
            switch (kind)
            {
                case "Products":
                    return Db.Query(
                        "SELECT p.ProductID AS ID, p.ProductCode AS Code, " + ProductLabel + " AS Name, c.CategoryName AS Info, " +
                        "p.ArchivedAt, ISNULL(u.FullName, '') AS ArchivedBy " +
                        "FROM Products p JOIN Categories c ON c.CategoryID = p.CategoryID " +
                        "LEFT JOIN Users u ON u.UserID = p.ArchivedBy WHERE p.IsArchived = 1 ORDER BY p.ArchivedAt DESC");
                case "Suppliers":
                    return Db.Query(
                        "SELECT s.SupplierID AS ID, s.SupplierCode AS Code, s.Name AS Name, ISNULL(s.City, '') AS Info, " +
                        "s.ArchivedAt, ISNULL(u.FullName, '') AS ArchivedBy " +
                        "FROM Suppliers s LEFT JOIN Users u ON u.UserID = s.ArchivedBy WHERE s.IsArchived = 1 ORDER BY s.ArchivedAt DESC");
                case "Users":
                    return Db.Query(
                        "SELECT x.UserID AS ID, x.Username AS Code, x.FullName AS Name, x.Role AS Info, " +
                        "x.ArchivedAt, ISNULL(u.FullName, '') AS ArchivedBy " +
                        "FROM Users x LEFT JOIN Users u ON u.UserID = x.ArchivedBy WHERE x.IsArchived = 1 ORDER BY x.ArchivedAt DESC");
                default:
                    return Db.Query(
                        "SELECT c.CategoryID AS ID, c.CategoryCode AS Code, c.CategoryName AS Name, '' AS Info, " +
                        "c.ArchivedAt, ISNULL(u.FullName, '') AS ArchivedBy " +
                        "FROM Categories c LEFT JOIN Users u ON u.UserID = c.ArchivedBy WHERE c.IsArchived = 1 ORDER BY c.ArchivedAt DESC");
            }
        }

        public static void Restore(string kind, int id)
        {
            switch (kind)
            {
                case "Products": RestoreProduct(id); break;
                case "Suppliers": RestoreSupplier(id); break;
                case "Users": RestoreUser(id); break;
                default: RestoreCategory(id); break;
            }
        }

        // =====================================================================
        // Codes (PRD-072, CAT-011, SUP-04 ...)
        // =====================================================================

        public static string NextCode(string table, string column, string prefix, int pad)
        {
            object o = Db.Scalar(
                "SELECT MAX(TRY_CAST(SUBSTRING(" + column + ", @n, 20) AS INT)) FROM " + table +
                " WHERE " + column + " LIKE @like",
                Db.P("@n", prefix.Length + 1), Db.P("@like", prefix + "%"));
            int next = ((o == null || o == DBNull.Value) ? 0 : Convert.ToInt32(o)) + 1;
            return prefix + next.ToString(new string('0', pad));
        }

        // =====================================================================
        // Dashboard
        // =====================================================================

        public static DataTable LowStock()
        {
            return Db.Query("SELECT ProductID, ProductCode, Name, SizeOrVariant, CurrentStock FROM vw_LowStockAlerts " +
                "WHERE ProductID IN (SELECT ProductID FROM Products WHERE IsArchived = 0) ORDER BY CurrentStock");
        }

        public static DataTable ExpiringSoon()
        {
            return Db.Query("SELECT ProductID, ProductCode, Name, SizeOrVariant, ExpirationDate FROM vw_ExpiryReminders " +
                "WHERE ProductID IN (SELECT ProductID FROM Products WHERE IsArchived = 0) ORDER BY ExpirationDate");
        }

        // =====================================================================
        // Reports
        // =====================================================================

        private const string ReportJoins =
            "FROM Products p " +
            "JOIN Categories c ON c.CategoryID = p.CategoryID " +
            "JOIN Suppliers s ON s.SupplierID = p.SupplierID ";

        private const string ReportFilter =
            "(@cat IS NULL OR p.CategoryID = @cat) AND (@sup IS NULL OR p.SupplierID = @sup) ";

        private const string ReportColumns =
            "SELECT p.ProductCode AS [Code], " + ProductLabel + " AS [Product], c.CategoryName AS [Category], " +
            "s.Name AS [Supplier], p.UnitPrice AS [Unit Price], p.CurrentStock AS [Stock], " +
            "p.MinimumStockThreshold AS [Min Stock], p.ExpirationDate AS [Expires], p.Status AS [Status] ";

        public static DataTable ReportProducts(int? cat, int? sup)
        {
            return Db.Query(
                ReportColumns + ReportJoins + "WHERE p.IsArchived = 0 AND " + ReportFilter +
                "ORDER BY c.CategoryName, p.Name, p.SizeOrVariant",
                Db.P("@cat", cat), Db.P("@sup", sup));
        }

        public static DataTable ReportLowStock(int? cat, int? sup)
        {
            return Db.Query(
                ReportColumns + ReportJoins + "WHERE p.IsArchived = 0 AND " + ReportFilter +
                "AND p.CurrentStock <= p.MinimumStockThreshold AND p.Status = 'Available' " +
                "ORDER BY p.CurrentStock, p.Name",
                Db.P("@cat", cat), Db.P("@sup", sup));
        }

        public static DataTable ReportExpiring(int? cat, int? sup)
        {
            return Db.Query(
                ReportColumns + ReportJoins + "WHERE p.IsArchived = 0 AND " + ReportFilter +
                "AND p.ExpirationDate IS NOT NULL AND p.ExpirationDate <= DATEADD(day, 30, GETDATE()) " +
                "AND p.ExpirationDate >= CAST(GETDATE() AS DATE) " +
                "ORDER BY p.ExpirationDate, p.Name",
                Db.P("@cat", cat), Db.P("@sup", sup));
        }

        public static DataTable ReportSalesByDay(DateTime? from = null, DateTime? to = null, int? user = null)
        {
            return Db.Query(
                "SELECT CAST(OrderDate AS DATE) AS [Date], COUNT(*) AS [Orders], SUM(TotalAmount) AS [Revenue], " +
                "SUM(DiscountAmount) AS [Discounts], SUM(RefundedAmount) AS [Refunded] " +
                "FROM Orders WHERE Status = 'Completed' " +
                "AND (@from IS NULL OR OrderDate >= @from) AND (@to IS NULL OR OrderDate < DATEADD(day, 1, @to)) " +
                "AND (@usr IS NULL OR UserID = @usr) " +
                "GROUP BY CAST(OrderDate AS DATE) ORDER BY CAST(OrderDate AS DATE) DESC",
                Db.P("@from", from), Db.P("@to", to), Db.P("@usr", user));
        }

        public static DataTable ReportSalesByCashier(DateTime? from = null, DateTime? to = null)
        {
            return Db.Query(
                "SELECT u.FullName AS [Cashier], " +
                "SUM(CASE WHEN o.Status = 'Completed' THEN 1 ELSE 0 END) AS [Orders], " +
                "ISNULL(SUM(CASE WHEN o.Status = 'Completed' THEN o.TotalAmount END), 0) AS [Revenue], " +
                "ISNULL(SUM(CASE WHEN o.Status = 'Completed' THEN o.DiscountAmount END), 0) AS [Discounts], " +
                "SUM(CASE WHEN o.Status = 'Voided' THEN 1 ELSE 0 END) AS [Voided] " +
                "FROM Orders o JOIN Users u ON u.UserID = o.UserID " +
                "WHERE (@from IS NULL OR o.OrderDate >= @from) AND (@to IS NULL OR o.OrderDate < DATEADD(day, 1, @to)) " +
                "GROUP BY u.FullName " +
                "ORDER BY ISNULL(SUM(CASE WHEN o.Status = 'Completed' THEN o.TotalAmount END), 0) DESC",
                Db.P("@from", from), Db.P("@to", to));
        }

        public static DataTable ReportStockLog(int? cat, int? sup, DateTime? from = null, DateTime? to = null)
        {
            return Db.Query(
                "SELECT l.CreatedAt AS [When], p.ProductCode AS [Code], " + ProductLabel + " AS [Product], " +
                "l.ChangeQty AS [Change], l.Reason AS [Reason], ISNULL(u.FullName, '') AS [By] " +
                "FROM StockLog l JOIN Products p ON p.ProductID = l.ProductID " +
                "LEFT JOIN Users u ON u.UserID = l.UserID " +
                "WHERE " + ReportFilter +
                "AND (@from IS NULL OR l.CreatedAt >= @from) AND (@to IS NULL OR l.CreatedAt < DATEADD(day, 1, @to)) " +
                "ORDER BY l.LogID DESC",
                Db.P("@cat", cat), Db.P("@sup", sup), Db.P("@from", from), Db.P("@to", to));
        }

        public static DataTable ReportWastage(int? cat, int? sup, DateTime? from = null, DateTime? to = null)
        {
            return Db.Query(
                "SELECT l.CreatedAt AS [When], p.ProductCode AS [Code], " + ProductLabel + " AS [Product], " +
                "-l.ChangeQty AS [Qty], -l.ChangeQty * p.UnitPrice AS [Value], l.Reason AS [Reason], " +
                "ISNULL(u.FullName, '') AS [By] " +
                "FROM StockLog l JOIN Products p ON p.ProductID = l.ProductID " +
                "LEFT JOIN Users u ON u.UserID = l.UserID " +
                "WHERE l.Reason LIKE 'Wastage%' AND " + ReportFilter +
                "AND (@from IS NULL OR l.CreatedAt >= @from) AND (@to IS NULL OR l.CreatedAt < DATEADD(day, 1, @to)) " +
                "ORDER BY l.LogID DESC",
                Db.P("@cat", cat), Db.P("@sup", sup), Db.P("@from", from), Db.P("@to", to));
        }

        /// <summary>Low-stock items grouped by supplier with a suggested order quantity (back up to twice the minimum).</summary>
        public static DataTable ReportReorder(int? cat, int? sup)
        {
            return Db.Query(
                "SELECT s.Name AS [Supplier], p.ProductCode AS [Code], " + ProductLabel + " AS [Product], " +
                "p.CurrentStock AS [In Stock], p.MinimumStockThreshold AS [Min Stock], " +
                "CASE WHEN p.MinimumStockThreshold * 2 - p.CurrentStock < 1 THEN 1 " +
                "     ELSE p.MinimumStockThreshold * 2 - p.CurrentStock END AS [Suggested Order] " +
                ReportJoins + "WHERE p.IsArchived = 0 AND " + ReportFilter +
                "AND p.CurrentStock <= p.MinimumStockThreshold AND p.Status <> 'Discontinued' " +
                "ORDER BY s.Name, p.Name",
                Db.P("@cat", cat), Db.P("@sup", sup));
        }

        public static DataTable ReportSalesByProduct(int? cat, int? sup, DateTime? from = null, DateTime? to = null, int? user = null)
        {
            return Db.Query(
                "SELECT p.ProductCode AS [Code], " + ProductLabel + " AS [Product], c.CategoryName AS [Category], " +
                "SUM(d.Quantity - d.RefundedQty) AS [Units Sold], SUM(d.Subtotal - d.RefundedQty * d.Price) AS [Revenue] " +
                "FROM OrderDetails d JOIN Products p ON p.ProductID = d.ProductID " +
                "JOIN Categories c ON c.CategoryID = p.CategoryID " +
                "JOIN Suppliers s ON s.SupplierID = p.SupplierID " +
                "JOIN Orders o ON o.OrderID = d.OrderID " +
                "WHERE " + ReportFilter + "AND o.Status = 'Completed' " +
                "AND (@from IS NULL OR o.OrderDate >= @from) AND (@to IS NULL OR o.OrderDate < DATEADD(day, 1, @to)) " +
                "AND (@usr IS NULL OR o.UserID = @usr) " +
                "GROUP BY p.ProductCode, p.Name, p.SizeOrVariant, c.CategoryName " +
                "ORDER BY SUM(d.Subtotal - d.RefundedQty * d.Price) DESC",
                Db.P("@cat", cat), Db.P("@sup", sup), Db.P("@from", from), Db.P("@to", to), Db.P("@usr", user));
        }

        public static DataTable ReportDayClose(DateTime? from = null, DateTime? to = null)
        {
            return Db.Query(
                "SELECT c.CreatedAt AS [When], u.FullName AS [Closed By], c.OpeningFloat AS [Opening Float], " +
                "c.CashSales AS [Cash Sales], c.ExpectedCash AS [Expected], c.CountedCash AS [Counted], " +
                "c.CountedCash - c.ExpectedCash AS [Over / Short], ISNULL(c.Notes, '') AS [Notes] " +
                "FROM DayClose c LEFT JOIN Users u ON u.UserID = c.UserID " +
                "WHERE (@from IS NULL OR c.CreatedAt >= @from) AND (@to IS NULL OR c.CreatedAt < DATEADD(day, 1, @to)) " +
                "ORDER BY c.CloseID DESC",
                Db.P("@from", from), Db.P("@to", to));
        }

        // =====================================================================
        // Orders (staff)
        // =====================================================================

        public static DataTable TodaysOrders()
        {
            return Db.Query(
                "SELECT o.OrderID, o.OrderDate, o.OrderType, u.FullName, " +
                "(SELECT SUM(d.Quantity) FROM OrderDetails d WHERE d.OrderID = o.OrderID) AS Items, o.TotalAmount, " +
                "o.Status, ISNULL(o.PaymentMethod, '') AS PaymentMethod " +
                "FROM Orders o JOIN Users u ON u.UserID = o.UserID " +
                "WHERE o.OrderDate >= CAST(GETDATE() AS DATE) ORDER BY o.OrderID DESC");
        }

        public static DataRow OrderHeader(int orderId)
        {
            return First(Db.Query(
                "SELECT o.OrderID, o.OrderDate, o.OrderType, o.TotalAmount, o.Status, o.PaymentMethod, " +
                "o.AmountTendered, o.DiscountType, o.DiscountPercent, o.DiscountAmount, o.RefundedAmount, u.FullName " +
                "FROM Orders o JOIN Users u ON u.UserID = o.UserID WHERE o.OrderID = @id",
                Db.P("@id", orderId)));
        }

        /// <summary>
        /// Voids a completed order placed today: puts the stock back, logs it, marks the order
        /// Voided and takes it out of the daily summary. Throws InvalidOperationException if not allowed.
        /// </summary>
        public static void VoidOrder(int orderId, int userId, string reason = null)
        {
            Db.InTransaction<int>((conn, tx) =>
            {
                string status;
                bool isToday;
                decimal amount;
                using (var cmd = new SqlCommand(
                    "SELECT Status, TotalAmount, " +
                    "CASE WHEN OrderDate >= CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END " +
                    "FROM Orders WITH (UPDLOCK, ROWLOCK) WHERE OrderID = @id", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@id", orderId));
                    using (SqlDataReader rd = cmd.ExecuteReader())
                    {
                        if (!rd.Read()) throw new InvalidOperationException("Order not found.");
                        status = rd.GetString(0);
                        amount = rd.GetDecimal(1);
                        isToday = rd.GetInt32(2) == 1;
                    }
                }

                if (status != "Completed")
                    throw new InvalidOperationException("This order is already voided.");
                if (!isToday)
                    throw new InvalidOperationException("Only today's orders can be voided.");

                var lines = new List<KeyValuePair<int, int>>();   // product, qty
                using (var cmd = new SqlCommand("SELECT ProductID, Quantity FROM OrderDetails WHERE OrderID = @id", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@id", orderId));
                    using (SqlDataReader rd = cmd.ExecuteReader())
                        while (rd.Read())
                            lines.Add(new KeyValuePair<int, int>(rd.GetInt32(0), rd.GetInt32(1)));
                }

                foreach (KeyValuePair<int, int> l in lines)
                {
                    using (var cmd = new SqlCommand(
                        "UPDATE Products SET CurrentStock = CurrentStock + @q, " +
                        "Status = CASE WHEN Status = 'Out of Stock' THEN 'Available' ELSE Status END " +
                        "WHERE ProductID = @p", conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@q", l.Value));
                        cmd.Parameters.Add(Db.P("@p", l.Key));
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SqlCommand(
                        "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)", conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@p", l.Key));
                        cmd.Parameters.Add(Db.P("@q", l.Value));
                        cmd.Parameters.Add(Db.P("@r", "Void order #" + orderId));
                        cmd.Parameters.Add(Db.P("@u", userId));
                        cmd.ExecuteNonQuery();
                    }
                }

                using (var cmd = new SqlCommand(
                    "UPDATE Orders SET Status = 'Voided', VoidedAt = GETDATE(), VoidedBy = @u WHERE OrderID = @id", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@u", userId));
                    cmd.Parameters.Add(Db.P("@id", orderId));
                    cmd.ExecuteNonQuery();
                }

                using (var cmd = new SqlCommand(
                    "UPDATE DailySalesSummary SET TotalOrders = TotalOrders - 1, TotalRevenue = TotalRevenue - @a " +
                    "WHERE SummaryDate = CAST(GETDATE() AS DATE)", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@a", amount));
                    cmd.ExecuteNonQuery();
                }
                return 0;
            });
            Log(userId, "Order voided", "Order #" + orderId + (string.IsNullOrWhiteSpace(reason) ? "" : " - " + reason));
        }

        /// <summary>Lines of an order that still have something left to refund.</summary>
        public static DataTable RefundableLines(int orderId)
        {
            return Db.Query(
                "SELECT d.ProductID, p.Name, p.SizeOrVariant, d.Quantity, d.RefundedQty, d.Price " +
                "FROM OrderDetails d JOIN Products p ON p.ProductID = d.ProductID " +
                "WHERE d.OrderID = @id AND d.Quantity > d.RefundedQty ORDER BY d.OrderDetailID",
                Db.P("@id", orderId));
        }

        /// <summary>
        /// Refunds part of a completed order from today: stock goes back, the order total and the
        /// daily summary drop by the refunded amount (after any discount). Returns the money to give back.
        /// </summary>
        public static decimal RefundItem(int orderId, int productId, int qty, string reason, int userId)
        {
            decimal refund = Db.InTransaction<decimal>((conn, tx) =>
            {
                string status;
                bool isToday;
                decimal pct;
                using (var cmd = new SqlCommand(
                    "SELECT Status, ISNULL(DiscountPercent, 0), " +
                    "CASE WHEN OrderDate >= CAST(GETDATE() AS DATE) THEN 1 ELSE 0 END " +
                    "FROM Orders WITH (UPDLOCK, ROWLOCK) WHERE OrderID = @id", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@id", orderId));
                    using (SqlDataReader rd = cmd.ExecuteReader())
                    {
                        if (!rd.Read()) throw new InvalidOperationException("Order not found.");
                        status = rd.GetString(0);
                        pct = rd.GetDecimal(1);
                        isToday = rd.GetInt32(2) == 1;
                    }
                }
                if (status != "Completed") throw new InvalidOperationException("Only a completed order can be refunded.");
                if (!isToday) throw new InvalidOperationException("Only today's orders can be refunded.");

                int sold, refunded;
                decimal price;
                using (var cmd = new SqlCommand(
                    "SELECT Quantity, RefundedQty, Price FROM OrderDetails WITH (UPDLOCK, ROWLOCK) " +
                    "WHERE OrderID = @o AND ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@o", orderId));
                    cmd.Parameters.Add(Db.P("@p", productId));
                    using (SqlDataReader rd = cmd.ExecuteReader())
                    {
                        if (!rd.Read()) throw new InvalidOperationException("That item is not on this order.");
                        sold = rd.GetInt32(0);
                        refunded = rd.GetInt32(1);
                        price = rd.GetDecimal(2);
                    }
                }
                if (qty < 1 || qty > sold - refunded)
                    throw new InvalidOperationException("Only " + (sold - refunded) + " can still be refunded for that item.");

                decimal gross = price * qty;
                decimal amount = Math.Round(gross * (100m - pct) / 100m, 2, MidpointRounding.AwayFromZero);

                using (var cmd = new SqlCommand(
                    "UPDATE OrderDetails SET RefundedQty = RefundedQty + @q WHERE OrderID = @o AND ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@o", orderId));
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "UPDATE Orders SET TotalAmount = TotalAmount - @a, RefundedAmount = RefundedAmount + @a, " +
                    "DiscountAmount = CASE WHEN DiscountAmount - @d < 0 THEN 0 ELSE DiscountAmount - @d END " +
                    "WHERE OrderID = @id", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@a", amount));
                    cmd.Parameters.Add(Db.P("@d", gross - amount));
                    cmd.Parameters.Add(Db.P("@id", orderId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "UPDATE Products SET CurrentStock = CurrentStock + @q, " +
                    "Status = CASE WHEN Status = 'Out of Stock' THEN 'Available' ELSE Status END WHERE ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@r", "Refund order #" + orderId));
                    cmd.Parameters.Add(Db.P("@u", userId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "UPDATE DailySalesSummary SET TotalRevenue = TotalRevenue - @a WHERE SummaryDate = CAST(GETDATE() AS DATE)", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@a", amount));
                    cmd.ExecuteNonQuery();
                }
                return amount;
            });
            Log(userId, "Order refund", "Order #" + orderId + ": " + qty + " item(s), " + Ui.Peso(refund) +
                (string.IsNullOrWhiteSpace(reason) ? "" : " - " + reason));
            return refund;
        }

        /// <summary>Takes spoiled / expired / damaged stock out of inventory and logs why.</summary>
        public static void RecordWastage(int productId, int qty, string reason, int userId)
        {
            Db.InTransaction<int>((conn, tx) =>
            {
                int stock;
                using (var cmd = new SqlCommand(
                    "SELECT CurrentStock FROM Products WITH (UPDLOCK, ROWLOCK) WHERE ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@p", productId));
                    object o = cmd.ExecuteScalar();
                    if (o == null) throw new InvalidOperationException("Product not found.");
                    stock = Convert.ToInt32(o);
                }
                if (qty < 1 || qty > stock)
                    throw new InvalidOperationException("Only " + stock + " in stock, so at most " + stock + " can be written off.");

                using (var cmd = new SqlCommand(
                    "UPDATE Products SET CurrentStock = CurrentStock - @q, " +
                    "Status = CASE WHEN CurrentStock - @q <= 0 AND Status = 'Available' THEN 'Out of Stock' ELSE Status END " +
                    "WHERE ProductID = @p", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@q", qty));
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand(
                    "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)", conn, tx))
                {
                    string text = "Wastage: " + reason;
                    if (text.Length > 100) text = text.Substring(0, 100);
                    cmd.Parameters.Add(Db.P("@p", productId));
                    cmd.Parameters.Add(Db.P("@q", -qty));
                    cmd.Parameters.Add(Db.P("@r", text));
                    cmd.Parameters.Add(Db.P("@u", userId));
                    cmd.ExecuteNonQuery();
                }
                return 0;
            });
            Log(userId, "Wastage", "Product #" + productId + ": " + qty + " - " + reason);
        }

        // ----- end-of-day close -----

        /// <summary>Today's completed sales by payment method.</summary>
        public static DataTable TodayByMethod()
        {
            return Db.Query(
                "SELECT ISNULL(PaymentMethod, 'Cash') AS Method, COUNT(*) AS Orders, SUM(TotalAmount) AS Total " +
                "FROM Orders WHERE Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE) " +
                "GROUP BY ISNULL(PaymentMethod, 'Cash') ORDER BY ISNULL(PaymentMethod, 'Cash')");
        }

        public static DataRow TodayTotals()
        {
            return First(Db.Query(
                "SELECT " +
                "ISNULL((SELECT SUM(DiscountAmount) FROM Orders WHERE Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE)), 0) AS Discounts, " +
                "ISNULL((SELECT SUM(RefundedAmount) FROM Orders WHERE Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE)), 0) AS Refunds, " +
                "(SELECT COUNT(*) FROM Orders WHERE Status = 'Voided' AND OrderDate >= CAST(GETDATE() AS DATE)) AS VoidedCount, " +
                "ISNULL((SELECT SUM(TotalAmount) FROM Orders WHERE Status = 'Voided' AND OrderDate >= CAST(GETDATE() AS DATE)), 0) AS VoidedAmount"));
        }

        public static void SaveDayClose(int userId, decimal openingFloat, decimal cashSales,
                                        decimal expected, decimal counted, string notes)
        {
            Db.Execute(
                "INSERT INTO DayClose (UserID, OpeningFloat, CashSales, ExpectedCash, CountedCash, Notes) " +
                "VALUES (@u, @f, @c, @e, @k, @n)",
                Db.P("@u", userId), Db.P("@f", openingFloat), Db.P("@c", cashSales),
                Db.P("@e", expected), Db.P("@k", counted), Db.P("@n", string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()));
            Log(userId, "Day close", "Counted " + Ui.Peso(counted) + ", expected " + Ui.Peso(expected));
        }

        /// <summary>Best sellers over the last <paramref name="days"/> days (1 = today).</summary>
        public static DataTable TopSellers(int days, int count)
        {
            return Db.Query(
                "SELECT TOP (@n) " + ProductLabel + " AS Item, SUM(d.Quantity - d.RefundedQty) AS Qty " +
                "FROM OrderDetails d JOIN Orders o ON o.OrderID = d.OrderID " +
                "JOIN Products p ON p.ProductID = d.ProductID " +
                "WHERE o.Status = 'Completed' AND o.OrderDate >= DATEADD(day, -(@d - 1), CAST(GETDATE() AS DATE)) " +
                "GROUP BY p.Name, p.SizeOrVariant HAVING SUM(d.Quantity - d.RefundedQty) > 0 " +
                "ORDER BY SUM(d.Quantity - d.RefundedQty) DESC, p.Name",
                Db.P("@n", count), Db.P("@d", days));
        }

        public static DataTable OrderLines(int orderId)
        {
            return Db.Query(
                "SELECT p.Name, p.SizeOrVariant, d.Quantity, d.Price, d.Subtotal, d.Note, d.RefundedQty " +
                "FROM OrderDetails d JOIN Products p ON p.ProductID = d.ProductID " +
                "WHERE d.OrderID = @id ORDER BY d.OrderDetailID",
                Db.P("@id", orderId));
        }

        /// <summary>
        /// Saves the order and its lines in one transaction. Prices come from the database (not the
        /// cart) so a price change made in Settings is always respected. The existing trigger
        /// deducts the stock. Throws InvalidOperationException with a readable message when an item
        /// is sold out.
        /// </summary>
        public static int PlaceOrder(int userId, string orderType, IList<CartLine> lines,
                                     PaymentInfo pay, out decimal total)
        {
            if (pay.DiscountPct < 0 || pay.DiscountPct > 100)
                throw new InvalidOperationException("The discount must be between 0% and 100%.");
            decimal discount = 0;
            decimal grand = 0;

            int orderId = Db.InTransaction<int>((conn, tx) =>
            {
                var priced = new List<KeyValuePair<CartLine, decimal>>();

                foreach (CartLine line in lines)
                {
                    using (var cmd = new SqlCommand(
                        "SELECT UnitPrice, CurrentStock, Status FROM Products WITH (UPDLOCK, ROWLOCK) WHERE ProductID = @id AND IsArchived = 0",
                        conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@id", line.ProductId));
                        using (SqlDataReader rd = cmd.ExecuteReader())
                        {
                            if (!rd.Read())
                                throw new InvalidOperationException(line.Display + " is no longer on the menu.");

                            decimal price = rd.GetDecimal(0);
                            int stock = rd.GetInt32(1);
                            string status = rd.GetString(2);

                            if (status != "Available")
                                throw new InvalidOperationException(line.Display + " is not available (" + status + ").");
                            if (stock < line.Quantity)
                                throw new InvalidOperationException("Only " + stock + " left of " + line.Display + ".");

                            priced.Add(new KeyValuePair<CartLine, decimal>(line, price));
                        }
                    }
                }

                decimal subtotal = priced.Sum(p => p.Value * p.Key.Quantity);
                discount = Math.Round(subtotal * pay.DiscountPct / 100m, 2, MidpointRounding.AwayFromZero);
                grand = subtotal - discount;                      // what the customer pays
                decimal paid = pay.Method == "Cash" ? pay.Tendered : grand;

                if (paid < grand)
                    throw new InvalidOperationException(
                        "The total is now " + Ui.Peso(grand) + " (a price changed), which is more than the amount received.");

                int newId;
                using (var cmd = new SqlCommand(
                    "INSERT INTO Orders (OrderType, UserID, TotalAmount, PaymentMethod, AmountTendered, DiscountType, DiscountPercent, DiscountAmount) " +
                    "VALUES (@t, @u, @a, @pm, @tn, @dt, @dp, @da); " +
                    "SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@t", orderType));
                    cmd.Parameters.Add(Db.P("@u", userId));
                    cmd.Parameters.Add(Db.P("@a", grand));
                    cmd.Parameters.Add(Db.P("@pm", pay.Method));
                    cmd.Parameters.Add(Db.P("@tn", paid));
                    cmd.Parameters.Add(Db.P("@dt", pay.DiscountType));
                    cmd.Parameters.Add(Db.P("@dp", pay.DiscountPct > 0 ? (object)pay.DiscountPct : null));
                    cmd.Parameters.Add(Db.P("@da", discount));
                    newId = (int)cmd.ExecuteScalar();
                }

                foreach (KeyValuePair<CartLine, decimal> p in priced)
                {
                    using (var cmd = new SqlCommand(
                        "INSERT INTO OrderDetails (OrderID, ProductID, Quantity, Price, Subtotal, Note) " +
                        "VALUES (@o, @p, @q, @price, @sub, @note)", conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@o", newId));
                        cmd.Parameters.Add(Db.P("@p", p.Key.ProductId));
                        cmd.Parameters.Add(Db.P("@q", p.Key.Quantity));
                        cmd.Parameters.Add(Db.P("@price", p.Value));
                        cmd.Parameters.Add(Db.P("@sub", p.Value * p.Key.Quantity));
                        cmd.Parameters.Add(Db.P("@note", string.IsNullOrWhiteSpace(p.Key.Note) ? null : p.Key.Note.Trim()));
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SqlCommand(
                        "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, @r, @u)", conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@p", p.Key.ProductId));
                        cmd.Parameters.Add(Db.P("@q", -p.Key.Quantity));
                        cmd.Parameters.Add(Db.P("@r", "Sale #" + newId));
                        cmd.Parameters.Add(Db.P("@u", userId));
                        cmd.ExecuteNonQuery();
                    }
                }

                using (var cmd = new SqlCommand(
                    "MERGE DailySalesSummary WITH (HOLDLOCK) AS t " +
                    "USING (SELECT CAST(GETDATE() AS DATE) AS d) AS s ON t.SummaryDate = s.d " +
                    "WHEN MATCHED THEN UPDATE SET TotalOrders = t.TotalOrders + 1, TotalRevenue = t.TotalRevenue + @a " +
                    "WHEN NOT MATCHED THEN INSERT (SummaryDate, TotalOrders, TotalRevenue) VALUES (s.d, 1, @a);",
                    conn, tx))
                {
                    cmd.Parameters.Add(Db.P("@a", grand));
                    cmd.ExecuteNonQuery();
                }

                return newId;
            });

            total = grand;
            return orderId;
        }

        // =====================================================================
        // Staff profile
        // =====================================================================

        /// <summary>One person's orders today (completed / voided) and all-time completed orders.</summary>
        public static DataRow UserSummary(int userId)
        {
            return First(Db.Query(
                "SELECT " +
                "(SELECT COUNT(*) FROM Orders WHERE UserID = @u AND Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE)) AS OrdersToday, " +
                "(SELECT ISNULL(SUM(TotalAmount), 0) FROM Orders WHERE UserID = @u AND Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE)) AS SalesToday, " +
                "(SELECT COUNT(*) FROM Orders WHERE UserID = @u AND Status = 'Voided' AND OrderDate >= CAST(GETDATE() AS DATE)) AS VoidedToday, " +
                "(SELECT COUNT(*) FROM Orders WHERE UserID = @u AND Status = 'Completed') AS OrdersAllTime",
                Db.P("@u", userId)));
        }

        // =====================================================================
        // Forgot password (admin recovery key)
        // =====================================================================

        private const string KeyAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private static string NormalizeKey(string key)
        {
            return new string((key ?? "").Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        }

        public static bool HasRecoveryKey(int userId)
        {
            object o = Db.Scalar("SELECT RecoveryHash FROM Users WHERE UserID = @id", Db.P("@id", userId));
            return o != null && o != DBNull.Value && Convert.ToString(o).Length > 0;
        }

        /// <summary>Makes a new key (the old one stops working). Only its hash is stored; show the key once.</summary>
        public static string CreateRecoveryKey(int userId)
        {
            var bytes = new byte[16];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                rng.GetBytes(bytes);

            var raw = new System.Text.StringBuilder();
            foreach (byte b in bytes) raw.Append(KeyAlphabet[b % KeyAlphabet.Length]);
            string key = raw.ToString();

            Db.Execute("UPDATE Users SET RecoveryHash = @h WHERE UserID = @id",
                Db.P("@h", PasswordHasher.Hash(key)), Db.P("@id", userId));
            Log(userId, "Recovery key", "A new recovery key was created");

            return key.Substring(0, 4) + "-" + key.Substring(4, 4) + "-" + key.Substring(8, 4) + "-" + key.Substring(12, 4);
        }

        /// <summary>Sets a new password for an active user (admin or staff) who knows the recovery key. The key is then used up.</summary>
        public static bool ResetWithRecoveryKey(string username, string key, string newPassword)
        {
            DataTable t = Db.Query(
                "SELECT UserID, RecoveryHash FROM Users WHERE Username = @u AND Status = 'Active' AND IsArchived = 0",
                Db.P("@u", username));
            if (t.Rows.Count == 0) return false;

            int id = Convert.ToInt32(t.Rows[0]["UserID"]);
            string hash = t.Rows[0]["RecoveryHash"] == DBNull.Value ? "" : Convert.ToString(t.Rows[0]["RecoveryHash"]);
            if (hash.Length == 0 || !PasswordHasher.Verify(NormalizeKey(key), hash))
            {
                Log(id, "Password reset failed", username);
                return false;
            }

            Db.Execute("UPDATE Users SET PasswordHash = @p, RecoveryHash = NULL, SessionHash = NULL, SessionAt = NULL, FailedAttempts = 0, LockedUntil = NULL WHERE UserID = @id",
                Db.P("@p", PasswordHasher.Hash(newPassword)), Db.P("@id", id));
            Log(id, "Password reset", username + " used the recovery key");
            return true;
        }

        // =====================================================================
        // Dashboard: today's sales
        // =====================================================================

        public static DataRow TodaySales()
        {
            return First(Db.Query(
                "SELECT COUNT(*) AS Orders, ISNULL(SUM(TotalAmount), 0) AS Revenue " +
                "FROM Orders WHERE Status = 'Completed' AND OrderDate >= CAST(GETDATE() AS DATE)"));
        }

        public static DataTable TodayBestSellers(int count)
        {
            return Db.Query(
                "SELECT TOP (@n) " + ProductLabel + " AS Item, SUM(d.Quantity) AS Qty " +
                "FROM OrderDetails d JOIN Orders o ON o.OrderID = d.OrderID " +
                "JOIN Products p ON p.ProductID = d.ProductID " +
                "WHERE o.Status = 'Completed' AND o.OrderDate >= CAST(GETDATE() AS DATE) " +
                "GROUP BY p.Name, p.SizeOrVariant ORDER BY SUM(d.Quantity) DESC, p.Name",
                Db.P("@n", count));
        }

        // =====================================================================
        // Backup / restore
        // =====================================================================

        /// <summary>Folder SQL Server writes backups to by default, or null if it can't tell.</summary>
        public static string DefaultBackupFolder()
        {
            object o = Db.Scalar("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(500))");
            string path = (o == null || o == DBNull.Value) ? null : Convert.ToString(o);
            return string.IsNullOrWhiteSpace(path) ? null : path;
        }

        /// <summary>Writes a full backup. The path is on the SQL Server machine.</summary>
        public static void BackupDatabase(string path)
        {
            Db.ExecuteLong("BACKUP DATABASE [" + Db.DatabaseName.Replace("]", "]]") + "] TO DISK = @p WITH INIT, CHECKSUM; SELECT 1;",
                Db.P("@p", path));
            Log("Backup", path);
        }

        /// <summary>Replaces the whole database with the backup file. Everyone is disconnected.</summary>
        public static void RestoreDatabase(string path)
        {
            string name = "[" + Db.DatabaseName.Replace("]", "]]") + "]";
            // the log table lives in the database that is about to be replaced, so write the note first
            Log("Restore", path);

            Db.ExecuteOnMaster(
                "ALTER DATABASE " + name + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                "BEGIN TRY " +
                "RESTORE DATABASE " + name + " FROM DISK = @p WITH REPLACE; " +
                "END TRY BEGIN CATCH " +
                "ALTER DATABASE " + name + " SET MULTI_USER; THROW; END CATCH; " +
                "ALTER DATABASE " + name + " SET MULTI_USER;",
                Db.P("@p", path));
            SqlConnection.ClearAllPools();
        }

        // =====================================================================
        // CSV import
        // =====================================================================

        /// <summary>Adds many products in one all-or-nothing step. Returns how many were added.</summary>
        public static int ImportProducts(IList<ImportRow> rows, int userId)
        {
            int added = Db.InTransaction<int>((conn, tx) =>
            {
                foreach (ImportRow r in rows)
                {
                    int newId;
                    using (var cmd = new SqlCommand(
                        "INSERT INTO Products (ProductCode, Name, SizeOrVariant, CategoryID, SupplierID, UnitPrice, " +
                        "CurrentStock, MinimumStockThreshold, ExpirationDate, Status) " +
                        "VALUES (@code, @name, @variant, @cat, @sup, @price, @stock, @min, @exp, @status); " +
                        "SELECT CAST(SCOPE_IDENTITY() AS INT);", conn, tx))
                    {
                        cmd.Parameters.Add(Db.P("@code", r.Code));
                        cmd.Parameters.Add(Db.P("@name", r.Name));
                        cmd.Parameters.Add(Db.P("@variant", r.Variant));
                        cmd.Parameters.Add(Db.P("@cat", r.CategoryId));
                        cmd.Parameters.Add(Db.P("@sup", r.SupplierId));
                        cmd.Parameters.Add(Db.P("@price", r.Price));
                        cmd.Parameters.Add(Db.P("@stock", r.Stock));
                        cmd.Parameters.Add(Db.P("@min", r.MinStock));
                        cmd.Parameters.Add(new SqlParameter("@exp", SqlDbType.Date)
                            { Value = r.Expiry.HasValue ? (object)r.Expiry.Value.Date : DBNull.Value });
                        cmd.Parameters.Add(Db.P("@status", r.Stock > 0 ? "Available" : "Out of Stock"));
                        newId = (int)cmd.ExecuteScalar();
                    }
                    if (r.Stock > 0)
                    {
                        using (var cmd = new SqlCommand(
                            "INSERT INTO StockLog (ProductID, ChangeQty, Reason, UserID) VALUES (@p, @q, 'Initial stock (CSV import)', @u)",
                            conn, tx))
                        {
                            cmd.Parameters.Add(Db.P("@p", newId));
                            cmd.Parameters.Add(Db.P("@q", r.Stock));
                            cmd.Parameters.Add(Db.P("@u", userId));
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                return rows.Count;
            });
            Log(userId, "CSV import", added + " product(s) added");
            return added;
        }
    }
}
