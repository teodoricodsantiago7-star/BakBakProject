using System.Data;

namespace BakBakProject
{
    /// <summary>
    /// Profile of a user: who they are, today's and all-time numbers, last sign-in and recent activity.
    /// Your own profile (name menu) also has "Change password"; admins can view anyone's from Users.
    /// </summary>
    internal sealed class ProfileForm : Form
    {
        private static readonly Color Yellow = Color.FromArgb(255, 255, 128);

        public static void Open(IWin32Window owner, int userId)
        {
            try
            {
                using (var form = new ProfileForm(userId))
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not open the profile.", ex);
            }
        }

        private ProfileForm(int userId)
        {
            DataRow me = Repo.User(userId);
            if (me == null) throw new InvalidOperationException("That user no longer exists.");
            DataRow sum = Repo.UserSummary(userId);
            DataRow more = RepoExtras.ProfileExtra(userId);
            DataTable recent = RepoExtras.RecentActivity(userId, 10);

            bool own = userId == Session.UserId;
            string name = Convert.ToString(me["FullName"]);
            string role = Convert.ToString(me["Role"]);
            string status = Convert.ToString(me["Status"]);

            Text = own ? "My profile" : "Profile - " + name;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.Cornsilk;
            Font = new Font("Segoe UI", 10F);
            ClientSize = new Size(560, 600);

            // avatar with initials
            string initials = Initials(name);
            var avatar = new Panel { Location = new Point(24, 20), Size = new Size(76, 76), BackColor = Color.Transparent };
            avatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Yellow)) e.Graphics.FillEllipse(b, 1, 1, 73, 73);
                using (var p = new Pen(Color.Black, 2)) e.Graphics.DrawEllipse(p, 1, 1, 73, 73);
                using (var f = new Font("Segoe UI", 22F, FontStyle.Bold))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    e.Graphics.DrawString(initials, f, Brushes.Black, new RectangleF(0, 0, 76, 76), fmt);
            };
            Controls.Add(avatar);

            Controls.Add(new Label
            {
                Text = name, Location = new Point(116, 26), Size = new Size(420, 36),
                Font = new Font("Bahnschrift SemiCondensed", 20F, FontStyle.Bold), AutoEllipsis = true
            });
            Controls.Add(new Label
            {
                Text = role + "   -   " + status + (own ? "   -   (you)" : ""),
                Location = new Point(118, 66), Size = new Size(420, 26), ForeColor = Color.DimGray
            });

            // details
            int y = 114;
            Action<string, string> line = (caption, value) =>
            {
                Controls.Add(new Label { Text = caption, Location = new Point(28, y), Size = new Size(170, 24), ForeColor = Color.DimGray });
                Controls.Add(new Label { Text = value, Location = new Point(204, y), Size = new Size(330, 24), Font = new Font("Segoe UI", 10F, FontStyle.Bold), AutoEllipsis = true });
                y += 28;
            };
            Action<string> heading = text =>
            {
                y += 6;
                Controls.Add(new Label { Text = text, Location = new Point(24, y), Size = new Size(500, 26), Font = new Font("Segoe UI", 11F, FontStyle.Bold) });
                y += 30;
            };

            heading("Account");
            line("Username", Convert.ToString(me["Username"]));
            line("Last sign-in", more["LastLogin"] == DBNull.Value ? "-" : Convert.ToDateTime(more["LastLogin"]).ToString("MMM dd, yyyy  hh:mm tt"));

            heading("Today");
            line("Orders", Convert.ToString(sum["OrdersToday"]));
            line("Sales", Ui.Peso(Convert.ToDecimal(sum["SalesToday"])));
            line("Voided orders", Convert.ToString(sum["VoidedToday"]));

            heading("Overall");
            line("Sales, last 7 days", Ui.Peso(Convert.ToDecimal(more["SalesWeek"])));
            line("Sales, all time", Ui.Peso(Convert.ToDecimal(more["SalesAllTime"])));
            line("Orders, all time", Convert.ToString(sum["OrdersAllTime"]));

            heading("Recent activity");
            var list = new ListView();
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            list.Location = new Point(24, y);
            list.Size = new Size(512, 600 - y - 70);
            list.Columns.Add("When", 130);
            list.Columns.Add("Action", 120);
            list.Columns.Add("Detail", 240);
            foreach (DataRow r in recent.Rows)
            {
                var item = new ListViewItem(Convert.ToDateTime(r["CreatedAt"]).ToString("MMM dd  hh:mm tt"));
                item.SubItems.Add(Convert.ToString(r["Action"]));
                item.SubItems.Add(Convert.ToString(r["Detail"]));
                list.Items.Add(item);
            }
            Controls.Add(list);

            int bottom = 600 - 52;
            if (own)
            {
                var pw = new Button
                {
                    Text = "Change password...", Size = new Size(180, 36), Location = new Point(24, bottom),
                    FlatStyle = FlatStyle.Flat, BackColor = Yellow, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Cursor = Cursors.Hand
                };
                pw.Click += (s, e) => DataTools.ChangeMyPassword(this);
                Controls.Add(pw);
            }

            var close = new Button
            {
                Text = "Close", Size = new Size(110, 36), Location = new Point(426, bottom),
                FlatStyle = FlatStyle.Flat, BackColor = Color.White, DialogResult = DialogResult.Cancel
            };
            Controls.Add(close);
            CancelButton = close;
        }

        private static string Initials(string name)
        {
            string[] parts = (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0].Substring(0, 1).ToUpperInvariant();
            return (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
        }
    }
}
