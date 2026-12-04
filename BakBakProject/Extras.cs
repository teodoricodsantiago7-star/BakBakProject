using System.Data;
using System.Text;

namespace BakBakProject
{
    internal static class StoreInfo
    {
        public static string Name = "BAKBAK";
        public static string Tagline = "BONELESS FRIED CHICKEN";
        public static string Address = "";
        public static string Phone = "";
        public static string Footer = "Thank you!";
        public static int AutoLogoutMinutes = 10;
        public static bool AutoBackup = true;
        public static bool KeepSignedIn = true;
        public static int RefreshSeconds = 15;
        public static bool ReceiptAfterOrder = true;
        public static bool AlertsAtSignIn = true;
        public static bool StartTakeOut = false;
        public static int DefaultMinStock = 10;
        public static int SeniorPct = 20;
        public static int ExpiryWarnDays = 7;
        public static int LargeRestock = 500;
        public static int PriceChangePct = 50;
        public static int ReorderMultiplier = 2;
        public static int MinPasswordLength = 6;
        public static int SessionDays = 7;
        public static int MaxAttempts = 5;
        public static int LockMinutes = 5;

        private static void Num(string text, ref int field, int min, int max)
        {
            int n;
            if (int.TryParse(text, out n) && n >= min && n <= max) field = n;
        }

        public static void ResetGeneral()
        {
            AutoLogoutMinutes = 10; AutoBackup = true; KeepSignedIn = true; RefreshSeconds = 15;
            ReceiptAfterOrder = true; AlertsAtSignIn = true; StartTakeOut = false; DefaultMinStock = 10; SeniorPct = 20;
            ExpiryWarnDays = 7; LargeRestock = 500; PriceChangePct = 50; ReorderMultiplier = 2;
            MinPasswordLength = 6; SessionDays = 7; MaxAttempts = 5; LockMinutes = 5;
        }

