using System.Data;
using System.Text;

namespace BakBakProject
{
    /// <summary>
    /// Settings, organised in sections (left list): Menu &amp; prices, Store &amp; receipt, General,
    /// Data &amp; backup, Daily tools, About. Everything is built in code on the blank Settings design.
    /// Each action lives in exactly one place.
    /// </summary>
    public partial class AdminSettings : Form
    {
        private static readonly Color Yellow = Color.FromArgb(255, 255, 128);

        private readonly Dictionary<string, Control> _pages = new Dictionary<string, Control>();
        private readonly List<Button> _navButtons = new List<Button>();
        private Panel _content;

        // menu & prices
        private DataGridView _grid;
        private TextBox _search;
        private ComboBox _category;
        private DataTable _all;

        // data & backup
        private Label _lastBackup;

        public AdminSettings()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            BuildPage();
            Load += (s, e) => ShowSection("menu");
        }

        // ================= frame: section list on the left, page on the right =================

        private void BuildPage()
        {
            int left = 270, top = 150;

            var host = new Panel();
            host.BackColor = Color.Cornsilk;
            host.Location = new Point(left, top);
            host.Size = new Size(ClientSize.Width - left - 16, ClientSize.Height - top - 12);
            host.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(host);
            host.BringToFront();

            var nav = new Panel();
            nav.Dock = DockStyle.Left;
            nav.Width = 230;
            nav.Padding = new Padding(0, 0, 14, 0);

            _content = new Panel();
            _content.Dock = DockStyle.Fill;
            _content.BackColor = Color.White;
            _content.Padding = new Padding(22, 16, 22, 16);

            host.Controls.Add(_content);
            host.Controls.Add(nav);

            string[,] sections =
            {
                { "menu", "Menu && prices" },
                { "store", "Store && receipt" },
                { "general", "General" },
                { "data", "Data && backup" },
                { "archive", "Archive" },
                { "daily", "Daily tools" },
                { "about", "About" },
            };
            for (int i = sections.GetLength(0) - 1; i >= 0; i--)
            {
                string key = sections[i, 0];
                var b = new Button();
                b.Text = sections[i, 1].Replace("&&", "&");
                b.Tag = key;
                b.Dock = DockStyle.Top;
                b.Height = 56;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 1;
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Padding = new Padding(14, 0, 0, 0);
                b.Font = new Font("Bahnschrift SemiCondensed", 13F, FontStyle.Bold);
                b.Cursor = Cursors.Hand;
                b.BackColor = Color.White;
                b.Click += (s, e) => ShowSection(key);
                nav.Controls.Add(b);
                _navButtons.Insert(0, b);
            }

            BuildMenuPage();
            BuildStorePage();
            BuildGeneralPage();
            BuildDataPage();
            BuildArchivePage();
            BuildDailyPage();
            BuildAboutPage();
        }

        private void ShowSection(string key)
        {
            foreach (KeyValuePair<string, Control> kv in _pages) kv.Value.Visible = kv.Key == key;
            foreach (Button b in _navButtons) b.BackColor = (string)b.Tag == key ? Yellow : Color.White;

            if (key == "menu" && _all == null) LoadPrices();
            if (key == "data") RefreshBackupInfo();
            if (key == "archive") LoadArchive();
        }

        /// <summary>A page with a big title and a one-line explanation. Returns the area for its content.</summary>
        private Panel NewPage(string key, string title, string subtitle)
        {
            var page = new Panel();
            page.Dock = DockStyle.Fill;
            page.Visible = false;

            var body = new Panel();
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;

            var sub = new Label();
            sub.Text = subtitle;
            sub.Dock = DockStyle.Top;
            sub.Height = 30;
            sub.ForeColor = Color.DimGray;
            sub.Font = new Font("Segoe UI", 10F);

            var head = new Label();
            head.Text = title;
            head.Dock = DockStyle.Top;
            head.Height = 44;
            head.Font = new Font("Bahnschrift SemiCondensed", 20F, FontStyle.Bold);

            page.Controls.Add(body);
            page.Controls.Add(sub);
            page.Controls.Add(head);
            _content.Controls.Add(page);
            _pages[key] = page;
            return body;
        }

