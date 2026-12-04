using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BakBakProject
{
    internal sealed class FieldDialog : Form
    {
        private int _y = 20;

        public Func<bool> Saver;

        public FieldDialog(string title)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.Cornsilk;
            Font = new Font("Segoe UI", 9.5F);
            ClientSize = new Size(460, 120);
        }

        private T Row<T>(string label, T control) where T : Control
        {
            var lbl = new Label();
            lbl.Text = label;
            lbl.AutoSize = false;
            lbl.Location = new Point(20, _y + 4);
            lbl.Size = new Size(142, 24);
            lbl.TextAlign = ContentAlignment.MiddleLeft;

            control.Location = new Point(170, _y);
            control.Width = 262;

            Controls.Add(lbl);
            Controls.Add(control);
            _y += 38;
            return control;
        }

        public TextBox AddText(string label, string value, int maxLength, bool password = false)
        {
            var tb = new TextBox();
            tb.Text = value ?? "";
            tb.MaxLength = maxLength;
            if (password) tb.UseSystemPasswordChar = true;
            Row(label, tb);

            if (password)
            {
                tb.Width = 228;
                var eye = new Button();
                eye.Size = new Size(30, tb.Height + 2);
                eye.Location = new Point(tb.Right + 4, tb.Top - 1);
                eye.FlatStyle = FlatStyle.Flat;
                eye.BackColor = Color.White;
                eye.Cursor = Cursors.Hand;
                eye.TabStop = false;
                eye.Image = Ui.EyeIcon(false);
                eye.ImageAlign = ContentAlignment.MiddleCenter;
                eye.Click += (s, e) =>
                {
                    tb.UseSystemPasswordChar = !tb.UseSystemPasswordChar;
                    eye.Image = Ui.EyeIcon(!tb.UseSystemPasswordChar);
                };
                Controls.Add(eye);
            }
            return tb;
        }

        public ComboBox AddCombo(string label, IEnumerable<string> items, string selected)
        {
            var cb = new ComboBox();
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string item in items) cb.Items.Add(item);
            int index = cb.Items.IndexOf(selected ?? "");
            cb.SelectedIndex = index >= 0 ? index : (cb.Items.Count > 0 ? 0 : -1);
            return Row(label, cb);
        }

        public ComboBox AddLookup(string label, DataTable table, string valueMember, string displayMember, object selected)
        {
            var cb = new ComboBox();
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.DataSource = table;
            cb.ValueMember = valueMember;
            cb.DisplayMember = displayMember;
            if (selected != null) cb.SelectedValue = selected;
            return Row(label, cb);
        }

        public NumericUpDown AddNumber(string label, decimal value, int decimals, decimal max)
        {
            var n = new NumericUpDown();
            n.DecimalPlaces = decimals;
            n.Minimum = 0;
            n.Maximum = max;
            n.ThousandsSeparator = true;
            n.Value = Math.Min(Math.Max(value, 0), max);
            return Row(label, n);
        }

        public DateTimePicker AddOptionalDate(string label, DateTime? value)
        {
            var d = new DateTimePicker();
            d.Format = DateTimePickerFormat.Short;
            d.ShowCheckBox = true;
            d.Value = value.HasValue ? value.Value : DateTime.Today;
            d.Checked = value.HasValue;
            return Row(label, d);
        }

        public Label AddNote(string text, int height = 36)
        {
            var note = new Label();
            note.Text = text;
            note.AutoSize = false;
            note.ForeColor = Color.DimGray;
            note.Location = new Point(20, _y);
            int fit = TextRenderer.MeasureText(text ?? "", Font, new Size(410, 0), TextFormatFlags.WordBreak).Height + 6;
            height = Math.Max(height, fit);
            note.Size = new Size(410, height);
            Controls.Add(note);
            _y += height + 4;
            return note;
        }

        public bool Run(IWin32Window owner)
        {
            _y += 6;

            var ok = new Button();
            ok.Text = "Save";
            ok.Size = new Size(100, 32);
            ok.Location = new Point(240, _y);
            ok.FlatStyle = FlatStyle.Flat;
            ok.BackColor = Color.FromArgb(255, 255, 128);
            ok.Click += (s, e) =>
            {
                try
                {
                    if (Saver == null || Saver())
                        DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    Ui.Warn(Ui.DbMessage(ex));
                }
            };

            var cancel = new Button();
            cancel.Text = "Cancel";
            cancel.Size = new Size(100, 32);
            cancel.Location = new Point(350, _y);
            cancel.FlatStyle = FlatStyle.Flat;
            cancel.BackColor = Color.White;
            cancel.DialogResult = DialogResult.Cancel;

            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ClientSize = new Size(460, _y + 52);

            bool saved = ShowDialog(owner) == DialogResult.OK;
            Dispose();
            return saved;
        }
    }

    internal sealed class PaymentInfo
    {
        public string Method;
        public decimal Tendered;
        public decimal DiscountPct;
        public string DiscountType;
        public int? DiscountTypeId;
        public string CardNo;
        public string Holder;
    }

    internal sealed class RefundChoice
    {
        public int ProductId;
        public int Qty;
        public string Reason;
    }

    internal static class Dialogs
    {
        private static string Str(DataRow row, string column)
        {
            if (row == null || row[column] == DBNull.Value) return "";
            return Convert.ToString(row[column]);
        }

        private static bool Need(TextBox box, string label)
        {
            if (box.Text.Trim().Length > 0) return true;
            Ui.Warn(label + " is required.");
            box.Focus();
            return false;
        }

        public static bool Category(IWin32Window owner, int? id)
        {
            DataRow row = id.HasValue ? Repo.Category(id.Value) : null;
            var dlg = new FieldDialog(id.HasValue ? "Edit Category" : "Add Category");

            string code = row != null ? Str(row, "CategoryCode") : Repo.NextCode("Categories", "CategoryCode", "CAT-", 3);
            TextBox tbCode = dlg.AddText("Category Code", code, 20);
            TextBox tbName = dlg.AddText("Category Name", Str(row, "CategoryName"), 50);

            dlg.Saver = () =>
            {
                if (!Need(tbCode, "Category Code") || !Need(tbName, "Category Name")) return false;
                Repo.SaveCategory(id, tbCode.Text.Trim(), tbName.Text.Trim());
                return true;
            };
            return dlg.Run(owner);
        }

        public static bool Supplier(IWin32Window owner, int? id)
        {
            DataRow row = id.HasValue ? Repo.Supplier(id.Value) : null;
            var dlg = new FieldDialog(id.HasValue ? "Edit Supplier" : "Add Supplier");

            string code = row != null ? Str(row, "SupplierCode") : Repo.NextCode("Suppliers", "SupplierCode", "SUP-", 2);
            TextBox tbCode = dlg.AddText("Supplier Code", code, 20);
            TextBox tbName = dlg.AddText("Name", Str(row, "Name"), 100);
            TextBox tbContact = dlg.AddText("Contact Person", Str(row, "ContactPerson"), 100);
            TextBox tbNumber = dlg.AddText("Contact Number", Str(row, "ContactNumber"), 30);
            TextBox tbCity = dlg.AddText("City", Str(row, "City"), 50);

            dlg.Saver = () =>
            {
                if (!Need(tbCode, "Supplier Code") || !Need(tbName, "Supplier Name")) return false;
                Repo.SaveSupplier(id, tbCode.Text.Trim(), tbName.Text.Trim(),
                    NullIfEmpty(tbContact.Text), NullIfEmpty(tbNumber.Text), NullIfEmpty(tbCity.Text));
                return true;
            };
            return dlg.Run(owner);
        }

        private static string NullIfEmpty(string s)
        {
            s = (s ?? "").Trim();
            return s.Length == 0 ? null : s;
        }

        public static bool Product(IWin32Window owner, int? id)
        {
            DataTable cats = Repo.Categories("");
            DataTable sups = Repo.Suppliers("");
            if (cats.Rows.Count == 0) { Ui.Warn("Add a category first."); return false; }
            if (sups.Rows.Count == 0) { Ui.Warn("Add a supplier first."); return false; }

            DataRow row = id.HasValue ? Repo.Product(id.Value) : null;
            var dlg = new FieldDialog(id.HasValue ? "Edit Product" : "Add Product");

            string code = row != null ? Str(row, "ProductCode") : Repo.NextCode("Products", "ProductCode", "PRD-", 3);
            TextBox tbCode = dlg.AddText("Product Code", code, 30);
            TextBox tbName = dlg.AddText("Name", Str(row, "Name"), 100);
            TextBox tbVariant = dlg.AddText("Size / Variant", Str(row, "SizeOrVariant"), 30);
            ComboBox cbCat = dlg.AddLookup("Category", cats, "CategoryID", "CategoryName",
                row != null ? (object)Convert.ToInt32(row["CategoryID"]) : null);
            ComboBox cbSup = dlg.AddLookup("Supplier", sups, "SupplierID", "Name",
                row != null ? (object)Convert.ToInt32(row["SupplierID"]) : null);
            NumericUpDown nPrice = dlg.AddNumber("Unit Price (₱)", row != null ? Convert.ToDecimal(row["UnitPrice"]) : 0, 2, 9999999m);
            NumericUpDown nStock = dlg.AddNumber("Current Stock", row != null ? Convert.ToInt32(row["CurrentStock"]) : 0, 0, 1000000m);
            NumericUpDown nMin = dlg.AddNumber("Minimum Stock", row != null ? Convert.ToInt32(row["MinimumStockThreshold"]) : StoreInfo.DefaultMinStock, 0, 1000000m);
            DateTime? exp = (row != null && row["ExpirationDate"] != DBNull.Value)
                ? (DateTime?)Convert.ToDateTime(row["ExpirationDate"]) : null;
            DateTimePicker dtExp = dlg.AddOptionalDate("Expiration Date", exp);
            int originalStock = row != null ? Convert.ToInt32(row["CurrentStock"]) : 0;
            ComboBox cbStatus = dlg.AddCombo("Status", new[] { "Automatic (from stock)", "Discontinued" },
                row != null && Str(row, "Status") == "Discontinued" ? "Discontinued" : "Automatic (from stock)");

            dlg.Saver = () =>
            {
                if (!Need(tbCode, "Product Code") || !Need(tbName, "Name")) return false;

                int stock = (int)nStock.Value;
                string status = Convert.ToString(cbStatus.SelectedItem) == "Discontinued"
                    ? "Discontinued"
                    : (stock > 0 ? "Available" : "Out of Stock");

                string shown = tbName.Text.Trim();
                int min = (int)nMin.Value;
                DateTime? expiry = dtExp.Checked ? (DateTime?)dtExp.Value.Date : null;

                if (nPrice.Value <= 0 &&
                    !Ui.Confirm("The price is " + Ui.Peso(0) + ", so customers would get \"" + shown + "\" for free.\r\n\r\nSave anyway?", "Price is zero"))
                { nPrice.Focus(); return false; }

                if (status == "Discontinued" && stock > 0 &&
                    !Ui.Confirm("\"" + shown + "\" will be marked Discontinued but still has " + stock + " in stock.\r\n\r\n" +
                                "It will be taken off the menu and can't be ordered.\r\n\r\nContinue?", "Discontinue product"))
                    return false;

                bool stockChanged = row == null || stock != originalStock;

                if (status == "Out of Stock" && stockChanged &&
                    !Ui.Confirm("Stock is 0, so \"" + shown + "\" will be marked Out of Stock and can't be ordered until it is restocked.\r\n\r\nContinue?", "Out of stock"))
                { nStock.Focus(); return false; }

                if (expiry.HasValue && expiry.Value < DateTime.Today &&
                    !Ui.Confirm("The expiration date (" + expiry.Value.ToString("MMM dd, yyyy") + ") has already passed.\r\n\r\nSave anyway?", "Expired"))
                    return false;

                if (status == "Available" && stockChanged && stock <= min)
                    Ui.Info("Reminder: only " + stock + " in stock, which is at or below the minimum of " + min + ".\r\nConsider restocking soon.");
                else if (expiry.HasValue && expiry.Value >= DateTime.Today && expiry.Value <= DateTime.Today.AddDays(StoreInfo.ExpiryWarnDays))
                    Ui.Info("Reminder: this product expires on " + expiry.Value.ToString("MMM dd, yyyy") + " (within " + StoreInfo.ExpiryWarnDays + " days).");

                if (row != null && Str(row, "Status") == "Out of Stock" && status == "Available")
                    Ui.Info("\"" + shown + "\" has stock again, so it is back on sale.");

                Repo.SaveProduct(id, tbCode.Text.Trim(), tbName.Text.Trim(), NullIfEmpty(tbVariant.Text),
                    Convert.ToInt32(cbCat.SelectedValue), Convert.ToInt32(cbSup.SelectedValue),
                    nPrice.Value, stock, (int)nMin.Value,
                    dtExp.Checked ? (DateTime?)dtExp.Value.Date : null, status,
                    row != null ? (int?)originalStock : null);
                return true;
            };
            return dlg.Run(owner);
        }

        public static bool User(IWin32Window owner, int? id)
        {
            DataRow row = id.HasValue ? Repo.User(id.Value) : null;
            bool isSelf = id.HasValue && id.Value == Session.UserId;
            var dlg = new FieldDialog(id.HasValue ? "Edit User" : "Add User");

            TextBox tbFull = dlg.AddText("Full Name", Str(row, "FullName"), 100);
            TextBox tbUser = dlg.AddText("Username", Str(row, "Username"), 50);
            TextBox tbPw = dlg.AddText(id.HasValue ? "New Password" : "Password", "", 100, true);
            TextBox tbPw2 = dlg.AddText("Confirm Password", "", 100, true);
            ComboBox cbRole = dlg.AddCombo("Role", new[] { "Admin", "Staff" }, row != null ? Str(row, "Role") : "Staff");
            ComboBox cbStatus = dlg.AddCombo("Status", new[] { "Active", "Inactive" }, row != null ? Str(row, "Status") : "Active");
            if (id.HasValue) dlg.AddNote("Leave the password boxes empty to keep the current password.");

            dlg.Saver = () =>
            {
                if (!Need(tbFull, "Full Name") || !Need(tbUser, "Username")) return false;

                string role = Convert.ToString(cbRole.SelectedItem);
                string status = Convert.ToString(cbStatus.SelectedItem);

                string hash = null;
                if (!id.HasValue || tbPw.Text.Length > 0)
                {
                    if (tbPw.Text.Length < StoreInfo.MinPasswordLength)
                    {
                        Ui.Warn("The password must be at least " + StoreInfo.MinPasswordLength + " characters.");
                        tbPw.Focus();
                        return false;
                    }
                    if (tbPw.Text != tbPw2.Text)
                    {
                        Ui.Warn("The two passwords don't match.");
                        tbPw2.Focus();
                        return false;
                    }
                    hash = PasswordHasher.Hash(tbPw.Text);
                }

                if (id.HasValue)
                {
                    bool wasActiveAdmin = Str(row, "Role") == "Admin" && Str(row, "Status") == "Active";
                    bool staysActiveAdmin = role == "Admin" && status == "Active";
                    if (wasActiveAdmin && !staysActiveAdmin)
                    {
                        if (isSelf)
                        {
                            Ui.Warn("You can't remove admin access from, or deactivate, the account you are logged in with.");
                            return false;
                        }
                        if (Repo.ActiveAdminCount(id.Value) == 0)
                        {
                            Ui.Warn("This is the last active admin. Make another user an active admin first.");
                            return false;
                        }
                    }
                }

                Repo.SaveUser(id, tbFull.Text.Trim(), tbUser.Text.Trim(), hash, role, status);
                return true;
            };
            return dlg.Run(owner);
        }

        public static decimal? Price(IWin32Window owner, string productName, decimal current)
        {
            var dlg = new FieldDialog("Change Price");
            dlg.AddNote(productName + "\r\nCurrent price: " + Ui.PriceTag(current));
            NumericUpDown n = dlg.AddNumber("New Price (₱)", current, 2, 9999999m);

            decimal chosen = current;
            dlg.Saver = () =>
            {
                if (n.Value <= 0 &&
                    !Ui.Confirm("The new price is " + Ui.Peso(0) + ", so customers would get this item for free.\r\n\r\nUse it anyway?", "Price is zero"))
                { n.Focus(); return false; }
                if (current > 0 && n.Value > 0 && Math.Abs(n.Value - current) / current > StoreInfo.PriceChangePct / 100m &&
                    !Ui.Confirm("This changes the price by more than " + StoreInfo.PriceChangePct + "% (" + Ui.PriceTag(current) + " to " + Ui.PriceTag(n.Value) +
                                ").\r\n\r\nIs that right?", "Large price change"))
                { n.Focus(); return false; }
                chosen = n.Value;
                return true;
            };
            return dlg.Run(owner) ? (decimal?)chosen : null;
        }

        public static PaymentInfo Payment(IWin32Window owner, decimal gross, string orderType, int items)
        {
            var dlg = new FieldDialog("Payment");
            Label lblSummary = dlg.AddNote("", 58);
            bool admin = Session.Role == UserRole.Admin;
            DataTable types;
            try { types = Discounts.Active(); }
            catch (Exception) { types = new DataTable(); }
            var labels = new List<string> { "None" };
            foreach (DataRow t in types.Rows)
                labels.Add(Convert.ToString(t["Name"]) + " (" + Convert.ToDecimal(t["Pct"]).ToString("0.##") + "%)");
            int customIndex = -1;
            if (admin) { customIndex = labels.Count; labels.Add("Custom %"); }

            ComboBox cbDiscount = dlg.AddCombo("Discount card", labels, "None");
            TextBox tbCard = dlg.AddText("Card / ID no.", "", 40);
            TextBox tbHolder = dlg.AddText("Name on card", "", 100);
            NumericUpDown nPct = admin ? dlg.AddNumber("Custom discount %", 10, 2, 100m) : null;
            ComboBox cbMethod = dlg.AddCombo("Payment Method", new[] { "Cash", "GCash", "Card", "Other" }, "Cash");
            NumericUpDown nPaid = dlg.AddNumber("Amount Received (₱)", gross, 2, 9999999m);
            Label lblChange = dlg.AddNote("");
            lblChange.Font = new Font(lblChange.Font, FontStyle.Bold);
            lblChange.ForeColor = Color.Black;

            Func<DataRow> picked = () =>
            {
                int i = cbDiscount.SelectedIndex;
                return i >= 1 && i <= types.Rows.Count ? types.Rows[i - 1] : null;
            };
            Func<decimal> pct = () =>
            {
                DataRow t = picked();
                if (t != null) return Convert.ToDecimal(t["Pct"]);
                return cbDiscount.SelectedIndex == customIndex && nPct != null ? nPct.Value : 0m;
            };
            Func<decimal> due = () => gross - Math.Round(gross * pct() / 100m, 2, MidpointRounding.AwayFromZero);

            Func<decimal> paidNow = () =>
            {
                decimal v;
                return decimal.TryParse(nPaid.Text, System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.CurrentCulture, out v)
                    ? Math.Min(Math.Max(v, 0m), nPaid.Maximum) : nPaid.Value;
            };

            bool updating = false;
            Action refresh = () =>
            {
                if (updating) return;
                updating = true;
                decimal total = due();
                decimal discount = gross - total;
                bool cash = Convert.ToString(cbMethod.SelectedItem) == "Cash";

                DataRow pickedType = picked();
                bool needCard = pickedType != null && Convert.ToBoolean(pickedType["RequiresCard"]);
                tbCard.Enabled = needCard;
                tbHolder.Enabled = needCard;
                if (!needCard) { tbCard.Text = ""; tbHolder.Text = ""; }
                if (nPct != null) nPct.Enabled = cbDiscount.SelectedIndex == customIndex;
                nPaid.Enabled = cash;
                if (!cash) nPaid.Value = Math.Min(total, nPaid.Maximum);

                lblSummary.Text = orderType + " - " + items + " item(s)\r\n" +
                    (discount > 0 ? "Subtotal " + Ui.Peso(gross) + "   Discount -" + Ui.Peso(discount) + "\r\n" : "") +
                    "Total due: " + Ui.Peso(total);

                decimal change = paidNow() - total;
                lblChange.Text = change >= 0 ? "Change: " + Ui.Peso(change) : "Short by: " + Ui.Peso(-change);
                updating = false;
            };

            cbDiscount.SelectedIndexChanged += (s, e) =>
            {
                if (cbMethod.SelectedItem != null && Convert.ToString(cbMethod.SelectedItem) == "Cash")
                    nPaid.Value = Math.Min(due(), nPaid.Maximum);
                refresh();
            };
            if (nPct != null)
                nPct.ValueChanged += (s, e) =>
                {
                    nPaid.Value = Math.Min(due(), nPaid.Maximum);
                    refresh();
                };
            cbMethod.SelectedIndexChanged += (s, e) => refresh();
            nPaid.ValueChanged += (s, e) => refresh();
            nPaid.TextChanged += (s, e) => refresh();
            nPaid.Enter += (s, e) => nPaid.Select(0, nPaid.Text.Length);
            dlg.Shown += (s, e) => { if (nPaid.Enabled) { nPaid.Focus(); nPaid.Select(0, nPaid.Text.Length); } };
            refresh();

            PaymentInfo result = null;
            dlg.Saver = () =>
            {
                string m = Convert.ToString(cbMethod.SelectedItem);
                decimal total = due();
                decimal typed = paidNow();
                if (m == "Cash" && typed < total)
                {
                    Ui.Warn("The amount received is less than the total.");
                    nPaid.Focus();
                    return false;
                }
                decimal p = pct();
                DataRow chosen = picked();
                string card = tbCard.Text.Trim();
                string holder = tbHolder.Text.Trim();
                if (chosen != null && Convert.ToBoolean(chosen["RequiresCard"]))
                {
                    if (card.Length < 3) { Ui.Warn("Enter the discount card or ID number."); tbCard.Focus(); return false; }
                    if (holder.Length < 2) { Ui.Warn("Enter the name on the card."); tbHolder.Focus(); return false; }
                }
                result = new PaymentInfo
                {
                    Method = m,
                    Tendered = m == "Cash" ? typed : total,
                    DiscountPct = p,
                    DiscountType = p <= 0 ? null
                        : (chosen != null ? Convert.ToString(chosen["Name"]) + " " + p.ToString("0.##") + "%" : "Discount " + p.ToString("0.##") + "%"),
                    DiscountTypeId = chosen == null ? (int?)null : Convert.ToInt32(chosen["DiscountTypeID"]),
                    CardNo = card.Length == 0 ? null : card,
                    Holder = holder.Length == 0 ? null : holder
                };
                return true;
            };

            return dlg.Run(owner) ? result : null;
        }

        public static string VoidReason(IWin32Window owner, int orderId)
        {
            var dlg = new FieldDialog("Void Order #" + orderId);
            dlg.AddNote("The items go back into stock and the sale is removed from today's totals.", 40);
            ComboBox cb = dlg.AddCombo("Reason", new[] { "Customer cancelled", "Wrong order", "Cashier mistake", "Other" }, "Customer cancelled");
            TextBox tb = dlg.AddText("Details (optional)", "", 80);

            string reason = null;
            dlg.Saver = () =>
            {
                string r = Convert.ToString(cb.SelectedItem);
                if (tb.Text.Trim().Length > 0) r += ": " + tb.Text.Trim();
                reason = r;
                return true;
            };
            return dlg.Run(owner) ? reason : null;
        }

        public static RefundChoice Refund(IWin32Window owner, int orderId)
        {
            DataTable lines = Repo.RefundableLines(orderId);
            if (lines.Rows.Count == 0)
            {
                Ui.Info("Everything on this order has already been refunded.");
                return null;
            }

            var names = new List<string>();
            foreach (DataRow r in lines.Rows)
                names.Add(Ui.ProductName(r["Name"], r["SizeOrVariant"]) + "  (can refund " +
                          (Convert.ToInt32(r["Quantity"]) - Convert.ToInt32(r["RefundedQty"])) + ")");

            var dlg = new FieldDialog("Refund Item - Order #" + orderId);
            dlg.AddNote("Pick the item and how many to refund. The stock goes back and the order total drops.", 40);
            ComboBox cb = dlg.AddCombo("Item", names.ToArray(), names[0]);
            NumericUpDown nQty = dlg.AddNumber("Quantity", 1, 0, 1000m);
            ComboBox cbReason = dlg.AddCombo("Reason", new[] { "Wrong item", "Customer unhappy", "Cashier mistake", "Other" }, "Wrong item");
            Label lblAmount = dlg.AddNote("");

            Action refresh = () =>
            {
                int i = cb.SelectedIndex < 0 ? 0 : cb.SelectedIndex;
                DataRow r = lines.Rows[i];
                int left = Convert.ToInt32(r["Quantity"]) - Convert.ToInt32(r["RefundedQty"]);
                nQty.Maximum = left;
                if (nQty.Value > left) nQty.Value = left;
                lblAmount.Text = "Refund before any discount: " + Ui.Peso(Convert.ToDecimal(r["Price"]) * nQty.Value);
            };
            cb.SelectedIndexChanged += (s, e) => refresh();
            nQty.ValueChanged += (s, e) => refresh();
            refresh();

            RefundChoice choice = null;
            dlg.Saver = () =>
            {
                if (nQty.Value < 1) { Ui.Warn("Enter a quantity of at least 1."); nQty.Focus(); return false; }
                DataRow r = lines.Rows[cb.SelectedIndex < 0 ? 0 : cb.SelectedIndex];
                choice = new RefundChoice
                {
                    ProductId = Convert.ToInt32(r["ProductID"]),
                    Qty = (int)nQty.Value,
                    Reason = Convert.ToString(cbReason.SelectedItem)
                };
                return true;
            };
            return dlg.Run(owner) ? choice : null;
        }

        public static bool Wastage(IWin32Window owner, int productId)
        {
            DataRow row = Repo.Product(productId);
            if (row == null) return false;

            var dlg = new FieldDialog("Record Wastage");
            dlg.AddNote(Ui.ProductName(row["Name"], row["SizeOrVariant"]) + "\r\nIn stock now: " + Convert.ToInt32(row["CurrentStock"]), 40);
            NumericUpDown nQty = dlg.AddNumber("Quantity to write off", 1, 0, 1000000m);
            ComboBox cbReason = dlg.AddCombo("Reason", new[] { "Expired", "Spoiled", "Dropped / damaged", "Other" }, "Expired");
            TextBox tbNote = dlg.AddText("Details (optional)", "", 60);

            dlg.Saver = () =>
            {
                if (nQty.Value < 1) { Ui.Warn("Enter a quantity of at least 1."); nQty.Focus(); return false; }
                int have = Convert.ToInt32(row["CurrentStock"]);
                if (nQty.Value > have)
                { Ui.Warn("Only " + have + " in stock, so you can't write off " + (int)nQty.Value + "."); nQty.Focus(); return false; }
                if (nQty.Value == have &&
                    !Ui.Confirm("This writes off ALL " + have + " in stock.\r\n\r\nThe item will be marked Out of Stock and can't be ordered until it is restocked.\r\n\r\nContinue?", "Write off everything"))
                    return false;
                string reason = Convert.ToString(cbReason.SelectedItem);
                if (tbNote.Text.Trim().Length > 0) reason += " - " + tbNote.Text.Trim();
                Repo.RecordWastage(productId, (int)nQty.Value, reason, Session.UserId);
                return true;
            };
            return dlg.Run(owner);
        }

        public static bool Restock(IWin32Window owner, int productId)
        {
            DataRow row = Repo.Product(productId);
            if (row == null) return false;

            var dlg = new FieldDialog("Restock");
            dlg.AddNote(Ui.ProductName(row["Name"], row["SizeOrVariant"]) + "\r\nIn stock now: " + Convert.ToInt32(row["CurrentStock"]));
            NumericUpDown nQty = dlg.AddNumber("Quantity to add", 1, 0, 1000000m);
            TextBox tbNote = dlg.AddText("Note (optional)", "", 80);

            dlg.Saver = () =>
            {
                if (nQty.Value < 1)
                {
                    Ui.Warn("Enter a quantity of at least 1.");
                    nQty.Focus();
                    return false;
                }
                int have = Convert.ToInt32(row["CurrentStock"]);
                if (nQty.Value >= StoreInfo.LargeRestock &&
                    !Ui.Confirm("Add " + (int)nQty.Value + " to the stock of " + Ui.ProductName(row["Name"], row["SizeOrVariant"]) +
                                " (now " + have + ")?\r\n\r\nThat is a lot. Check the number.", "Large restock"))
                { nQty.Focus(); return false; }
                Repo.Restock(productId, (int)nQty.Value, NullIfEmpty(tbNote.Text), Session.UserId);
                return true;
            };
            return dlg.Run(owner);
        }
    }
}
