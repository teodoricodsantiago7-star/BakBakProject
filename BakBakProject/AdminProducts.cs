using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    public partial class AdminProducts : Form
    {
        public AdminProducts()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            Ui.PrepareGrid(dgvRecentProducts);
            Ui.SetupSearch(txtSearchProducts, pictureBox3,
                "Search by Product Code, Name, or Category", LoadProducts);
            // stock count, right after the price
            var stockCol = new DataGridViewTextBoxColumn();
            stockCol.Name = "colStock";
            stockCol.HeaderText = "Stock";
            stockCol.SortMode = DataGridViewColumnSortMode.NotSortable;
            stockCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dgvRecentProducts.Columns.Insert(Math.Min(5, dgvRecentProducts.Columns.Count), stockCol);
            Ui.AddActionButtons(dgvRecentProducts,
                ("Edit", EditProduct), ("Restock", RestockProduct), ("Waste", WastageProduct), ("Archive", ArchiveProduct));
            Ui.OnClick(AddProduct, btnAddProduct, pictureBox2);   // the icon sits on top of the button

            Load += (s, e) => LoadProducts("");
        }

        private Font _boldFont;

        private void pictureBox2_Click(object sender, EventArgs e)
        {

        }

        private void Reload()
        {
            LoadProducts(txtSearchProducts.Text.Trim());
        }

        private void LoadProducts(string search)
        {
            try
            {
                DataTable table = Repo.Products(search);
                Ui.Fill(dgvRecentProducts, table, r => new object[]
                {
                    r["ProductCode"], Ui.ProductName(r["Name"], r["SizeOrVariant"]),
                    r["CategoryName"], r["SupplierName"],
                    Ui.Peso(Convert.ToDecimal(r["UnitPrice"])), r["CurrentStock"], r["Status"]
                }, "ProductID");

                // low stock in red, out of stock in bold red
                for (int i = 0; i < table.Rows.Count && i < dgvRecentProducts.Rows.Count; i++)
                {
                    int stock = Convert.ToInt32(table.Rows[i]["CurrentStock"]);
                    int min = Convert.ToInt32(table.Rows[i]["MinimumStockThreshold"]);
                    DataGridViewCell cell = dgvRecentProducts.Rows[i].Cells["colStock"];
                    if (stock <= 0) { cell.Style.ForeColor = Color.Firebrick; cell.Style.Font = _boldFont ?? (_boldFont = new Font(dgvRecentProducts.Font, FontStyle.Bold)); }
                    else if (stock <= min) cell.Style.ForeColor = Color.Firebrick;

                    string status = Convert.ToString(table.Rows[i]["Status"]);
                    DataGridViewCell st = dgvRecentProducts.Rows[i].Cells["prodStats"];
                    st.Style.ForeColor = status == "Available" ? Color.SeaGreen : status == "Out of Stock" ? Color.Firebrick : Color.DimGray;
                }
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load products.", ex);
            }
        }

        private void AddProduct()
        {
            try { if (Dialogs.Product(this, null)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not add the product.", ex); }
        }

        private void EditProduct(int id)
        {
            try { if (Dialogs.Product(this, id)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not edit the product.", ex); }
        }

        private void WastageProduct(int id)
        {
            try { if (Dialogs.Wastage(this, id)) Reload(); }
            catch (InvalidOperationException ex) { Ui.Warn(ex.Message); }
            catch (Exception ex) { Ui.ShowError("Could not record the wastage.", ex); }
        }

        private void RestockProduct(int id)
        {
            try { if (Dialogs.Restock(this, id)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not restock the product.", ex); }
        }

        private void ArchiveProduct(int id)
        {
            try
            {
                if (!Ui.Confirm("Move this product to the archive?\r\n\r\nIt is not deleted: it stays in the database " +
                                "(past sales and stock history keep it) and can be restored in Settings > Archive.",
                                "Archive product")) return;

                Repo.ArchiveProduct(id);
                Reload();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not archive the product.", ex);
            }
        }
    }
}
