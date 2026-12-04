using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BakBakProject
{
    internal static class Discounts
    {
        public static void EnsureSchema()
        {
            Db.Execute(
                "IF OBJECT_ID('dbo.DiscountTypes', 'U') IS NULL " +
                "CREATE TABLE dbo.DiscountTypes (" +
                "DiscountTypeID INT IDENTITY(1,1) PRIMARY KEY, " +
                "Name NVARCHAR(60) NOT NULL UNIQUE, " +
                "Pct DECIMAL(5,2) NOT NULL CHECK (Pct > 0 AND Pct <= 100), " +
                "RequiresCard BIT NOT NULL DEFAULT 1, " +
                "IsActive BIT NOT NULL DEFAULT 1, " +
                "CreatedAt DATETIME NOT NULL DEFAULT GETDATE())");
            Db.Execute(
                "IF NOT EXISTS (SELECT 1 FROM dbo.DiscountTypes) " +
                "INSERT INTO dbo.DiscountTypes (Name, Pct, RequiresCard) VALUES " +
                "('Senior Citizen', " + StoreInfo.SeniorPct + ", 1), ('PWD', " + StoreInfo.SeniorPct + ", 1), " +
                "('Solo Parent', 10, 1), ('Member Card', 10, 1)");
            Db.Execute(
                "IF COL_LENGTH('dbo.Orders', 'DiscountCardNo') IS NULL " +
                "ALTER TABLE dbo.Orders ADD DiscountCardNo NVARCHAR(40) NULL, DiscountHolder NVARCHAR(100) NULL, DiscountTypeID INT NULL");
        }

        public static DataTable All()
        {
            return Db.Query(
                "SELECT d.DiscountTypeID, d.Name, d.Pct, d.RequiresCard, d.IsActive, " +
                "(SELECT COUNT(*) FROM Orders o WHERE o.DiscountTypeID = d.DiscountTypeID AND o.Status = 'Completed') AS Used " +
                "FROM DiscountTypes d ORDER BY d.IsActive DESC, d.Name");
        }

        public static DataTable Active()
        {
            return Db.Query("SELECT DiscountTypeID, Name, Pct, RequiresCard FROM DiscountTypes WHERE IsActive = 1 ORDER BY Name");
        }

        public static DataRow Get(int id)
        {
            DataTable t = Db.Query("SELECT DiscountTypeID, Name, Pct, RequiresCard, IsActive FROM DiscountTypes WHERE DiscountTypeID = @id",
                Db.P("@id", id));
            return t.Rows.Count > 0 ? t.Rows[0] : null;
        }

        public static void Save(int? id, string name, decimal pct, bool requiresCard, bool active)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new InvalidOperationException("Enter a name for the discount.");
            if (pct <= 0 || pct > 100) throw new InvalidOperationException("The percentage must be above 0 and at most 100.");

            object dup = Db.Scalar("SELECT COUNT(*) FROM DiscountTypes WHERE Name = @n AND DiscountTypeID <> @id",
                Db.P("@n", name), Db.P("@id", id ?? 0));
            if (Convert.ToInt32(dup) > 0) throw new InvalidOperationException("There is already a discount called \"" + name + "\".");

            if (id.HasValue)
                Db.Execute("UPDATE DiscountTypes SET Name = @n, Pct = @p, RequiresCard = @r, IsActive = @a WHERE DiscountTypeID = @id",
                    Db.P("@n", name), Db.P("@p", pct), Db.P("@r", requiresCard), Db.P("@a", active), Db.P("@id", id.Value));
            else
                Db.Execute("INSERT INTO DiscountTypes (Name, Pct, RequiresCard, IsActive) VALUES (@n, @p, @r, @a)",
                    Db.P("@n", name), Db.P("@p", pct), Db.P("@r", requiresCard), Db.P("@a", active));

            Repo.Log(id.HasValue ? "Discount edited" : "Discount added",
                name + " " + pct.ToString("0.##") + "%" + (active ? "" : " (off)"));
        }

        public static void SetActive(int id, bool active)
        {
            DataRow r = Get(id);
            Db.Execute("UPDATE DiscountTypes SET IsActive = @a WHERE DiscountTypeID = @id", Db.P("@a", active), Db.P("@id", id));
            if (r != null) Repo.Log(active ? "Discount on" : "Discount off", Convert.ToString(r["Name"]));
        }

        public static bool Edit(IWin32Window owner, int? id)
        {
            DataRow row = id.HasValue ? Get(id.Value) : null;
            var dlg = new FieldDialog(id.HasValue ? "Edit discount" : "New discount");
            dlg.AddNote("Staff pick one of these at payment when the customer shows a discount card or ID.", 40);
            TextBox tbName = dlg.AddText("Name", row == null ? "" : Convert.ToString(row["Name"]), 60);
            NumericUpDown nPct = dlg.AddNumber("Percent off (%)", row == null ? 10m : Convert.ToDecimal(row["Pct"]), 2, 100m);
            ComboBox cbCard = dlg.AddCombo("Card / ID number",
                new[] { "Required", "Not needed" }, row != null && !Convert.ToBoolean(row["RequiresCard"]) ? "Not needed" : "Required");
            ComboBox cbOn = dlg.AddCombo("Status", new[] { "On", "Off" }, row != null && !Convert.ToBoolean(row["IsActive"]) ? "Off" : "On");

            dlg.Saver = () =>
            {
                try
                {
                    Save(id, tbName.Text, nPct.Value, Convert.ToString(cbCard.SelectedItem) == "Required",
                        Convert.ToString(cbOn.SelectedItem) == "On");
                    return true;
                }
                catch (Exception ex)
                {
                    Ui.Warn(Ui.DbMessage(ex));
                    return false;
                }
            };
            return dlg.Run(owner);
        }
    }

    internal sealed class ActivityForm : Form
    {
        private static readonly string[] StaffActions =
        {
            "Login", "Logout", "Sale", "Order voided", "Order refund", "Restock", "Wastage", "Day close", "Product status"
        };

        private readonly bool _full;
        private readonly DataGridView _grid = new DataGridView();
        private readonly TextBox _search = new TextBox();
        private readonly ComboBox _period = new ComboBox();
        private readonly ComboBox _action = new ComboBox();
        private readonly Label _count = new Label();

        public static void Open(IWin32Window owner)
        {
            try
            {
                using (var f = new ActivityForm(Session.Role == UserRole.Admin))
                    f.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not open the activity log.", ex);
            }
        }

        private ActivityForm(bool full)
        {
            _full = full;
            Text = full ? "Activity log - everything" : "Activity log";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(900, 560);
            MinimumSize = new Size(700, 400);
            BackColor = Color.Cornsilk;
            Font = new Font("Segoe UI", 9.5F);

            var top = new Panel { Dock = DockStyle.Top, Height = 74 };
            var note = new Label
            {
                Text = full ? "Every action recorded in the system, newest first."
                            : "Recent sales, voids, refunds, stock and sign-ins. Admins can see the complete log.",
                Location = new Point(12, 8), Size = new Size(860, 22), ForeColor = Color.DimGray,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AutoEllipsis = true
            };
            _search.Location = new Point(12, 38);
            _search.Width = 240;
            _period.Location = new Point(264, 38);
            _period.Width = 130;
            _period.DropDownStyle = ComboBoxStyle.DropDownList;
            _period.Items.AddRange(new object[] { "Today", "Last 7 days", "Last 30 days", "All" });
            _period.SelectedIndex = full ? 1 : 0;
            _action.Location = new Point(406, 38);
            _action.Width = 170;
            _action.DropDownStyle = ComboBoxStyle.DropDownList;
            _action.Items.Add("All actions");
            _count.Location = new Point(590, 40);
            _count.Size = new Size(290, 24);
            _count.TextAlign = ContentAlignment.MiddleRight;
            _count.ForeColor = Color.DimGray;
            _count.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            top.Controls.AddRange(new Control[] { note, _search, _period, _action, _count });

            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.White;
            _grid.RowHeadersVisible = false;
            _grid.AllowUserToResizeRows = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            Ui.PrepareGrid(_grid);
            AddColumn("When", 150, false);
            AddColumn("Who", 140, false);
            AddColumn("Action", 130, false);
            AddColumn("Detail", 380, true);

            Controls.Add(_grid);
            Controls.Add(top);

            LoadActions();
            _search.TextChanged += Changed;
            _period.SelectedIndexChanged += Changed;
            _action.SelectedIndexChanged += Changed;
            Load += (s, e) => Reload();
        }

        private void AddColumn(string title, int width, bool fill)
        {
            var c = new DataGridViewTextBoxColumn();
            c.HeaderText = title;
            c.FillWeight = width;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            _grid.Columns.Add(c);
        }

        private void LoadActions()
        {
            if (_full)
            {
                DataTable t = Db.Query("SELECT DISTINCT Action FROM ActivityLog ORDER BY Action");
                foreach (DataRow r in t.Rows) _action.Items.Add(Convert.ToString(r[0]));
            }
            else foreach (string a in StaffActions) _action.Items.Add(a);
            _action.SelectedIndex = 0;
        }

        private void Changed(object sender, EventArgs e)
        {
            Reload();
        }

        private void Reload()
        {
            try
            {
                DateTime? from = null;
                switch (_period.SelectedIndex)
                {
                    case 0: from = DateTime.Today; break;
                    case 1: from = DateTime.Today.AddDays(-6); break;
                    case 2: from = DateTime.Today.AddDays(-29); break;
                }
                string action = _action.SelectedIndex > 0 ? Convert.ToString(_action.SelectedItem) : null;

                string sql =
                    "SELECT TOP (1000) a.CreatedAt, ISNULL(u.FullName, '(not signed in)') AS Who, a.Action, ISNULL(a.Detail, '') AS Detail " +
                    "FROM ActivityLog a LEFT JOIN Users u ON u.UserID = a.UserID " +
                    "WHERE (@from IS NULL OR a.CreatedAt >= @from) AND (@act IS NULL OR a.Action = @act) " +
                    "AND (@q IS NULL OR a.Action LIKE @q OR a.Detail LIKE @q OR u.FullName LIKE @q) ";
                if (!_full)
                    sql += "AND a.Action IN ('" + string.Join("','", StaffActions) + "') ";
                sql += "ORDER BY a.LogID DESC";

                string q = _search.Text.Trim();
                DataTable t = Db.Query(sql, Db.P("@from", from), Db.P("@act", action), Db.P("@q", q.Length == 0 ? null : Db.Like(q)));

                _grid.Rows.Clear();
                foreach (DataRow r in t.Rows)
                    _grid.Rows.Add(Convert.ToDateTime(r["CreatedAt"]).ToString("MMM dd, yyyy  hh:mm tt"),
                        Convert.ToString(r["Who"]), Convert.ToString(r["Action"]), Convert.ToString(r["Detail"]));
                _count.Text = t.Rows.Count + " entr" + (t.Rows.Count == 1 ? "y" : "ies") + (t.Rows.Count >= 1000 ? " (latest 1000)" : "");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the activity log.", ex);
            }
        }
    }
}
