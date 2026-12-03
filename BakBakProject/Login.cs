using System;
using System.Drawing;
using System.Windows.Forms;

namespace BakBakProject
{
    public partial class Login : Form
    {
        private static readonly Color SelectedColor = Color.FromArgb(255, 255, 128);

        private UserRole _selectedRole = UserRole.Admin;

        public Login()
        {
            InitializeComponent();

            // Real placeholders instead of pre-filled text the user has to delete
            guna2TextBox1.DefaultText = "";
            guna2TextBox1.Text = "";
            guna2TextBox1.PlaceholderText = "Username";
            guna2TextBox2.DefaultText = "";
            guna2TextBox2.Text = "";
            guna2TextBox2.PlaceholderText = "Password";
            guna2TextBox2.UseSystemPasswordChar = true;
            Ui.AddPasswordToggle(guna2TextBox2);   // eye icon: show / hide password

            guna2Button3.Text = "Sign In";

            guna2Button1.Click += (s, e) => SelectRole(UserRole.Admin);   // ADMIN
            guna2Button2.Click += (s, e) => SelectRole(UserRole.Staff);   // STAFF
            guna2Button3.Click += (s, e) => SignIn();                     // Sign In

            guna2TextBox1.KeyDown += EnterKeySignsIn;
            guna2TextBox2.KeyDown += EnterKeySignsIn;

            SelectRole(UserRole.Admin);
            AddForgotLink();
            AddRememberAndCapsLock();

            CenterWhenResized();

            Shown += (s, e) => DataTools.CheckSchema(this);   // warns if AddFeatures.sql was not run
        }

        // Keep the picture + sign-in card centered, also when the window is maximized / full screen
        private void CenterWhenResized()
        {
            Rectangle group = Rectangle.Union(pictureBox1.Bounds, guna2Panel4.Bounds);
            Point pic = pictureBox1.Location, card = guna2Panel4.Location;
            Action center = () =>
            {
                int dx = Math.Max(0, (ClientSize.Width - group.Width) / 2) - group.X;
                int dy = Math.Max(0, (ClientSize.Height - group.Height) / 2) - group.Y;
                pictureBox1.Location = new Point(pic.X + dx, pic.Y + dy);
                guna2Panel4.Location = new Point(card.X + dx, card.Y + dy);
            };
            Load += (s, e) => center();
            Resize += (s, e) => center();
            Shown += (s, e) => center();
        }

        private CheckBox _remember;
        private Label _caps;

        // "Remember username" tick box and a Caps Lock warning (built in code)
        private void AddRememberAndCapsLock()
        {
            _remember = new CheckBox();
            _remember.Text = "Remember username";
            _remember.AutoSize = true;
            _remember.BackColor = Color.Transparent;
            _remember.Cursor = Cursors.Hand;
            _remember.Location = new Point(guna2Button3.Right - 150, guna2Button3.Bottom + 8);
            guna2Button3.Parent.Controls.Add(_remember);
            _remember.BringToFront();

            string last = StoreInfo.LastUser();
            if (last.Length > 0)
            {
                guna2TextBox1.Text = last;
                _remember.Checked = true;
                Shown += (s, e) => guna2TextBox2.Focus();
            }

            _caps = new Label();
            _caps.Text = "Caps Lock is on";
            _caps.AutoSize = true;
            _caps.ForeColor = Color.Firebrick;
            _caps.BackColor = Color.Transparent;
            _caps.Visible = false;
            _caps.Location = new Point(guna2Button3.Left, guna2Button3.Bottom + 34);   // below the links, overlaps nothing
            guna2TextBox2.Parent.Controls.Add(_caps);
            _caps.BringToFront();

            Action check = () => _caps.Visible = Control.IsKeyLocked(Keys.CapsLock);
            guna2TextBox2.KeyUp += (s, e) => check();
            guna2TextBox2.GotFocus += (s, e) => check();
            guna2TextBox2.LostFocus += (s, e) => _caps.Visible = false;
        }

        // "Forgot password?" under the Sign In button (built in code, no designer change)
        private void AddForgotLink()
        {
            var link = new LinkLabel();
            link.Text = "Forgot password?";
            link.AutoSize = true;
            link.BackColor = Color.Transparent;
            link.Cursor = Cursors.Hand;
            link.Location = new Point(guna2Button3.Left, guna2Button3.Bottom + 10);
            link.LinkClicked += (s, e) => DataTools.ForgotPassword(this);
            guna2Button3.Parent.Controls.Add(link);
            link.BringToFront();
        }

        private void SelectRole(UserRole role)
        {
            _selectedRole = role;
            guna2Button1.FillColor = role == UserRole.Admin ? SelectedColor : Color.White;
            guna2Button2.FillColor = role == UserRole.Staff ? SelectedColor : Color.White;
        }

        private void EnterKeySignsIn(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            SignIn();
        }

        private void SignIn()
        {
            string username = guna2TextBox1.Text.Trim();
            string password = guna2TextBox2.Text;

            if (username.Length == 0 || password.Length == 0)
            {
                MessageBox.Show("Please enter your username and password.", "Login",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int userId = 0;
            string fullName = "";
            int minutesLeft = 0;
            LoginResult result;

            try
            {
                result = Auth.TryLogin(_selectedRole, username, password, out userId, out fullName, out minutesLeft);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not reach the database. Check the connection string in App.config.", ex);
                return;
            }

            if (result == LoginResult.Locked)
            {
                MessageBox.Show("Too many wrong passwords. This account is locked for about " + minutesLeft +
                    " more minute(s). Please try again later or ask an admin.", "Account locked",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                guna2TextBox2.Clear();
                return;
            }

            if (result != LoginResult.Ok)
            {
                MessageBox.Show("Invalid username, password, or role.", "Login failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                guna2TextBox2.Clear();
                guna2TextBox2.Focus();
                return;
            }

            Session.SignIn(userId, _selectedRole, username, fullName);
            Repo.Log(userId, "Login", username + " (" + _selectedRole + ")");
            StoreInfo.RememberUser(_remember != null && _remember.Checked ? username : "");

            try { Repo.FixProductStatuses(); } catch (Exception) { }
            SavedSession.Save(userId);                   // stay signed in if the program is closed without logging out
            DataTools.EnsureRecoveryKey(this);           // first sign-in: shows the recovery key once (admin and staff)

            if (_selectedRole == UserRole.Admin)
            {
                DataTools.ShowAdminAlerts(this);     // low stock / expiring / sales so far
                DataTools.AutoBackup();              // once a day, in the background
                Nav.GoTo(this, new AdminDashboard());
            }
            else
                Nav.GoTo(this, new StaffChickens());
        }
    }
}
