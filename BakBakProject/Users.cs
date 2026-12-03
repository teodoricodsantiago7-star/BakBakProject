using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    public partial class Users : Form
    {
        public Users()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            Ui.PrepareGrid(dgvUsers);
            Ui.SetupSearch(txtSearchUsers, pictureBox3,
                "Search by Full Name, Username, or Role", LoadUsers);
            Ui.AddActionButtons(dgvUsers, ("View", id => ProfileForm.Open(this, id)), ("Edit", EditUser), ("Archive", ArchiveUser));
            Ui.OnClick(AddUser, btnAddUser, pictureBox2);   // the icon sits on top of the button

            Load += (s, e) => LoadUsers("");
        }

        private void Reload()
        {
            LoadUsers(txtSearchUsers.Text.Trim());
        }

        private void LoadUsers(string search)
        {
            try
            {
                // Grid columns: User ID, Full Name, Username (column is still named prodCategory), Role, Status
                Ui.Fill(dgvUsers, Repo.Users(search), r => new object[]
                {
                    r["UserID"], r["FullName"], r["Username"], r["Role"], r["Status"]
                }, "UserID");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load users.", ex);
            }
        }

        private void AddUser()
        {
            try { if (Dialogs.User(this, null)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not add the user.", ex); }
        }

        private void EditUser(int id)
        {
            try { if (Dialogs.User(this, id)) Reload(); }
            catch (Exception ex) { Ui.ShowError("Could not edit the user.", ex); }
        }

        private void ArchiveUser(int id)
        {
            try
            {
                if (id == Session.UserId)
                {
                    Ui.Warn("You can't archive the account you are signed in with.");
                    return;
                }

                DataRow user = Repo.User(id);
                if (user == null) { Reload(); return; }

                bool activeAdmin = Convert.ToString(user["Role"]) == "Admin" && Convert.ToString(user["Status"]) == "Active";
                if (activeAdmin && Repo.ActiveAdminCount(id) == 0)
                {
                    Ui.Warn("This is the last active admin, so it can't be archived.");
                    return;
                }

                if (!Ui.Confirm("Move user '" + Convert.ToString(user["Username"]) + "' to the archive?\r\n\r\n" +
                                "They can no longer sign in, but their orders keep their name. " +
                                "You can restore the account in Settings > Archive.", "Archive user")) return;

                Repo.ArchiveUser(id);
                Reload();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not archive the user.", ex);
            }
        }
    }
}