        /// <summary>A row: button on the left, what it does on the right. Rows stack from the top.</summary>
        private static void AddAction(Panel body, string text, string description, Action click)
        {
            var row = new Panel();
            row.Dock = DockStyle.Top;
            row.Height = 64;

            var b = new Button();
            b.Text = text;
            b.Size = new Size(250, 40);
            b.Location = new Point(0, 12);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Yellow;
            b.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.Click += (s, e) => click();

            var d = new Label();
            d.Text = description;
            d.Location = new Point(270, 12);
            d.Size = new Size(700, 44);
            d.ForeColor = Color.DimGray;
            d.Font = new Font("Segoe UI", 10F);
            d.TextAlign = ContentAlignment.MiddleLeft;

            row.Controls.Add(b);
            row.Controls.Add(d);
            body.Controls.Add(row);
            row.BringToFront();   // docked to the top: each new row goes below the previous one
        }

        private static void AddSpacer(Panel body, int height = 14)
        {
            var p = new Panel();
            p.Dock = DockStyle.Top;
            p.Height = height;
            body.Controls.Add(p);
            p.BringToFront();
        }

        private static Label AddHeading(Panel body, string text)
        {
            var l = new Label();
            l.Text = text;
            l.Dock = DockStyle.Top;
            l.Height = 32;
            l.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            l.TextAlign = ContentAlignment.BottomLeft;
            body.Controls.Add(l);
            l.BringToFront();
            return l;
        }

