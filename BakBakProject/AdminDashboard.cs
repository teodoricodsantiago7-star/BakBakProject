using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    public partial class AdminDashboard : Form
    {
        public AdminDashboard()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            Ui.PrepareGrid(dgvRecentProducts);   // Recent Products
            Ui.PrepareGrid(dgvLowStocksAlert);   // Low Stocks Alert
            Ui.PrepareGrid(dataGridView3);       // Expiry Date Reminder

            // "View" next to Expiry date opens the Reports screen on the expiring-soon report
            linkLabel1.LinkClicked += (s, e) =>
            {
                AdminReports.StartWith = 2;
                Nav.GoTo(this, new AdminReports());
            };

            // a button at the end of each row
            Ui.AddActionButtons(dgvLowStocksAlert, ("Restock", RestockLow));
            Ui.AddActionButtons(dgvRecentProducts, ("Edit", EditRecent));

            // the four number cards open the matching screen
            Ui.OnClick(() => Nav.GoTo(this, new AdminProducts()), lblTotalProducts);
            Ui.OnClick(() => { AdminReports.StartWith = 1; Nav.GoTo(this, new AdminReports()); }, lblLowStocks);
            Ui.OnClick(() => Nav.GoTo(this, new AdminSuppliers()), lblSuppliers);
            Ui.OnClick(() => CategoriesForm.Open(this), lblCategories);

            Load += (s, e) =>
            {
                BuildSalesStrip();
                LoadDashboard(false);
                Ui.AutoRefresh(this, StoreInfo.RefreshSeconds * 2, () => LoadDashboard(true));   // keeps the numbers current
            };
        }

        private void RestockLow(int id)
        {
            if (id <= 0) return;
            try { if (Dialogs.Restock(this, id)) LoadDashboard(false); }
            catch (Exception ex) { Ui.ShowError("Could not restock the product.", ex); }
        }

        private void EditRecent(int id)
        {
            if (id <= 0) return;
            try { if (Dialogs.Product(this, id)) LoadDashboard(false); }
            catch (Exception ex) { Ui.ShowError("Could not edit the product.", ex); }
        }

        private void guna2Panel7_Paint(object sender, PaintEventArgs e)
        {

        }

        // ----- "Today" strip at the bottom of the Recent Products panel (built in code) -----

        private Label _salesValue, _ordersValue, _bestValue;

        private void BuildSalesStrip()
        {
            Control host = dgvRecentProducts.Parent;
            if (host == null) return;

            const int stripHeight = 56;
            // the grid fills the panel down to the strip
            dgvRecentProducts.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            dgvRecentProducts.Height = host.Height - dgvRecentProducts.Top - stripHeight - 16;

            var strip = new TableLayoutPanel();
            strip.BackColor = Color.Cornsilk;
            strip.ColumnCount = 3;
            strip.RowCount = 1;
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            strip.Location = new Point(dgvRecentProducts.Left, dgvRecentProducts.Bottom + 6);
            strip.Size = new Size(dgvRecentProducts.Width, stripHeight);
            strip.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

            Control salesBox = MakeStat("Sales today  (click for trend)", out _salesValue);
            strip.Controls.Add(salesBox, 0, 0);
            Action openTrend = () => SalesTrendForm.Open(this);
            salesBox.Cursor = Cursors.Hand;
            salesBox.Click += (s, e) => openTrend();
            foreach (Control c in salesBox.Controls) { c.Cursor = Cursors.Hand; c.Click += (s, e) => openTrend(); }
            strip.Controls.Add(MakeStat("Orders today", out _ordersValue), 1, 0);
            Control best = MakeStat("Best seller today  (click for chart)", out _bestValue);
            strip.Controls.Add(best, 2, 0);
            Action openChart = () => TopSellersForm.Open(this);
            best.Cursor = Cursors.Hand;
            best.Click += (s, e) => openChart();
            foreach (Control c in best.Controls) { c.Cursor = Cursors.Hand; c.Click += (s, e) => openChart(); }

            host.Controls.Add(strip);
            strip.BringToFront();
        }

        private static Control MakeStat(string caption, out Label value)
        {
            var box = new Panel();
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(0);

            var cap = new Label();
            cap.Text = caption;
            cap.ForeColor = Color.DimGray;
            cap.Font = new Font("Segoe UI", 8.5F);
            cap.Location = new Point(10, 4);
            cap.AutoSize = true;

            value = new Label();
            value.Text = "-";
            value.ForeColor = Color.Black;
            value.Font = new Font("Bahnschrift SemiCondensed", 14F, FontStyle.Bold);
            value.Location = new Point(10, 22);
            value.AutoSize = false;
            value.Size = new Size(260, 28);
            value.AutoEllipsis = true;

            box.Controls.Add(cap);
            box.Controls.Add(value);
            return box;
        }

        private void LoadDashboard(bool quiet)
        {
            try
            {
                if (_salesValue != null)
                {
                    DataRow t = Repo.TodaySales();
                    _salesValue.Text = Ui.Peso(Convert.ToDecimal(t["Revenue"]));
                    _ordersValue.Text = Convert.ToString(t["Orders"]);
                    DataTable best = Repo.TodayBestSellers(1);
                    _bestValue.Text = best.Rows.Count == 0
                        ? "-"
                        : Convert.ToString(best.Rows[0]["Item"]) + "  (" + Convert.ToString(best.Rows[0]["Qty"]) + " sold)";
                }

                // Stat cards
                lblTotalProducts.Text = Db.Count("SELECT COUNT(*) FROM Products WHERE IsArchived = 0").ToString();      // Total Products
                lblLowStocks.Text  = Db.Count("SELECT COUNT(*) FROM vw_LowStockAlerts WHERE ProductID IN (SELECT ProductID FROM Products WHERE IsArchived = 0)").ToString(); // Low Stocks
                lblSuppliers.Text  = Db.Count("SELECT COUNT(*) FROM Suppliers WHERE IsArchived = 0").ToString();     // Suppliers
                lblCategories.Text  = Db.Count("SELECT COUNT(*) FROM Categories WHERE IsArchived = 0").ToString();    // Categories

                Ui.Fill(dgvRecentProducts, Repo.RecentProducts(15), r => new object[]
                {
                    r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]),
                    r["CategoryName"], r["SupplierName"],
                    Ui.Peso(Convert.ToDecimal(r["UnitPrice"])), r["Status"]
                }, "ProductID");

                Ui.Fill(dgvLowStocksAlert, Repo.LowStock(), r => new object[]
                {
                    r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]), r["CurrentStock"]
                }, "ProductID");

                Ui.Fill(dataGridView3, Repo.ExpiringSoon(), r => new object[]
                {
                    r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]),
                    Convert.ToDateTime(r["ExpirationDate"]).ToString("MMM dd, yyyy")
                }, "ProductID");
            }
            catch (Exception ex)
            {
                if (!quiet) Ui.ShowError("Could not load the dashboard.", ex);
            }
        }
    }
}
