using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    public partial class AdminSuppliers : Form
    {
        public AdminSuppliers()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            Ui.PrepareGrid(dgvSuppliers);
            Ui.SetupSearch(txtSearchSuppliers, pictureBox3,
                "Search by Supplier Code, Name, Contact, or City", LoadSuppliers);
            Ui.AddActionButtons(dgvSuppliers, ("Edit", EditSupplier), ("Archive", ArchiveSupplier));
            Ui.OnClick(AddSupplier, btnAddSupplier, pictureBox2);   // the icon sits on top of the button

            Load += (s, e) => LoadSuppliers("");
        }

        private void Reload()
        {
            LoadSuppliers(txtSearchSuppliers.Text.Trim());
        }

        private void LoadSuppliers(string search)
        {
            try
            {
                Ui.Fill(dgvSuppliers, Repo.Suppliers(search), r => new object[]
                {
                    r["SupplierID"], r["SupplierCode"], r["Name"],
                    r["ContactPerson"], r["ContactNumber"], r["City"]
                }, "SupplierID");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load suppliers.", ex);
            }
        }

        private void AddSupplier()
        {
            try { if (Dialogs.Supplier(this, null)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not add the supplier.", ex); }
        }

        private void EditSupplier(int id)
        {
            try { if (Dialogs.Supplier(this, id)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not edit the supplier.", ex); }
        }

        private void ArchiveSupplier(int id)
        {
            try
            {
                int products = Repo.ProductCountForSupplier(id);
                if (products > 0)
                {
                    Ui.Warn("This supplier still has " + products + " active product(s).\r\n\r\n" +
                            "Archive those products (or give them another supplier) first.");
                    return;
                }

                if (!Ui.Confirm("Move this supplier to the archive?\r\n\r\nIt stays in the database and can be restored in Settings > Archive.",
                                "Archive supplier")) return;

                Repo.ArchiveSupplier(id);
                Reload();
            }
            catch (InvalidOperationException ex)
            {
                Ui.Warn(ex.Message);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not archive the supplier.", ex);
            }
        }
    }
}