        private static Button SmallButton(string text, int width, Action click)
        {
            var b = new Button();
            b.Text = text;
            b.Size = new Size(width, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Yellow;
            b.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.Margin = new Padding(0, 0, 8, 6);
            b.Click += (s, e) => click();
            return b;
        }

        // ================= 1. menu & prices =================

        private void BuildMenuPage()
        {
            Panel body = NewPage("menu", "Menu & prices",
                "Use Price on a row to change it (On/Off takes an item off the menu). The staff screens show the new price right away.");

            var bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = 84;
            bar.WrapContents = true;
            bar.Padding = new Padding(0, 4, 0, 0);

            _search = new TextBox();
            _search.Width = 260;
            _search.Font = new Font("Segoe UI", 10.5F);
            _search.PlaceholderText = "Search code, name or category";
            _search.Margin = new Padding(0, 2, 12, 6);
            _search.TextChanged += (s, e) => ShowRows();

            _category = new ComboBox();
            _category.DropDownStyle = ComboBoxStyle.DropDownList;
            _category.Width = 200;
            _category.Font = new Font("Segoe UI", 10.5F);
            _category.Margin = new Padding(0, 2, 12, 6);
            _category.SelectedIndexChanged += (s, e) => ShowRows();

            bar.Controls.Add(_search);
            bar.Controls.Add(_category);
            bar.Controls.Add(SmallButton("Change all by %...", 150, () => { if (MoreDialogs.BulkPrice(this)) LoadPrices(); }));
            bar.Controls.Add(SmallButton("Categories...", 120, () => { CategoriesForm.Open(this); LoadPrices(); }));
            bar.Controls.Add(SmallButton("Print", 80, () => ReportPrinter.Print(this, "Price list", _grid)));
            bar.Controls.Add(SmallButton("Export CSV", 110, ExportPrices));

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.White;
            _grid.RowHeadersVisible = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.Columns.Add("code", "Code");
            _grid.Columns.Add("name", "Item");
            _grid.Columns.Add("cat", "Category");
            _grid.Columns.Add("price", "Price");
            _grid.Columns.Add("stock", "Stock");
            _grid.Columns.Add("status", "Status");
            _grid.DefaultCellStyle.SelectionBackColor = Yellow;
            _grid.DefaultCellStyle.SelectionForeColor = Color.Black;
            Ui.PrepareGrid(_grid);
            Ui.AddActionButtons(_grid, ("Price", ChangePrice), ("On/Off", ToggleStatus));

            body.AutoScroll = false;
            body.Controls.Add(_grid);
            body.Controls.Add(bar);   // added last = docked first = on top; the grid fills the rest
        }

        private void LoadPrices()
        {
            try
            {
                _all = Repo.MenuProducts();

                string keep = _category.SelectedItem as string;
                _category.Items.Clear();
                _category.Items.Add("All categories");
                foreach (string c in _all.Rows.Cast<DataRow>().Select(r => Convert.ToString(r["CategoryName"])).Distinct().OrderBy(x => x))
                    _category.Items.Add(c);
                int i = keep == null ? -1 : _category.Items.IndexOf(keep);
                _category.SelectedIndex = i >= 0 ? i : 0;   // also fills the grid
                ShowRows();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the menu prices.", ex);
            }
        }

        private void ShowRows()
        {
            if (_all == null || _category.SelectedIndex < 0) return;
            string q = _search.Text.Trim();
            string cat = _category.SelectedIndex > 0 ? Convert.ToString(_category.SelectedItem) : null;

            int? selected = Ui.SelectedId(_grid);
            _grid.Rows.Clear();
            foreach (DataRow r in _all.Rows)
            {
                string name = Ui.ProductName(r["Name"], r["SizeOrVariant"]);
                string category = Convert.ToString(r["CategoryName"]);
                string code = Convert.ToString(r["ProductCode"]);
                if (cat != null && category != cat) continue;
                if (q.Length > 0 &&
                    code.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    category.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;

                int i = _grid.Rows.Add(code, name, category, Ui.Peso(Convert.ToDecimal(r["UnitPrice"])),
                                       r["CurrentStock"], r["Status"]);
                _grid.Rows[i].Tag = r["ProductID"];
                if (Convert.ToString(r["Status"]) == "Discontinued") _grid.Rows[i].DefaultCellStyle.ForeColor = Color.Gray;
                if (selected.HasValue && Convert.ToInt32(r["ProductID"]) == selected.Value)
                {
                    _grid.ClearSelection();
                    _grid.Rows[i].Selected = true;
                }
            }
        }

        private DataRow ProductRow(int id)
        {
            if (_all == null) return null;
            return _all.Rows.Cast<DataRow>().FirstOrDefault(r => Convert.ToInt32(r["ProductID"]) == id);
        }

        private void ChangePrice(int id)
        {
            DataRow row = ProductRow(id);
            if (row == null) return;
            try
            {
                decimal current = Convert.ToDecimal(row["UnitPrice"]);
                string display = Ui.ProductName(row["Name"], row["SizeOrVariant"]);
                decimal? chosen = Dialogs.Price(this, display, current);
                if (!chosen.HasValue || chosen.Value == current) return;

                Repo.UpdatePrice(Convert.ToInt32(row["ProductID"]), chosen.Value);
                LoadPrices();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not update the price.", ex);
            }
        }

        private void ToggleStatus(int id)
        {
            DataRow row = ProductRow(id);
            if (row == null) return;
            try
            {
                bool discontinued = Convert.ToString(row["Status"]) == "Discontinued";
                string display = Ui.ProductName(row["Name"], row["SizeOrVariant"]);
                string next = discontinued ? (Convert.ToInt32(row["CurrentStock"]) > 0 ? "Available" : "Out of Stock") : "Discontinued";
                string question = discontinued
                    ? "Put \"" + display + "\" back on the menu?"
                    : "Take \"" + display + "\" off the menu?\r\n(It stays in reports but can't be ordered.)";
                if (!Ui.Confirm(question, "Menu item")) return;

                Repo.SetProductStatus(Convert.ToInt32(row["ProductID"]), next);
                LoadPrices();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not change the status.", ex);
            }
        }

        private void ExportPrices()
        {
            if (_grid.Rows.Count == 0) { Ui.Info("There is nothing to export."); return; }
            try
            {
                using (var dialog = new SaveFileDialog())
                {
                    dialog.Filter = "CSV file (*.csv)|*.csv";
                    dialog.FileName = "price-list-" + DateTime.Now.ToString("yyyyMMdd") + ".csv";
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;

                    var sb = new StringBuilder();
                    DataGridViewColumn[] cols = _grid.Columns.Cast<DataGridViewColumn>().Where(c => !(c is DataGridViewButtonColumn)).ToArray();
                    sb.AppendLine(string.Join(",", cols.Select(c => Csv(c.HeaderText))));
                    foreach (DataGridViewRow row in _grid.Rows)
                        sb.AppendLine(string.Join(",", cols.Select(c => Csv(Convert.ToString(row.Cells[c.Index].Value)))));
                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    Ui.Info("Saved to:\r\n" + dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                Ui.Warn("Could not save the file.\r\n\r\n" + ex.Message);
            }
        }

        private static string Csv(string text)
        {
            text = text ?? "";
            return text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        }

        // ================= 2. store & receipt =================

        private void BuildStorePage()
        {
            Panel body = NewPage("store", "Store & receipt",
                "What is printed at the top and bottom of every receipt. Saved on this computer.");

            var form = new Panel();
            form.Dock = DockStyle.Left;
            form.Width = 520;

            var preview = new TextBox();
            preview.Multiline = true;
            preview.ReadOnly = true;
            preview.Font = new Font("Consolas", 10.5F);
            preview.BackColor = Color.FromArgb(250, 250, 245);
            preview.Dock = DockStyle.Fill;
            preview.ScrollBars = ScrollBars.Vertical;

            int y = 8;
            Func<string, string, TextBox> field = (label, value) =>
            {
                var l = new Label { Text = label, AutoSize = false, Location = new Point(0, y + 4), Size = new Size(130, 26) };
                var t = new TextBox { Text = value, Location = new Point(140, y), Width = 360, MaxLength = 80, Font = new Font("Segoe UI", 10.5F) };
                form.Controls.Add(l);
                form.Controls.Add(t);
                y += 44;
                return t;
            };
            TextBox name = field("Store name", StoreInfo.Name);
            TextBox tag = field("Tagline", StoreInfo.Tagline);
            TextBox addr = field("Address", StoreInfo.Address);
            TextBox phone = field("Phone", StoreInfo.Phone);
            TextBox foot = field("Footer message", StoreInfo.Footer);

            Action refresh = () => preview.Text = Receipt.Preview(name.Text.Trim(), tag.Text.Trim(), addr.Text.Trim(), phone.Text.Trim(), foot.Text.Trim());
            foreach (TextBox t in new[] { name, tag, addr, phone, foot }) t.TextChanged += (s, e) => refresh();
            refresh();

            Button save = SmallButton("Save", 120, () =>
            {
                try
                {
                    StoreInfo.Name = name.Text.Trim();
                    StoreInfo.Tagline = tag.Text.Trim();
                    StoreInfo.Address = addr.Text.Trim();
                    StoreInfo.Phone = phone.Text.Trim();
                    StoreInfo.Footer = foot.Text.Trim();
                    StoreInfo.Save();
                    Ui.Info("Saved. New receipts will use these details.");
                }
                catch (Exception ex) { Ui.Warn("Could not save.\r\n\r\n" + ex.Message); }
            });
            save.Location = new Point(140, y + 4);
            form.Controls.Add(save);

            var previewBox = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 0, 0, 0) };
            var cap = new Label { Text = "Receipt preview", Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI", 10F, FontStyle.Bold) };
            previewBox.Controls.Add(preview);
            previewBox.Controls.Add(cap);

            body.AutoScroll = false;
            body.Controls.Add(previewBox);
            body.Controls.Add(form);   // added last = docked first = on the left; the preview fills the rest
        }

        // ================= 3. general =================

        private void BuildGeneralPage()
        {
            Panel body = NewPage("general", "General",
                "How the till behaves on this computer. Applies to everyone who signs in here.");

            AddHeading(body, "Till behaviour");
            AddToggle(body, "New orders start as Take-out (instead of Dine-in)", StoreInfo.StartTakeOut, v => StoreInfo.StartTakeOut = v);
            AddToggle(body, "Show the receipt after each order", StoreInfo.ReceiptAfterOrder, v => StoreInfo.ReceiptAfterOrder = v);
            AddNumberRow(body, "Senior / PWD", StoreInfo.SeniorPct, 1, 100, "% discount offered at payment",
                pct => { StoreInfo.SeniorPct = pct; Repo.Log("Setting", "Senior/PWD discount set to " + pct + "%"); });

            AddSpacer(body);
            AddHeading(body, "Inventory");
            AddNumberRow(body, "Minimum stock", StoreInfo.DefaultMinStock, 0, 10000, "suggested for each new product (low-stock alerts use it)",
                n => StoreInfo.DefaultMinStock = n);
            AddToggle(body, "Show the low-stock and expiry summary when an admin signs in", StoreInfo.AlertsAtSignIn, v => StoreInfo.AlertsAtSignIn = v);

            AddSpacer(body);
            AddHeading(body, "Screens and security");
            AddNumberRow(body, "Sign out after", StoreInfo.AutoLogoutMinutes, 1, 240, "minutes without mouse or keyboard use",
                minutes =>
                {
                    StoreInfo.AutoLogoutMinutes = minutes;
                    IdleGuard.SetMinutes(minutes);
                    Repo.Log("Setting", "Auto sign-out set to " + minutes + " minutes");
                });
            AddToggle(body, "Stay signed in if the program is closed without logging out (up to 7 days)", StoreInfo.KeepSignedIn,
                v => { StoreInfo.KeepSignedIn = v; if (!v) SavedSession.Forget(Session.UserId); else SavedSession.Save(Session.UserId); });
            AddNumberRow(body, "Refresh every", StoreInfo.RefreshSeconds, 5, 300, "seconds (stock and prices on the till and dashboard)",
                seconds => StoreInfo.RefreshSeconds = seconds);

            AddSpacer(body);
            AddHeading(body, "Sign-in protection");
            var info = new Label
            {
                Text = "5 wrong passwords in a row lock the account for 5 minutes. Staff can't open the Admin screens, " +
                       "and every sign-in, price change, void and refund is written to the Activity Log (Reports). " +
                       "Your own password and recovery key are under your name at the top right.",
                Dock = DockStyle.Top, Height = 74, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 10F)
            };
            body.Controls.Add(info);
            info.BringToFront();
        }

        private static void SaveSettings()
        {
            try { StoreInfo.Save(); }
            catch (Exception ex) { Ui.Warn("Could not save the setting.\r\n\r\n" + ex.Message); }
        }

        /// <summary>"label  [number]  unit  [Apply]". The number is read from its text (it is not committed until focus leaves).</summary>
        private static void AddNumberRow(Panel body, string caption, int value, int min, int max, string unit, Action<int> apply)
        {
            var row = new Panel { Dock = DockStyle.Top, Height = 52 };
            var l = new Label { Text = caption, AutoSize = false, Location = new Point(0, 12), Size = new Size(120, 28), TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 10F) };
            var n = new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Min(max, Math.Max(min, value)), Location = new Point(124, 10), Width = 76, Font = new Font("Segoe UI", 10.5F) };
            var u = new Label { Text = unit, AutoSize = false, Location = new Point(210, 12), Size = new Size(430, 28), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 10F) };
            Button b = SmallButton("Apply", 90, () =>
            {
                int number;
                if (!int.TryParse(n.Text.Trim(), out number) || number < min || number > max)
                {
                    Ui.Warn("Enter a number from " + min + " to " + max + ".");
                    return;
                }
                apply(number);
                SaveSettings();
                Ui.Info("Saved.");
            });
            b.Location = new Point(650, 9);
            row.Controls.Add(l);
            row.Controls.Add(n);
            row.Controls.Add(u);
            row.Controls.Add(b);
            body.Controls.Add(row);
            row.BringToFront();
        }

        /// <summary>A tick box that saves as soon as it is changed.</summary>
        private static void AddToggle(Panel body, string text, bool value, Action<bool> set)
        {
            var row = new Panel { Dock = DockStyle.Top, Height = 38 };
            var c = new CheckBox { Text = text, Checked = value, AutoSize = true, Location = new Point(0, 8), Font = new Font("Segoe UI", 10F), Cursor = Cursors.Hand };
            c.CheckedChanged += (s, e) => { set(c.Checked); SaveSettings(); };
            row.Controls.Add(c);
            body.Controls.Add(row);
            row.BringToFront();
        }

        // ================= 4. data & backup =================

        private void BuildDataPage()
        {
            Panel body = NewPage("data", "Data & backup",
                "Keep a copy of your data safe, and bring products in from a spreadsheet.");

            AddHeading(body, "Backup");
            AddToggle(body, "Back up automatically once a day (when an admin signs in)", StoreInfo.AutoBackup, v => StoreInfo.AutoBackup = v);

            _lastBackup = new Label { Dock = DockStyle.Top, Height = 30, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 10F) };
            body.Controls.Add(_lastBackup);
            _lastBackup.BringToFront();

            AddAction(body, "Back up now...", "Saves a full copy of the database to a .bak file you choose.",
                () => { DataTools.Backup(this); RefreshBackupInfo(); });
            AddAction(body, "Restore from backup...", "Replaces ALL current data with a backup file. Everyone is signed out. Use with care.",
                () => DataTools.Restore(this));

            AddSpacer(body);
            AddHeading(body, "Import");
            AddAction(body, "Import products (CSV)...", "Adds or updates many products at once from a spreadsheet saved as CSV.",
                () => DataTools.ImportProducts(this));
        }

        private void RefreshBackupInfo()
        {
            if (_lastBackup == null) return;
            try
            {
                object o = Db.Scalar("SELECT TOP 1 CreatedAt FROM ActivityLog WHERE Action IN ('Backup', 'Auto backup') ORDER BY CreatedAt DESC");
                _lastBackup.Text = (o == null || o == DBNull.Value)
                    ? "No backup has been made yet."
                    : "Last backup: " + Convert.ToDateTime(o).ToString("MMM dd, yyyy  hh:mm tt");
            }
            catch (Exception)
            {
                _lastBackup.Text = "";
            }
        }

        // ================= archive =================

        private ComboBox _archiveKind;
        private DataGridView _archiveGrid;
        private Label _archiveNote;

        private void BuildArchivePage()
        {
            Panel body = NewPage("archive", "Archive",
                "Archived items are not deleted. They stay in the database and are only hidden from the app. Restore brings them back.");

            var bar = new Panel { Dock = DockStyle.Top, Height = 48 };
            bar.Controls.Add(new Label { Text = "Show:", AutoSize = true, Location = new Point(0, 14), Font = new Font("Segoe UI", 10F) });
            _archiveKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(56, 10), Width = 180, Font = new Font("Segoe UI", 10.5F) };
            _archiveKind.Items.AddRange(new object[] { "Products", "Suppliers", "Users", "Categories" });
            _archiveKind.SelectedIndex = 0;
            _archiveKind.SelectedIndexChanged += (s, e) => LoadArchive();
            _archiveNote = new Label { AutoSize = true, Location = new Point(256, 14), ForeColor = Color.DimGray, Font = new Font("Segoe UI", 10F) };
            bar.Controls.Add(_archiveKind);
            bar.Controls.Add(_archiveNote);

            _archiveGrid = new DataGridView();
            _archiveGrid.Dock = DockStyle.Fill;
            _archiveGrid.BackgroundColor = Color.White;
            _archiveGrid.RowHeadersVisible = false;
            _archiveGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _archiveGrid.Columns.Add("code", "Code");
            _archiveGrid.Columns.Add("name", "Name");
            _archiveGrid.Columns.Add("info", "Details");
            _archiveGrid.Columns.Add("when", "Archived on");
            _archiveGrid.Columns.Add("by", "Archived by");
            _archiveGrid.DefaultCellStyle.SelectionBackColor = Yellow;
            _archiveGrid.DefaultCellStyle.SelectionForeColor = Color.Black;
            Ui.PrepareGrid(_archiveGrid);
            Ui.AddActionButtons(_archiveGrid, ("Restore", RestoreArchived));

            body.AutoScroll = false;
            body.Controls.Add(_archiveGrid);
            body.Controls.Add(bar);
        }

        private void LoadArchive()
        {
            try
            {
                string kind = Convert.ToString(_archiveKind.SelectedItem);
                DataTable t = Repo.Archived(kind);
                Ui.Fill(_archiveGrid, t, r => new object[]
                {
                    r["Code"], r["Name"], r["Info"],
                    r["ArchivedAt"] == DBNull.Value ? "" : Convert.ToDateTime(r["ArchivedAt"]).ToString("MMM dd, yyyy  hh:mm tt"),
                    r["ArchivedBy"]
                }, "ID");
                _archiveNote.Text = t.Rows.Count == 0 ? "Nothing archived here." : t.Rows.Count + " archived";
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the archive.", ex);
            }
        }

        private void RestoreArchived(int id)
        {
            string kind = Convert.ToString(_archiveKind.SelectedItem);
            try
            {
                if (!Ui.Confirm("Restore this item? It will appear in the app again.", "Restore")) return;
                Repo.Restore(kind, id);
                LoadArchive();
                _all = null;   // the price list re-reads when it is opened again
            }
            catch (InvalidOperationException ex)
            {
                Ui.Warn(ex.Message);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not restore it.", ex);
            }
        }

        // ================= 5. daily tools =================

        private void BuildDailyPage()
        {
            Panel body = NewPage("daily", "Daily tools",
                "End the day and see how the shop is doing.");

            AddHeading(body, "Closing");
            AddAction(body, "End-of-day close...", "Counts the cash drawer against today's cash sales and saves the day's closing.",
                () => DataTools.EndOfDay(this));

            AddSpacer(body);
            AddHeading(body, "Charts");
            AddAction(body, "Sales trend...", "Sales per day for the last 7, 14 or 30 days.", () => SalesTrendForm.Open(this));
            AddAction(body, "Top sellers...", "The 10 items that sold the most today, this week or this month.", () => TopSellersForm.Open(this));

            AddSpacer(body);
            AddHeading(body, "Records");
            AddAction(body, "Activity log", "Who signed in, changed a price, voided or refunded an order. Opens Reports.",
                () => { AdminReports.StartWith = 6; Nav.GoTo(this, new AdminReports()); });
            AddAction(body, "Reorder list", "Everything that needs restocking, with suggested amounts. Opens Reports.",
                () => { AdminReports.StartWith = 10; Nav.GoTo(this, new AdminReports()); });
        }

        // ================= 6. about =================

        private void BuildAboutPage()
        {
            Panel body = NewPage("about", "About", "This computer and this database.");

            Func<string, string, Panel> line = (caption, value) =>
            {
                var row = new Panel { Dock = DockStyle.Top, Height = 34 };
                row.Controls.Add(new Label { Text = caption, Location = new Point(0, 6), Size = new Size(190, 24), ForeColor = Color.DimGray, Font = new Font("Segoe UI", 10F) });
                row.Controls.Add(new Label { Text = value, Location = new Point(200, 6), Size = new Size(700, 24), Font = new Font("Segoe UI", 10F, FontStyle.Bold), AutoEllipsis = true });
                body.Controls.Add(row);
                row.BringToFront();
                return row;
            };

            string server = "", database = "";
            try
            {
                database = Db.DatabaseName;
                object s = Db.Scalar("SELECT @@SERVERNAME");
                server = s == null ? "" : Convert.ToString(s);
            }
            catch (Exception) { }

            line("Application", "BAK BAK POS  -  version " + (typeof(AdminSettings).Assembly.GetName().Version ?? new Version(1, 0)));
            line("Signed in as", Session.DisplayName + " (Admin)");
            line("Database", database.Length > 0 ? database : "(not reachable)");
            line("Server", server.Length > 0 ? server : "(not reachable)");
            line("Auto sign-out", StoreInfo.AutoLogoutMinutes + " minutes");
            line("Error log", ErrorLog.Folder + "\\errors.log");
            line("Settings file", ErrorLog.Folder + "\\store.ini");

            AddSpacer(body);
            AddAction(body, "Open settings folder", "Opens the folder with the settings file and the error log.",
                () =>
                {
                    try
                    {
                        Directory.CreateDirectory(ErrorLog.Folder);
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ErrorLog.Folder) { UseShellExecute = true });
                    }
                    catch (Exception ex) { Ui.Warn("Could not open the folder.\r\n\r\n" + ex.Message); }
                });
        }
    }
}
