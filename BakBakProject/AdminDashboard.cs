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

            Ui.PrepareGrid(dgvRecentProducts);
            Ui.PrepareGrid(dgvLowStocksAlert);
            Ui.PrepareGrid(dataGridView3);

            linkLabel1.LinkClicked += (s, e) =>
            {
                AdminReports.StartWith = 2;
                Nav.GoTo(this, new AdminReports());
            };

            Ui.AddActionButtons(dgvLowStocksAlert, ("Restock", RestockLow));
            Ui.AddActionButtons(dgvRecentProducts, ("Edit", EditRecent));

            Ui.OnClick(() => Nav.GoTo(this, new AdminProducts()), lblTotalProducts);
            Ui.OnClick(() => { AdminReports.StartWith = 1; Nav.GoTo(this, new AdminReports()); }, lblLowStocks);
            Ui.OnClick(() => Nav.GoTo(this, new AdminSuppliers()), lblSuppliers);
            Ui.OnClick(() => CategoriesForm.Open(this), lblCategories);

            Load += (s, e) =>
            {
                BuildSalesStrip();
                LoadDashboard(false);
                Ui.AutoRefresh(this, StoreInfo.RefreshSeconds * 2, () => LoadDashboard(true));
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

        private Label _salesValue, _ordersValue, _bestValue;

        private void BuildSalesStrip()
        {
            Control host = dgvRecentProducts.Parent;
            if (host == null) return;

            const int stripHeight = 56;
            dgvRecentProducts.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            dgvRecentProducts.Height = 205;
            BuildOutOfStock(host, stripHeight);

            var strip = new TableLayoutPanel();
            strip.BackColor = Color.Cornsilk;
            strip.ColumnCount = 3;
            strip.RowCount = 1;
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            strip.Location = new Point(dgvRecentProducts.Left, host.Height - stripHeight - 10);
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

        private Label _outTitle;
        private readonly DataGridView _outGrid = new DataGridView();

        private void BuildOutOfStock(Control host, int stripHeight)
        {
            int top = dgvRecentProducts.Bottom + 10;

            _outTitle = new Label();
            _outTitle.Text = "Out of Stock";
            _outTitle.Font = new Font("Bahnschrift SemiCondensed", 14F, FontStyle.Bold);
            _outTitle.ForeColor = Color.Firebrick;
            _outTitle.AutoSize = false;
            _outTitle.Location = new Point(dgvRecentProducts.Left, top);
            _outTitle.Size = new Size(dgvRecentProducts.Width - 110, 30);
            _outTitle.TextAlign = ContentAlignment.MiddleLeft;
            _outTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var view = new LinkLabel();
            view.Text = "View report";
            view.AutoSize = false;
            view.Size = new Size(100, 30);
            view.TextAlign = ContentAlignment.MiddleRight;
            view.Location = new Point(dgvRecentProducts.Right - 100, top);
            view.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            view.LinkClicked += (s, e) => { AdminReports.StartWith = 11; Nav.GoTo(this, new AdminReports()); };

            DataGridView src = dgvRecentProducts;
            _outGrid.Location = new Point(src.Left, top + 34);
            _outGrid.Size = new Size(src.Width, Math.Max(100, host.Height - stripHeight - 16 - (top + 34) - 6));
            _outGrid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _outGrid.BackgroundColor = src.BackgroundColor;
            _outGrid.BorderStyle = src.BorderStyle;
            _outGrid.GridColor = src.GridColor;
            _outGrid.EnableHeadersVisualStyles = src.EnableHeadersVisualStyles;
            _outGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle(src.ColumnHeadersDefaultCellStyle);
            _outGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _outGrid.ColumnHeadersHeight = src.ColumnHeadersHeight;
            _outGrid.DefaultCellStyle = new DataGridViewCellStyle(src.DefaultCellStyle);
            _outGrid.RowsDefaultCellStyle = new DataGridViewCellStyle(src.RowsDefaultCellStyle);
            _outGrid.RowHeadersVisible = false;
            _outGrid.AllowUserToResizeRows = false;
            _outGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            Ui.PrepareGrid(_outGrid);
            foreach (string h in new[] { "Code", "Product", "Category", "Supplier" })
                _outGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, SortMode = DataGridViewColumnSortMode.NotSortable });
            Ui.AddActionButtons(_outGrid, ("Restock", RestockLow));

            host.Controls.Add(_outTitle);
            host.Controls.Add(view);
            host.Controls.Add(_outGrid);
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

                lblTotalProducts.Text = Db.Count("SELECT COUNT(*) FROM Products WHERE IsArchived = 0").ToString();
                lblLowStocks.Text  = Db.Count("SELECT COUNT(*) FROM vw_LowStockAlerts WHERE ProductID IN (SELECT ProductID FROM Products WHERE IsArchived = 0)").ToString();
                lblSuppliers.Text  = Db.Count("SELECT COUNT(*) FROM Suppliers WHERE IsArchived = 0").ToString();
                lblCategories.Text  = Db.Count("SELECT COUNT(*) FROM Categories WHERE IsArchived = 0").ToString();

                Ui.Fill(dgvRecentProducts, Repo.RecentProducts(15), r => new object[]
                {
                    r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]),
                    r["CategoryName"], r["SupplierName"],
                    Ui.Peso(Convert.ToDecimal(r["UnitPrice"])), r["Status"]
                }, "ProductID");

                DataTable outs = Repo.OutOfStock();
                if (_outTitle != null)
                {
                    _outTitle.Text = outs.Rows.Count == 0 ? "Out of Stock" : "Out of Stock (" + outs.Rows.Count + ")";
                    Ui.Fill(_outGrid, outs, r => new object[]
                    {
                        r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]), r["CategoryName"], r["SupplierName"]
                    }, "ProductID");
                }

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
