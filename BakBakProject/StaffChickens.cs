using System.Data;
using System.Data.SqlClient;

namespace BakBakProject
{
    public partial class StaffChickens : Form
    {
        public StaffChickens()
        {
            InitializeComponent();
            Nav.WireStaff(this);

            CartPanel cart = CartPanel.Attach(guna2Panel35, 122);
            Nav.WireShortcuts(this, cart);

            Load += (s, e) =>
            {
                try
                {
                    Action refresh = MenuBinder.Bind(this, false);
                    cart.OrderPlaced += (s2, e2) => refresh();   // stock changed after an order
                    Ui.AutoRefresh(this, StoreInfo.RefreshSeconds, refresh);           // prices / stock changed by someone else
                }
                catch (Exception ex)
                {
                    Ui.ShowError("Could not load the menu.", ex);
                }
            };
        }
    }
}
