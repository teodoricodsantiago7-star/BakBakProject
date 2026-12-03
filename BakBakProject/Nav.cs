using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace BakBakProject
{
    /// <summary>
    /// Handles moving between forms, sidebar wiring, logout, and the user badge.
    /// The app runs on an ApplicationContext so any form can be the "main" form
    /// and the app only exits when the current one is closed.
    /// </summary>
    internal static class Nav
    {
        private static ApplicationContext _context;

        public static ApplicationContext CreateContext(Form first)
        {
            _context = new ApplicationContext(first);
            return _context;
        }

        /// <summary>Open <paramref name="next"/> in the same spot and close <paramref name="current"/>.</summary>
        public static void GoTo(Form current, Form next)
        {
            next.StartPosition = FormStartPosition.Manual;
            next.Location = current.Location;
            next.WindowState = current.WindowState;

            _context.MainForm = next;   // switch first so closing 'current' doesn't exit the app
            next.Show();
            current.Close();
        }

        public static void Logout(Form current)
        {
            bool pending = Cart.Count > 0 || HeldOrders.Count > 0;
            string question = pending
                ? (Cart.Count > 0 ? "This order has " + Cart.Count + " item(s) that haven't been placed yet.\r\n" : "") +
                  (HeldOrders.Count > 0 ? HeldOrders.Count + " held order(s) are waiting.\r\n" : "") +
                  "\r\nIf you log out now they will be discarded. Log out anyway?"
                : "Are you sure you want to log out?";
            var answer = MessageBox.Show(question, "Logout",
                MessageBoxButtons.YesNo, pending ? MessageBoxIcon.Warning : MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;

            Repo.Log("Logout", Session.Username);
            SavedSession.Forget(Session.UserId);
            Session.Clear();
            GoTo(current, new Login());
        }

        /// <summary>Signs out without asking (inactivity). Closes any open popup first.</summary>
        public static void ForceLogout(string reason)
        {
            Form main = _context == null ? null : _context.MainForm;
            if (main == null || main is Login) return;

            Repo.Log("Logout", Session.Username + " (" + reason + ")");
            SavedSession.Forget(Session.UserId);
            Session.Clear();

            foreach (Form f in new System.Collections.Generic.List<Form>(Application.OpenForms.Cast<Form>()))
                if (f != main && f.Modal) f.Close();     // payment / receipt / price popups

            GoTo(main, new Login());
            MessageBox.Show("You were logged out because of " + reason + ".", "BakBak",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>Re-opens the same screen so it shows fresh data.</summary>
        public static void Reload(Form current)
        {
            GoTo(current, (Form)Activator.CreateInstance(current.GetType()));
        }

        // Sidebar wiring. Buttons are found by their caption (Dashboard, Products, Orders, Logout ...),
        // so renaming a control in the designer does not break the navigation.

        private static List<Guna2Button> AllButtons(Control root)
        {
            var list = new List<Guna2Button>();
            Collect(root, list);
            return list;
        }

        private static void Collect(Control parent, List<Guna2Button> list)
        {
            foreach (Control c in parent.Controls)
            {
                var b = c as Guna2Button;
                if (b != null) list.Add(b);
                if (c.HasChildren) Collect(c, list);
            }
        }

        private static Guna2Button ByText(List<Guna2Button> buttons, string text)
        {
            return buttons.FirstOrDefault(b => string.Equals((b.Text ?? "").Trim(), text, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Admin screens: Dashboard / Products / Suppliers / Reports / Users / Settings / Logout + user badge.</summary>
        public static void WireAdmin(Form owner)
        {
            List<Guna2Button> all = AllButtons(owner);
            Link<AdminDashboard>(ByText(all, "Dashboard"), owner);
            Link<AdminProducts>(ByText(all, "Products"), owner);
            Link<AdminSuppliers>(ByText(all, "Suppliers"), owner);
            Link<AdminReports>(ByText(all, "Reports"), owner);
            Link<Users>(ByText(all, "Users"), owner);
            Link<AdminSettings>(ByText(all, "Settings"), owner);
            WireLogout(ByText(all, "Logout"), owner);
            ApplyUserBadge(owner);
        }

        /// <summary>Staff screens: Orders / Others / Chickens / Logout, Dine-in / Take-out + user badge.</summary>
        public static void WireStaff(Form owner)
        {
            List<Guna2Button> all = AllButtons(owner);
            Link<StaffChickens>(ByText(all, "Chickens"), owner);
            Link<StaffOthers>(ByText(all, "Others"), owner);
            Link<Orders>(ByText(all, "Orders"), owner);
            WireLogout(ByText(all, "Logout"), owner);
            WireOrderType(ByText(all, "Dine-in"), ByText(all, "Take-out"));
            ApplyUserBadge(owner);
        }

        private static void WireLogout(Control logout, Form owner)
        {
            if (logout == null) return;
            logout.Cursor = Cursors.Hand;
            logout.Click += (s, e) => Logout(owner);
        }

        private static void Link<T>(Control button, Form owner) where T : Form, new()
        {
            if (button == null) return;
            button.Cursor = Cursors.Hand;
            button.Click += (s, e) =>
            {
                if (owner is T) return;          // already on this page
                GoTo(owner, new T());
            };
        }

        // Header badge: the label in the top-right panel (label13) shows who is signed in

        private static void ApplyUserBadge(Form form)
        {
            Label badge = form.Controls.Find("label13", true).OfType<Label>().FirstOrDefault();
            if (badge == null || Session.Role == UserRole.None) return;   // e.g. opened straight from the designer

            badge.Text = Session.DisplayName;
            badge.AutoSize = false;
            Control logout = badge.Parent == null ? null :
                badge.Parent.Controls.OfType<Control>().FirstOrDefault(c => c is Guna2Button);
            badge.Width = logout != null ? Math.Max(60, logout.Left - badge.Left - 6) : 160;
            badge.AutoEllipsis = true;

            // click the name for the account menu
            var menu = new ContextMenuStrip();
            menu.Items.Add("My profile...", null, (s, e) => ProfileForm.Open(form, Session.UserId));
            menu.Items.Add("Change my password...", null, (s, e) => DataTools.ChangeMyPassword(form));
            menu.Items.Add("Recovery key...", null, (s, e) => DataTools.NewRecoveryKey(form));
            if (Session.Role == UserRole.Admin)
            {
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Settings...", null, (s, e) =>
                {
                    if (!(form is AdminSettings)) GoTo(form, new AdminSettings());
                });
            }

            new ToolTip().SetToolTip(badge, (Session.Role == UserRole.Admin ? "Admin" : "Staff") + " - click for account options");
            badge.Cursor = Cursors.Hand;
            badge.Click += (s, e) => menu.Show(Cursor.Position);
        }

        // Keyboard shortcuts on the staff screens: F2 place order, F3 hold, F4 recall, + / - quantity, Delete remove
        public static void WireShortcuts(Form form, CartPanel cart)
        {
            form.KeyPreview = true;
            form.KeyDown += (s, e) =>
            {
                if (form.ActiveControl is TextBoxBase) return;   // typing in a search box
                bool inCart = cart.ContainsFocus;                 // + - Delete only act while the cart has focus
                bool handled = true;
                switch (e.KeyCode)
                {
                    case Keys.F2: cart.PlaceOrderNow(); break;
                    case Keys.F3: cart.HoldNow(); break;
                    case Keys.F4: cart.RecallNow(); break;
                    case Keys.Add:
                    case Keys.Oemplus: if (inCart) cart.ChangeNow(+1); else handled = false; break;
                    case Keys.Subtract:
                    case Keys.OemMinus: if (inCart) cart.ChangeNow(-1); else handled = false; break;
                    case Keys.Delete: if (inCart) cart.RemoveNow(); else handled = false; break;
                    default: handled = false; break;
                }
                if (handled) { e.Handled = true; e.SuppressKeyPress = true; }
            };
        }

        // Dine-in / Take-out toggle

        public static void WireOrderType(Guna2Button dineIn, Guna2Button takeOut)
        {
            if (dineIn == null || takeOut == null) return;
            var selected = Color.FromArgb(255, 255, 128);

            Action refresh = () =>
            {
                dineIn.FillColor = Session.CurrentOrderType == OrderType.DineIn ? selected : Color.White;
                takeOut.FillColor = Session.CurrentOrderType == OrderType.TakeOut ? selected : Color.White;
            };

            dineIn.Click += (s, e) => { Session.CurrentOrderType = OrderType.DineIn; refresh(); };
            takeOut.Click += (s, e) => { Session.CurrentOrderType = OrderType.TakeOut; refresh(); };

            refresh();
        }
    }
}
