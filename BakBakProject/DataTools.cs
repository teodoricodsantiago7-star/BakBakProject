using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BakBakProject
{
    /// <summary>One valid line of an imported CSV file.</summary>
    internal sealed class ImportRow
    {
        public string Code;
        public string Name;
        public string Variant;
        public int CategoryId;
        public int SupplierId;
        public decimal Price;
        public int Stock;
        public int MinStock;
        public DateTime? Expiry;
    }

    /// <summary>The account menu actions: password, backup / restore, CSV import, sign-in summary.</summary>
    internal static class DataTools
    {
        // =====================================================================
        // Change my password
        // =====================================================================

        public static void ChangeMyPassword(IWin32Window owner)
        {
            try
            {
                var dlg = new FieldDialog("Change My Password");
                TextBox tbOld = dlg.AddText("Current Password", "", 100, true);
                TextBox tbNew = dlg.AddText("New Password", "", 100, true);
                TextBox tbNew2 = dlg.AddText("Confirm New", "", 100, true);

                dlg.Saver = () =>
                {
                    if (tbOld.Text.Length == 0) { Ui.Warn("Enter your current password."); tbOld.Focus(); return false; }
                    if (tbNew.Text.Length < 6) { Ui.Warn("The new password must be at least 6 characters."); tbNew.Focus(); return false; }
                    if (tbNew.Text != tbNew2.Text) { Ui.Warn("The two new passwords don't match."); tbNew2.Focus(); return false; }
                    if (tbNew.Text == tbOld.Text) { Ui.Warn("The new password must be different from the current one."); tbNew.Focus(); return false; }

                    if (!Repo.ChangeOwnPassword(Session.UserId, tbOld.Text, tbNew.Text))
                    {
                        Ui.Warn("The current password is not correct.");
                        tbOld.Focus();
                        return false;
                    }
                    return true;
                };

                if (dlg.Run(owner)) Ui.Info("Your password was changed.");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not change the password.", ex);
            }
        }

        // =====================================================================
        // End-of-day close
        // =====================================================================

        private static decimal Typed(NumericUpDown n)
        {
            decimal v;
            return decimal.TryParse(n.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out v)
                ? Math.Min(Math.Max(v, 0m), n.Maximum) : n.Value;
        }

        private static string P(decimal amount)
        {
            return "P" + amount.ToString("N2");
        }

        private static string Line(string left, string right, int width = 38)
        {
            int space = Math.Max(1, width - right.Length);
            if (left.Length > space - 1) left = left.Substring(0, Math.Max(0, space - 1));
            return left.PadRight(space) + right;
        }

        /// <summary>Counts the cash drawer against today's cash sales and prints a close-out summary.</summary>
        public static void EndOfDay(Form owner)
        {
            try
            {
                DataTable byMethod = Repo.TodayByMethod();
                DataRow totals = Repo.TodayTotals();

                decimal allSales = 0, cashSales = 0;
                int orderCount = 0;
                foreach (DataRow r in byMethod.Rows)
                {
                    decimal t = Convert.ToDecimal(r["Total"]);
                    allSales += t;
                    orderCount += Convert.ToInt32(r["Orders"]);
                    if (Convert.ToString(r["Method"]) == "Cash") cashSales = t;
                }

                var dlg = new FieldDialog("End-of-Day Close");
                dlg.AddNote("Today: " + orderCount + " order(s), " + Ui.Peso(allSales) + " in sales.\r\n" +
                            "Cash sales (after change): " + Ui.Peso(cashSales) + "\r\n" +
                            "Count the drawer and enter the amounts below.", 60);
                NumericUpDown nFloat = dlg.AddNumber("Opening float (₱)", 0, 2, 9999999m);
                NumericUpDown nCount = dlg.AddNumber("Cash counted now (₱)", cashSales, 2, 9999999m);
                Label lblDiff = dlg.AddNote("");
                lblDiff.Font = new Font(lblDiff.Font, FontStyle.Bold);
                lblDiff.ForeColor = Color.Black;
                TextBox tbNotes = dlg.AddText("Notes (optional)", "", 150);

                Action refresh = () =>
                {
                    decimal expected = Typed(nFloat) + cashSales;
                    decimal diff = Typed(nCount) - expected;
                    lblDiff.Text = "Expected in drawer: " + Ui.Peso(expected) + "\r\n" +
                        (diff == 0 ? "Exact - no difference" : diff > 0 ? "Over by " + Ui.Peso(diff) : "Short by " + Ui.Peso(-diff));
                };
                nFloat.ValueChanged += (s, e) => refresh();
                nFloat.TextChanged += (s, e) => refresh();
                nCount.ValueChanged += (s, e) => refresh();
                nCount.TextChanged += (s, e) => refresh();
                refresh();

                string summary = null;
                dlg.Saver = () =>
                {
                    decimal openFloat = Typed(nFloat);
                    decimal counted = Typed(nCount);
                    decimal expected = openFloat + cashSales;
                    Repo.SaveDayClose(Session.UserId, openFloat, cashSales, expected, counted, tbNotes.Text);

                    string rule = new string('-', 38);
                    var sb = new StringBuilder();
                    sb.AppendLine("      BAKBAK - END OF DAY");
                    sb.AppendLine(DateTime.Now.ToString("MMM dd, yyyy  hh:mm tt"));
                    sb.AppendLine("Closed by: " + Session.DisplayName);
                    sb.AppendLine(rule);
                    sb.AppendLine("SALES BY PAYMENT METHOD");
                    foreach (DataRow r in byMethod.Rows)
                        sb.AppendLine(Line("  " + r["Method"] + " (" + r["Orders"] + ")", P(Convert.ToDecimal(r["Total"]))));
                    sb.AppendLine(Line("TOTAL SALES (" + orderCount + " orders)", P(allSales)));
                    sb.AppendLine(rule);
                    sb.AppendLine(Line("Discounts given", P(Convert.ToDecimal(totals["Discounts"]))));
                    sb.AppendLine(Line("Refunds", P(Convert.ToDecimal(totals["Refunds"]))));
                    sb.AppendLine(Line("Voided orders (" + totals["VoidedCount"] + ")", P(Convert.ToDecimal(totals["VoidedAmount"]))));
                    sb.AppendLine(rule);
                    sb.AppendLine("CASH DRAWER");
                    sb.AppendLine(Line("Opening float", P(openFloat)));
                    sb.AppendLine(Line("+ Cash sales", P(cashSales)));
                    sb.AppendLine(Line("Expected", P(expected)));
                    sb.AppendLine(Line("Counted", P(counted)));
                    decimal diff = counted - expected;
                    sb.AppendLine(Line(diff >= 0 ? "OVER" : "SHORT", P(Math.Abs(diff))));
                    if (tbNotes.Text.Trim().Length > 0) { sb.AppendLine(rule); sb.AppendLine("Notes: " + tbNotes.Text.Trim()); }
                    summary = sb.ToString();
                    return true;
                };

                if (!dlg.Run(owner) || summary == null) return;
                using (var form = new ReceiptForm(summary, "End-of-day close"))
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not complete the day close.", ex);
            }
        }

        // =====================================================================
        // Staff profile
        // =====================================================================


        // =====================================================================
        // Forgot password / recovery key
        // =====================================================================

        /// <summary>Shows the key once so the admin can write it down.</summary>
        private static void ShowKey(IWin32Window owner, string key, string heading)
        {
            using (var form = new Form())
            {
                form.Text = "Recovery key";
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;
                form.BackColor = System.Drawing.Color.Cornsilk;
                form.ClientSize = new System.Drawing.Size(440, 230);

                var head = new Label();
                head.Text = heading;
                head.Location = new System.Drawing.Point(20, 15);
                head.Size = new System.Drawing.Size(400, 80);
                form.Controls.Add(head);

                var box = new TextBox();
                box.Text = key;
                box.ReadOnly = true;
                box.Font = new System.Drawing.Font("Consolas", 16F, System.Drawing.FontStyle.Bold);
                box.TextAlign = HorizontalAlignment.Center;
                box.Location = new System.Drawing.Point(20, 100);
                box.Width = 400;
                form.Controls.Add(box);

                var copy = new Button();
                copy.Text = "Copy";
                copy.Size = new System.Drawing.Size(100, 34);
                copy.Location = new System.Drawing.Point(20, 170);
                copy.FlatStyle = FlatStyle.Flat;
                copy.BackColor = System.Drawing.Color.White;
                copy.Click += (s, e) => { try { Clipboard.SetText(key); } catch (Exception) { } };

                var ok = new Button();
                ok.Text = "I saved it";
                ok.Size = new System.Drawing.Size(140, 34);
                ok.Location = new System.Drawing.Point(280, 170);
                ok.FlatStyle = FlatStyle.Flat;
                ok.BackColor = System.Drawing.Color.FromArgb(255, 255, 128);
                ok.DialogResult = DialogResult.OK;

                form.Controls.Add(copy);
                form.Controls.Add(ok);
                form.AcceptButton = ok;
                form.ShowDialog(owner);
            }
        }

        /// <summary>First admin sign-in: creates and shows a recovery key if there isn't one yet.</summary>
        public static void EnsureRecoveryKey(IWin32Window owner)
        {
            try
            {
                if (Repo.HasRecoveryKey(Session.UserId)) return;
                string key = Repo.CreateRecoveryKey(Session.UserId);
                ShowKey(owner, key,
                    "This is your RECOVERY KEY. If you ever forget your password, \"Forgot password?\" on the " +
                    "sign-in screen needs it.\r\n\r\nWrite it down and keep it somewhere safe. It is shown only this once.");
            }
            catch (Exception)
            {
                // never block signing in
            }
        }

        /// <summary>Name menu > Recovery key. For safety a key is stored scrambled, so an old one can't be shown again; make a new one instead.</summary>
        public static void NewRecoveryKey(IWin32Window owner)
        {
            try
            {
                bool has = Repo.HasRecoveryKey(Session.UserId);
                string question = has
                    ? "You already have a recovery key.\r\n\r\nFor your security it is stored scrambled, so it cannot be shown again. " +
                      "If you lost it, you can make a new one now; the old one will stop working.\r\n\r\nMake a new recovery key?"
                    : "You don't have a recovery key yet.\r\n\r\nMake one now?";
                if (!Ui.Confirm(question, "Recovery key")) return;
                string key = Repo.CreateRecoveryKey(Session.UserId);
                ShowKey(owner, key, "Your " + (has ? "NEW " : "") + "recovery key." + (has ? " The old one no longer works." : "") +
                    "\r\n\r\nWrite it down; it is shown only once.");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not create the recovery key.", ex);
            }
        }

        /// <summary>The "Forgot password?" link on the sign-in screen.</summary>
        public static void ForgotPassword(IWin32Window owner)
        {
            try
            {
                var dlg = new FieldDialog("Forgot Password");
                dlg.AddNote("Enter your username, your recovery key and a new password.\r\n" +
                            "No key? Ask an admin to reset it (Users, Edit).", 48);
                TextBox tbUser = dlg.AddText("Username", "", 50);
                TextBox tbKey = dlg.AddText("Recovery Key", "", 30);
                TextBox tbNew = dlg.AddText("New Password", "", 100, true);
                TextBox tbNew2 = dlg.AddText("Confirm Password", "", 100, true);

                dlg.Saver = () =>
                {
                    if (tbUser.Text.Trim().Length == 0 || tbKey.Text.Trim().Length == 0)
                    { Ui.Warn("Enter your username and recovery key."); return false; }
                    if (tbNew.Text.Length < 6) { Ui.Warn("The new password must be at least 6 characters."); tbNew.Focus(); return false; }
                    if (tbNew.Text != tbNew2.Text) { Ui.Warn("The two passwords don't match."); tbNew2.Focus(); return false; }

                    if (!Repo.ResetWithRecoveryKey(tbUser.Text.Trim(), tbKey.Text, tbNew.Text))
                    {
                        Ui.Warn("That username and recovery key don't match.\r\n\r\n" +
                                "If you have no recovery key, ask an admin to reset the password.");
                        return false;
                    }
                    return true;
                };

                if (dlg.Run(owner))
                    Ui.Info("Your password was changed. Sign in with the new password.\r\n\r\n" +
                            "Your old recovery key is used up; a new one is shown after you sign in.");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not reset the password.", ex);
            }
        }

        // =====================================================================
        // Database check
        // =====================================================================

        /// <summary>Tells the user when AddFeatures.sql has not been run on this database.</summary>
        public static void CheckSchema(IWin32Window owner)
        {
            try
            {
                string[] needed =
                {
                    "Orders.Status", "Orders.PaymentMethod", "Orders.AmountTendered", "Orders.VoidedAt", "Orders.VoidedBy",
                    "Orders.DiscountType", "Orders.DiscountPercent", "Orders.DiscountAmount",
                    "OrderDetails.Note", "Users.FailedAttempts", "Users.LockedUntil", "Users.RecoveryHash", "Users.SessionHash",
                    "OrderDetails.RefundedQty", "Orders.RefundedAmount", "Products.IsArchived", "Suppliers.IsArchived", "Categories.IsArchived", "Users.IsArchived", "StockLog.LogID", "ActivityLog.LogID", "DayClose.CloseID"
                };

                var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow r in Db.Query(
                    "SELECT TABLE_NAME + '.' + COLUMN_NAME AS Col FROM INFORMATION_SCHEMA.COLUMNS " +
                    "WHERE TABLE_NAME IN ('Orders', 'OrderDetails', 'Users', 'StockLog', 'ActivityLog', 'DayClose', 'Products', 'Suppliers', 'Categories')").Rows)
                    have.Add(Convert.ToString(r["Col"]));

                string[] missing = needed.Where(n => !have.Contains(n)).ToArray();
                if (missing.Length == 0) return;

                MessageBox.Show(
                    "The database \"" + Db.DatabaseName + "\" is missing parts this version needs:\r\n\r\n  " +
                    string.Join("\r\n  ", missing.Take(10)) + (missing.Length > 10 ? "\r\n  ..." : "") +
                    "\r\n\r\nOpen AddFeatures.sql in SSMS, make sure it targets this database, and run it. " +
                    "Until then, orders, receipts, voids and sign-in may fail.",
                    "Database update needed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception)
            {
                // can't reach the database: the sign-in screen already reports that
            }
        }

        // =====================================================================
        // Admin sign-in summary
        // =====================================================================

        public static void ShowAdminAlerts(IWin32Window owner)
        {
            if (!StoreInfo.AlertsAtSignIn) return;
            try
            {
                DataTable low = Repo.LowStock();
                DataTable exp = Repo.ExpiringSoon();
                if (low.Rows.Count == 0 && exp.Rows.Count == 0) return;

                var sb = new StringBuilder();
                sb.AppendLine("Welcome, " + Session.DisplayName + ". Things that need attention:");

                if (low.Rows.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("LOW STOCK (" + low.Rows.Count + ")");
                    foreach (DataRow r in low.Rows.Cast<DataRow>().Take(8))
                        sb.AppendLine("  - " + Ui.ProductName(r["Name"], r["SizeOrVariant"]) + ": " + r["CurrentStock"] + " left");
                    if (low.Rows.Count > 8) sb.AppendLine("  ...and " + (low.Rows.Count - 8) + " more");
                }

                if (exp.Rows.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("EXPIRING SOON (" + exp.Rows.Count + ")");
                    foreach (DataRow r in exp.Rows.Cast<DataRow>().Take(8))
                        sb.AppendLine("  - " + Ui.ProductName(r["Name"], r["SizeOrVariant"]) + ": " +
                                      Convert.ToDateTime(r["ExpirationDate"]).ToString("MMM dd, yyyy"));
                    if (exp.Rows.Count > 8) sb.AppendLine("  ...and " + (exp.Rows.Count - 8) + " more");
                }

                DataRow sales = Repo.TodaySales();
                sb.AppendLine();
                sb.AppendLine("Sales so far today: " + Ui.Peso(Convert.ToDecimal(sales["Revenue"])) +
                              " (" + sales["Orders"] + " order(s))");

                MessageBox.Show(sb.ToString(), "Needs attention", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception)
            {
                // the summary is a convenience; never block signing in
            }
        }

        // =====================================================================
        // Backup / restore
        // =====================================================================

        /// <summary>
        /// Once a day (first admin sign-in) writes BakBak_auto_yyyyMMdd.bak to SQL Server's backup folder
        /// and keeps the 7 newest. Runs in the background; problems go to the Activity Log.
        /// </summary>
        public static void AutoBackup()
        {
            if (!StoreInfo.AutoBackup) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    object done = Db.Scalar(
                        "SELECT COUNT(*) FROM ActivityLog WHERE Action = 'Auto backup' AND CreatedAt >= CAST(GETDATE() AS DATE)");
                    if (Convert.ToInt32(done) > 0) return;

                    string folder = Repo.DefaultBackupFolder();
                    if (folder == null) return;

                    string path = Path.Combine(folder, "BakBak_auto_" + DateTime.Now.ToString("yyyyMMdd") + ".bak");
                    Repo.BackupDatabase(path);
                    Repo.Log("Auto backup", path);

                    try
                    {
                        if (Directory.Exists(folder))
                        {
                            string[] old = Directory.GetFiles(folder, "BakBak_auto_*.bak");
                            Array.Sort(old, StringComparer.OrdinalIgnoreCase);
                            for (int i = 0; i < old.Length - 7; i++) File.Delete(old[i]);
                        }
                    }
                    catch (Exception) { /* the folder may belong to another computer; keep the files */ }
                }
                catch (Exception ex)
                {
                    string msg = ex.Message.Length > 200 ? ex.Message.Substring(0, 200) : ex.Message;
                    Repo.Log("Auto backup failed", msg);
                }
            });
        }


        public static void Backup(Form owner)
        {
            try
            {
                string folder = null;
                try { folder = Repo.DefaultBackupFolder(); } catch (Exception) { }

                using (var dialog = new SaveFileDialog())
                {
                    dialog.Title = "Back up the database";
                    dialog.Filter = "SQL Server backup (*.bak)|*.bak";
                    dialog.FileName = "BakBak_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".bak";
                    if (folder != null && Directory.Exists(folder)) dialog.InitialDirectory = folder;
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return;

                    Cursor.Current = Cursors.WaitCursor;
                    try { Repo.BackupDatabase(dialog.FileName); }
                    finally { Cursor.Current = Cursors.Default; }

                    Ui.Info("Backup saved:\r\n" + dialog.FileName +
                            "\r\n\r\nSQL Server writes this file, so if it runs on another computer the file is on that computer.");
                }
            }
            catch (SqlException ex)
            {
                Ui.Warn("The backup could not be written.\r\n\r\n" + ex.Message +
                        "\r\n\r\nSQL Server can only save to folders its own service account may write to. " +
                        "Try its default backup folder or a folder such as C:\\Backups that you have created.");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not back up the database.", ex);
            }
        }

        public static void Restore(Form owner)
        {
            try
            {
                if (MessageBox.Show(
                        "Restoring REPLACES everything now in the database (products, orders, users) with the " +
                        "contents of a backup file, and signs everyone out.\r\n\r\n" +
                        "Tip: use \"Back up database...\" first if you may need today's data.\r\n\r\nContinue?",
                        "Restore database", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

                using (var dialog = new OpenFileDialog())
                {
                    dialog.Title = "Choose a backup to restore";
                    dialog.Filter = "SQL Server backup (*.bak)|*.bak|All files (*.*)|*.*";
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return;

                    if (MessageBox.Show("Last check: replace the current data with\r\n" + dialog.FileName + " ?",
                            "Restore database", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

                    Cursor.Current = Cursors.WaitCursor;
                    try { Repo.RestoreDatabase(dialog.FileName); }
                    finally { Cursor.Current = Cursors.Default; }
                }

                Session.Clear();
                Nav.GoTo(owner, new Login());
                Ui.Info("The database was restored. Please sign in again.");
            }
            catch (SqlException ex)
            {
                Ui.Warn("The restore failed. The current data was not changed unless SQL Server says otherwise below.\r\n\r\n" + ex.Message);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not restore the database.", ex);
            }
        }

        // =====================================================================
        // CSV import
        // =====================================================================

        public static void ImportProducts(Form owner)
        {
            try
            {
                if (MessageBox.Show(
                        "Choose a CSV file whose first row holds the column names:\r\n\r\n" +
                        "Name, Category, Supplier, Price      (required)\r\n" +
                        "Variant, Stock, MinStock, Expiry, Code   (optional)\r\n\r\n" +
                        "Category and Supplier must already exist (spelled the same). " +
                        "Rows with no Code get the next PRD- number.",
                        "Import products", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;

                string path;
                using (var dialog = new OpenFileDialog())
                {
                    dialog.Title = "Choose the CSV file";
                    dialog.Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*";
                    if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                    path = dialog.FileName;
                }

                var errors = new List<string>();
                List<ImportRow> rows = ReadProductCsv(path, errors);

                if (rows.Count == 0)
                {
                    Ui.Warn("Nothing could be imported.\r\n\r\n" + string.Join("\r\n", errors.Take(12)));
                    return;
                }

                if (errors.Count > 0)
                {
                    string more = errors.Count > 12 ? "\r\n...and " + (errors.Count - 12) + " more" : "";
                    if (!Ui.Confirm(errors.Count + " row(s) have problems and will be skipped:\r\n\r\n" +
                                    string.Join("\r\n", errors.Take(12)) + more + "\r\n\r\nImport the other " + rows.Count + " row(s)?",
                                    "Import products")) return;
                }

                int added = Repo.ImportProducts(rows, Session.UserId);
                Ui.Info(added + " product(s) imported.");

                if (owner is AdminProducts || owner is AdminDashboard) Nav.Reload(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not import the file.", ex);
            }
        }

        private static List<ImportRow> ReadProductCsv(string path, List<string> errors)
        {
            var result = new List<ImportRow>();
            List<string[]> lines = ParseCsv(File.ReadAllText(path, Encoding.UTF8));
            if (lines.Count < 2)
            {
                errors.Add("The file has no data rows.");
                return result;
            }

            // header -> column index
            var col = new Dictionary<string, int>();
            string[] head = lines[0];
            for (int i = 0; i < head.Length; i++)
            {
                string key = Canonical(head[i]);
                if (key != null && !col.ContainsKey(key)) col[key] = i;
            }
            foreach (string need in new[] { "name", "category", "supplier", "price" })
                if (!col.ContainsKey(need))
                {
                    errors.Add("Missing column: " + need);
                    return result;
                }

            var cats = Lookup(Repo.Categories(""), "CategoryName", "CategoryID");
            var sups = Lookup(Repo.Suppliers(""), "Name", "SupplierID");
            var usedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow r in Db.Query("SELECT ProductCode FROM Products").Rows)
                usedCodes.Add(Convert.ToString(r["ProductCode"]));

            int nextNumber = ParseNumber(Repo.NextCode("Products", "ProductCode", "PRD-", 3), "PRD-");

            for (int i = 1; i < lines.Count; i++)
            {
                string[] f = lines[i];
                string where = "Row " + (i + 1) + ": ";
                if (f.All(x => string.IsNullOrWhiteSpace(x))) continue;

                Func<string, string> get = name =>
                    col.ContainsKey(name) && col[name] < f.Length ? f[col[name]].Trim() : "";

                string pname = get("name");
                if (pname.Length == 0) { errors.Add(where + "name is empty"); continue; }

                int catId, supId;
                if (!cats.TryGetValue(get("category"), out catId)) { errors.Add(where + "category \"" + get("category") + "\" doesn't exist"); continue; }
                if (!sups.TryGetValue(get("supplier"), out supId)) { errors.Add(where + "supplier \"" + get("supplier") + "\" doesn't exist"); continue; }

                decimal price;
                if (!TryMoney(get("price"), out price) || price < 0) { errors.Add(where + "price \"" + get("price") + "\" is not a number"); continue; }

                int stock = 0, min = 10;
                if (get("stock").Length > 0 && (!int.TryParse(get("stock"), out stock) || stock < 0)) { errors.Add(where + "stock is not a whole number"); continue; }
                if (get("minstock").Length > 0 && (!int.TryParse(get("minstock"), out min) || min < 0)) { errors.Add(where + "minstock is not a whole number"); continue; }

                DateTime? expiry = null;
                if (get("expiry").Length > 0)
                {
                    DateTime d;
                    if (!DateTime.TryParse(get("expiry"), CultureInfo.CurrentCulture, DateTimeStyles.None, out d) &&
                        !DateTime.TryParse(get("expiry"), CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    { errors.Add(where + "expiry date \"" + get("expiry") + "\" is not a date"); continue; }
                    expiry = d.Date;
                }

                string code = get("code");
                if (code.Length == 0)
                {
                    do { code = "PRD-" + (nextNumber++).ToString("000"); } while (usedCodes.Contains(code));
                }
                else if (usedCodes.Contains(code))
                {
                    errors.Add(where + "code " + code + " is already used");
                    continue;
                }
                usedCodes.Add(code);

                string variant = get("variant");
                result.Add(new ImportRow
                {
                    Code = code, Name = pname, Variant = variant.Length == 0 ? null : variant,
                    CategoryId = catId, SupplierId = supId, Price = price,
                    Stock = stock, MinStock = min, Expiry = expiry
                });
            }
            return result;
        }

        private static Dictionary<string, int> Lookup(DataTable table, string nameColumn, string idColumn)
        {
            var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (DataRow r in table.Rows) map[Convert.ToString(r[nameColumn]).Trim()] = Convert.ToInt32(r[idColumn]);
            return map;
        }

        private static string Canonical(string header)
        {
            string h = new string((header ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            switch (h)
            {
                case "name": case "product": case "productname": return "name";
                case "variant": case "size": case "sizeorvariant": return "variant";
                case "category": case "categoryname": return "category";
                case "supplier": case "suppliername": return "supplier";
                case "price": case "unitprice": return "price";
                case "stock": case "currentstock": case "qty": case "quantity": return "stock";
                case "min": case "minstock": case "minimumstock": case "minimumstockthreshold": return "minstock";
                case "expiry": case "expirationdate": case "expiration": case "expirydate": return "expiry";
                case "code": case "productcode": return "code";
                default: return null;
            }
        }

        private static bool TryMoney(string text, out decimal value)
        {
            text = (text ?? "").Replace("₱", "").Replace(",", "").Trim();
            return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        private static int ParseNumber(string code, string prefix)
        {
            int n;
            return int.TryParse(code.Substring(prefix.Length), out n) ? n : 1;
        }

        /// <summary>Small CSV reader: quoted fields, doubled quotes, commas and line breaks inside quotes.</summary>
        private static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else quoted = false;
                    }
                    else field.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row.ToArray()); row.Clear();
                }
                else field.Append(c);
            }
            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row.ToArray());
            }
            return rows;
        }
    }
}