        private static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BakBak");
                return Path.Combine(dir, "store.ini");
            }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0) continue;
                    string key = line.Substring(0, i).Trim();
                    string value = line.Substring(i + 1).Trim();
                    switch (key)
                    {
                        case "Name": Name = value; break;
                        case "Tagline": Tagline = value; break;
                        case "Address": Address = value; break;
                        case "Phone": Phone = value; break;
                        case "Footer": Footer = value; break;
                        case "AutoLogoutMinutes":
                            int m;
                            if (int.TryParse(value, out m) && m >= 1 && m <= 240) AutoLogoutMinutes = m;
                            break;
                        case "AutoBackup": AutoBackup = value != "0"; break;
                        case "KeepSignedIn": KeepSignedIn = value != "0"; break;
                        case "ReceiptAfterOrder": ReceiptAfterOrder = value != "0"; break;
                        case "AlertsAtSignIn": AlertsAtSignIn = value != "0"; break;
                        case "StartTakeOut": StartTakeOut = value == "1"; break;
                        case "DefaultMinStock":
                            int ms;
                            if (int.TryParse(value, out ms) && ms >= 0 && ms <= 10000) DefaultMinStock = ms;
                            break;
                        case "SeniorPct":
                            int sp;
                            if (int.TryParse(value, out sp) && sp >= 1 && sp <= 100) SeniorPct = sp;
                            break;
                        case "ExpiryWarnDays": Num(value, ref ExpiryWarnDays, 1, 90); break;
                        case "LargeRestock": Num(value, ref LargeRestock, 10, 100000); break;
                        case "PriceChangePct": Num(value, ref PriceChangePct, 5, 500); break;
                        case "ReorderMultiplier": Num(value, ref ReorderMultiplier, 1, 10); break;
                        case "MinPasswordLength": Num(value, ref MinPasswordLength, 4, 32); break;
                        case "SessionDays": Num(value, ref SessionDays, 1, 60); break;
                        case "MaxAttempts": Num(value, ref MaxAttempts, 3, 20); break;
                        case "LockMinutes": Num(value, ref LockMinutes, 1, 120); break;
                        case "RefreshSeconds":
                            int sec;
                            if (int.TryParse(value, out sec) && sec >= 5 && sec <= 300) RefreshSeconds = sec;
                            break;
                    }
                }
            }
            catch (Exception) { }
        }

        public static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[]
            {
                "Name=" + Name, "Tagline=" + Tagline, "Address=" + Address, "Phone=" + Phone, "Footer=" + Footer,
                "AutoLogoutMinutes=" + AutoLogoutMinutes, "AutoBackup=" + (AutoBackup ? "1" : "0"), "KeepSignedIn=" + (KeepSignedIn ? "1" : "0"),
                "ReceiptAfterOrder=" + (ReceiptAfterOrder ? "1" : "0"), "AlertsAtSignIn=" + (AlertsAtSignIn ? "1" : "0"),
                "RefreshSeconds=" + RefreshSeconds,
                "StartTakeOut=" + (StartTakeOut ? "1" : "0"), "DefaultMinStock=" + DefaultMinStock, "SeniorPct=" + SeniorPct,
                "ExpiryWarnDays=" + ExpiryWarnDays, "LargeRestock=" + LargeRestock, "PriceChangePct=" + PriceChangePct,
                "ReorderMultiplier=" + ReorderMultiplier, "MinPasswordLength=" + MinPasswordLength, "SessionDays=" + SessionDays,
                "MaxAttempts=" + MaxAttempts, "LockMinutes=" + LockMinutes
            });
        }

        private static string UserFile
        {
            get { return Path.Combine(Path.GetDirectoryName(FilePath), "lastuser.txt"); }
        }

        public static string LastUser()
        {
            try { return File.Exists(UserFile) ? File.ReadAllText(UserFile).Trim() : ""; }
            catch (Exception) { return ""; }
        }

        public static void RememberUser(string username)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(UserFile));
                if (string.IsNullOrEmpty(username)) { if (File.Exists(UserFile)) File.Delete(UserFile); }
                else File.WriteAllText(UserFile, username);
            }
            catch (Exception) { }
        }
    }

    internal static class ErrorLog
    {
        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BakBak"); }
        }

        public static void Write(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.AppendAllText(Path.Combine(Folder, "errors.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + Session.DisplayName + Environment.NewLine +
                    ex + Environment.NewLine + new string('-', 60) + Environment.NewLine);
            }
            catch (Exception) {  }
        }

        public static void Report(Exception ex)
        {
            Write(ex);
            try
            {
                MessageBox.Show(
                    "Something unexpected went wrong, but your saved data is safe.\r\n\r\n" + ex.Message +
                    "\r\n\r\nThe details were saved in the error log (Settings > About).",
                    "BAK BAK", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception) { }
        }
    }

    internal static class RepoExtras
    {
        public static DataTable OrdersOn(DateTime day)
        {
            return Db.Query(
                "SELECT o.OrderID, o.OrderDate, o.OrderType, u.FullName, " +
                "(SELECT SUM(d.Quantity) FROM OrderDetails d WHERE d.OrderID = o.OrderID) AS Items, o.TotalAmount, " +
                "o.Status, ISNULL(o.PaymentMethod, '') AS PaymentMethod " +
                "FROM Orders o JOIN Users u ON u.UserID = o.UserID " +
                "WHERE o.OrderDate >= @d AND o.OrderDate < DATEADD(day, 1, @d) ORDER BY o.OrderID DESC",
                Db.P("@d", day.Date));
        }

        public static DataRow ProfileExtra(int userId)
        {
            DataTable t = Db.Query(
                "SELECT " +
                "(SELECT MAX(CreatedAt) FROM ActivityLog WHERE UserID = @u AND Action = 'Login') AS LastLogin, " +
                "(SELECT ISNULL(SUM(TotalAmount), 0) FROM Orders WHERE UserID = @u AND Status = 'Completed') AS SalesAllTime, " +
                "(SELECT ISNULL(SUM(TotalAmount), 0) FROM Orders WHERE UserID = @u AND Status = 'Completed' " +
                "   AND OrderDate >= DATEADD(day, -6, CAST(GETDATE() AS DATE))) AS SalesWeek",
                Db.P("@u", userId));
            return t.Rows[0];
        }

        public static DataTable RecentActivity(int userId, int count)
        {
            return Db.Query(
                "SELECT TOP (@n) CreatedAt, Action, ISNULL(Detail, '') AS Detail FROM ActivityLog " +
                "WHERE UserID = @u ORDER BY LogID DESC",
                Db.P("@n", count), Db.P("@u", userId));
        }

        public static DataTable SalesTrend(int days)
        {
            return Db.Query(
                "SELECT CAST(o.OrderDate AS DATE) AS [Day], SUM(o.TotalAmount) AS Revenue, COUNT(*) AS Orders " +
                "FROM Orders o WHERE o.Status = 'Completed' " +
                "AND o.OrderDate >= DATEADD(day, -(@n - 1), CAST(GETDATE() AS DATE)) " +
                "GROUP BY CAST(o.OrderDate AS DATE) ORDER BY CAST(o.OrderDate AS DATE)",
                Db.P("@n", days));
        }

        public static int BulkPrice(int? categoryId, decimal percent, bool wholePesos)
        {
            string round = wholePesos ? "ROUND(UnitPrice * (1 + @pct / 100.0), 0)" : "ROUND(UnitPrice * (1 + @pct / 100.0), 2)";
            int n = Db.Execute(
                "UPDATE Products SET UnitPrice = CASE WHEN " + round + " < 1 THEN 1 ELSE " + round + " END " +
                "WHERE Status <> 'Discontinued' AND (@cat IS NULL OR CategoryID = @cat)",
                Db.P("@pct", percent), Db.P("@cat", categoryId));
            Repo.Log("Bulk price change", (percent >= 0 ? "+" : "") + percent + "% on " + n + " product(s)");
            return n;
        }
    }

    internal static class MoreDialogs
    {
        public static bool BulkPrice(IWin32Window owner)
        {
            DataTable cats = Repo.Categories("");
            var items = new List<string> { "All categories" };
            var ids = new List<int?> { null };
            foreach (DataRow r in cats.Rows)
            {
                items.Add(Convert.ToString(r["CategoryName"]));
                ids.Add(Convert.ToInt32(r["CategoryID"]));
            }

            var dlg = new FieldDialog("Change prices by percent");
            dlg.AddNote("Raises or lowers the price of every item in the category. Use a negative number to lower prices. " +
                        "Discontinued items are not changed.", 54);
            ComboBox cb = dlg.AddCombo("Category", items, "All categories");
            TextBox pct = dlg.AddText("Percent (e.g. 5 or -10)", "5", 8);
            ComboBox rnd = dlg.AddCombo("Round to", new[] { "Whole peso", "Centavos" }, "Whole peso");

            bool changed = false;
            dlg.Saver = () =>
            {
                decimal p;
                if (!decimal.TryParse(pct.Text.Trim(), out p) || p == 0 || p < -90 || p > 300)
                {
                    Ui.Warn("Enter a percent between -90 and 300 (not 0).");
                    return false;
                }
                int? cat = cb.SelectedIndex > 0 ? ids[cb.SelectedIndex] : null;
                string scope = cb.SelectedIndex > 0 ? "all " + items[cb.SelectedIndex] + " items" : "ALL items";
                if (!Ui.Confirm("Change the price of " + scope + " by " + (p > 0 ? "+" : "") + p + "%?", "Change prices"))
                    return false;
                int n = RepoExtras.BulkPrice(cat, p, rnd.SelectedIndex == 0);
                Ui.Info(n + " price(s) updated.");
                changed = true;
                return true;
            };
            dlg.Run(owner);
            return changed;
        }
    }

    internal sealed class SalesTrendForm : Form
    {
        private readonly ComboBox _range = new ComboBox();
        private readonly ChartPanel _chart = new ChartPanel();
        private DataTable _data = new DataTable();

        public static void Open(IWin32Window owner)
        {
            try
            {
                using (var form = new SalesTrendForm())
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not open the sales chart.", ex);
            }
        }

        private SalesTrendForm()
        {
            Text = "Sales trend";
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(820, 460);
            BackColor = Color.Cornsilk;

            var top = new Panel { Dock = DockStyle.Top, Height = 44 };
            top.Controls.Add(new Label { Text = "Show:", AutoSize = true, Location = new Point(12, 14) });
            _range.DropDownStyle = ComboBoxStyle.DropDownList;
            _range.Items.AddRange(new object[] { "Last 7 days", "Last 14 days", "Last 30 days" });
            _range.Location = new Point(60, 10);
            _range.Width = 160;
            top.Controls.Add(_range);

            _chart.Dock = DockStyle.Fill;
            _chart.BackColor = Color.White;
            _chart.Paint += (s, e) => Draw(e.Graphics, _chart.ClientSize);

            Controls.Add(_chart);
            Controls.Add(top);
            top.BringToFront();

            _range.SelectedIndexChanged += (s, e) => LoadData();
            _range.SelectedIndex = 0;
        }

        private int Days { get { return _range.SelectedIndex == 1 ? 14 : (_range.SelectedIndex == 2 ? 30 : 7); } }

        private void LoadData()
        {
            try { _data = RepoExtras.SalesTrend(Days); }
            catch (Exception ex) { Ui.ShowError("Could not load the sales.", ex); }
            _chart.Invalidate();
        }

        private void Draw(Graphics g, Size size)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            using (var titleFont = new Font("Segoe UI", 12F, FontStyle.Bold))
            using (var font = new Font("Segoe UI", 8.5F))
            using (var bold = new Font("Segoe UI", 8.5F, FontStyle.Bold))
            {
                decimal total = 0;
                foreach (DataRow r in _data.Rows) total += Convert.ToDecimal(r["Revenue"]);
                g.DrawString("Sales per day - " + Convert.ToString(_range.SelectedItem) + "   (total " + Ui.Peso(total) + ")",
                    titleFont, Brushes.Black, 14, 10);

                if (_data.Rows.Count == 0)
                {
                    g.DrawString("No sales in this period yet.", font, Brushes.DimGray, 14, 50);
                    return;
                }

                int days = Days;
                DateTime start = DateTime.Today.AddDays(-(days - 1));
                var revenue = new decimal[days];
                foreach (DataRow r in _data.Rows)
                {
                    int idx = (Convert.ToDateTime(r["Day"]).Date - start).Days;
                    if (idx >= 0 && idx < days) revenue[idx] = Convert.ToDecimal(r["Revenue"]);
                }
                decimal max = 1;
                foreach (decimal v in revenue) if (v > max) max = v;

                int left = 14, bottom = size.Height - 40, top = 56;
                int slot = Math.Max(10, (size.Width - left - 14) / days);
                int plotH = bottom - top;

                using (var bar = new SolidBrush(Color.FromArgb(255, 193, 7)))
                using (var center = new StringFormat { Alignment = StringAlignment.Center })
                {
                    for (int i = 0; i < days; i++)
                    {
                        int h = (int)(plotH * (revenue[i] / max));
                        var rect = new Rectangle(left + i * slot + 3, bottom - h, slot - 6, h);
                        if (revenue[i] > 0) g.FillRectangle(bar, rect);
                        if (days <= 14 && revenue[i] > 0)
                            g.DrawString(revenue[i].ToString("N0"), bold, Brushes.Black,
                                new RectangleF(left + i * slot - 6, bottom - h - 16, slot + 12, 16), center);
                        if (days <= 14 || i % 2 == 0)
                            g.DrawString(start.AddDays(i).ToString(days <= 14 ? "ddd d" : "d MMM"), font, Brushes.DimGray,
                                new RectangleF(left + i * slot - 6, bottom + 6, slot + 12, 30), center);
                    }
                    g.DrawLine(Pens.Gray, left, bottom, size.Width - 14, bottom);
                }
            }
        }
    }
}
