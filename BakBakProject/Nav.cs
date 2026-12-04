using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace BakBakProject
{
    internal static class Nav
    {
        private static ApplicationContext _context;

        public static ApplicationContext CreateContext(Form first)
        {
            _context = new ApplicationContext(first);
            return _context;
        }

        public static void GoTo(Form current, Form next)
        {
            next.StartPosition = FormStartPosition.Manual;
            next.Location = current.Location;
            next.WindowState = next is Login ? current.WindowState : FormWindowState.Maximized;

            _context.MainForm = next;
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

        public static void ForceLogout(string reason)
        {
            Form main = _context == null ? null : _context.MainForm;
            if (main == null || main is Login) return;

            Repo.Log("Logout", Session.Username + " (" + reason + ")");
            SavedSession.Forget(Session.UserId);
            Session.Clear();

            foreach (Form f in new System.Collections.Generic.List<Form>(Application.OpenForms.Cast<Form>()))
                if (f != main && f.Modal) f.Close();

            GoTo(main, new Login());
            MessageBox.Show("You were logged out because of " + reason + ".", "BakBak",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Reload(Form current)
        {
            GoTo(current, (Form)Activator.CreateInstance(current.GetType()));
        }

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
                if (owner is T) return;
                GoTo(owner, new T());
            };
        }

        private static void ApplyUserBadge(Form form)
        {
            Label badge = form.Controls.Find("label13", true).OfType<Label>().FirstOrDefault();
            if (badge == null || Session.Role == UserRole.None) return;

            badge.Text = Session.DisplayName;
            badge.AutoSize = false;
            Control logout = badge.Parent == null ? null :
                badge.Parent.Controls.OfType<Control>().FirstOrDefault(c => c is Guna2Button);
            badge.Width = logout != null ? Math.Max(60, logout.Left - badge.Left - 6) : 160;
            badge.AutoEllipsis = true;
            Font baseFont = badge.Font;
            float size = baseFont.Size;
            while (size > 8F && TextRenderer.MeasureText(badge.Text, new Font(baseFont.FontFamily, size, baseFont.Style)).Width > badge.Width) size -= 0.5F;
            if (size != baseFont.Size) badge.Font = new Font(baseFont.FontFamily, size, baseFont.Style);

            var menu = new ContextMenuStrip();
            menu.Items.Add("My profile...", null, (s, e) => ProfileForm.Open(form, Session.UserId));
            menu.Items.Add("Change my password...", null, (s, e) => DataTools.ChangeMyPassword(form));
            menu.Items.Add("Recovery key...", null, (s, e) => DataTools.NewRecoveryKey(form));
            menu.Items.Add("Activity log...", null, (s, e) => ActivityForm.Open(form));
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

        public static void WireShortcuts(Form form, CartPanel cart)
        {
            form.KeyPreview = true;
            form.KeyDown += (s, e) =>
            {
                if (form.ActiveControl is TextBoxBase) return;
                bool inCart = cart.ContainsFocus;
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
