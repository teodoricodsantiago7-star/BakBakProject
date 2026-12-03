using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BakBakProject
{
    /// <summary>
    /// Lists products that have no card on the designed menu screens (anything added later under
    /// Products / Categories). Staff can add them to the order; admins can change their price.
    /// </summary>
    internal sealed class ExtraItemsForm : Form
    {
        private readonly bool _admin;
        private readonly DataGridView _grid = new DataGridView();
        private readonly TextBox _search = new TextBox();
        private readonly ComboBox _category = new ComboBox();
        private readonly Label _status = new Label();
        private DataTable _items;

        public static void Open(IWin32Window owner, bool adminMode)
        {
            try
            {
                using (var form = new ExtraItemsForm(adminMode))
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the other items.", ex);
            }
        }

        private ExtraItemsForm(bool admin)
        {
            _admin = admin;

            Text = admin ? "Other items - prices" : "Other items - add to order";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(760, 520);
            BackColor = Color.Cornsilk;

            var top = new Panel { Dock = DockStyle.Top, Height = 46 };
            _search.Location = new Point(12, 12);
            _search.Width = 300;
            _category.Location = new Point(324, 12);
            _category.Width = 220;
            _category.DropDownStyle = ComboBoxStyle.DropDownList;
            var hint = new Label
            {
                Text = "Items added after the menu was designed",
                ForeColor = Color.DimGray,
                AutoSize = true,
                Location = new Point(556, 15)
            };
            top.Controls.Add(_search);
            top.Controls.Add(_category);
            top.Controls.Add(hint);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 56 };
            _status.AutoSize = false;
            _status.Location = new Point(12, 8);
            _status.Size = new Size(420, 40);
            _status.ForeColor = Color.DarkGreen;

            var act = new Button
            {
                Text = admin ? "Change price" : "Add to order",
                Size = new Size(140, 36),
                Location = new Point(468, 10),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(255, 255, 128),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold)
            };
            act.Click += (s, e) => Act();

            var close = new Button
            {
                Text = "Close",
                Size = new Size(120, 36),
                Location = new Point(620, 10),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                DialogResult = DialogResult.Cancel
            };
            bottom.Controls.Add(_status);
            bottom.Controls.Add(act);
            bottom.Controls.Add(close);
            CancelButton = close;

            Ui.PrepareGrid(_grid);
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.White;
            _grid.RowHeadersVisible = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.Columns.Add("Item", "Item");
            _grid.Columns.Add("Category", "Category");
            _grid.Columns.Add("Price", "Price");
            _grid.Columns.Add("Stock", "Stock");
            _grid.Columns.Add("Status", "Status");
            _grid.Columns[0].FillWeight = 160;
            _grid.Columns[2].FillWeight = 60;
            _grid.Columns[3].FillWeight = 50;

            Controls.Add(_grid);
            Controls.Add(top);
            Controls.Add(bottom);
            top.BringToFront();
            bottom.BringToFront();
            _grid.BringToFront();

            Load += (s, e) => LoadItems();
            _search.TextChanged += (s, e) => ShowRows();
            _category.SelectedIndexChanged += (s, e) => ShowRows();
        }

        private void LoadItems()
        {
            HashSet<string> onCards = MenuMap.CardCodes();
            DataTable all = Repo.MenuProducts();
            _items = all.Clone();
            foreach (DataRow r in all.Rows)
            {
                if (onCards.Contains(Convert.ToString(r["ProductCode"]))) continue;
                if (!_admin && Convert.ToString(r["Status"]) == "Discontinued") continue;
                _items.ImportRow(r);
            }

            _category.Items.Clear();
            _category.Items.Add("All categories");
            foreach (string c in _items.Rows.Cast<DataRow>().Select(r => Convert.ToString(r["CategoryName"])).Distinct().OrderBy(x => x))
                _category.Items.Add(c);
            _category.SelectedIndex = 0;     // triggers ShowRows
            ShowRows();
        }

        private void ShowRows()
        {
            if (_items == null) return;
            string text = _search.Text.Trim();
            string cat = _category.SelectedIndex > 0 ? Convert.ToString(_category.SelectedItem) : null;

            _grid.Rows.Clear();
            foreach (DataRow r in _items.Rows)
            {
                string display = Ui.ProductName(r["Name"], r["SizeOrVariant"]);
                if (cat != null && Convert.ToString(r["CategoryName"]) != cat) continue;
                if (text.Length > 0 && display.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0) continue;

                int i = _grid.Rows.Add(display, r["CategoryName"], Ui.PriceTag(Convert.ToDecimal(r["UnitPrice"])),
                                       r["CurrentStock"], r["Status"]);
                _grid.Rows[i].Tag = r["ProductID"];
            }

            if (_grid.Rows.Count == 0)
                _status.Text = _items.Rows.Count == 0
                    ? "Nothing here yet. Products you add that are not on the designed menu appear in this list."
                    : "No items match.";
            else
                _status.Text = "";
        }

        private DataRow SelectedItem()
        {
            int? id = Ui.SelectedId(_grid);
            if (!id.HasValue) { Ui.Info("Select an item first."); return null; }
            return _items.Rows.Cast<DataRow>().FirstOrDefault(r => Convert.ToInt32(r["ProductID"]) == id.Value);
        }

        private void Act()
        {
            DataRow r = SelectedItem();
            if (r == null) return;

            string display = Ui.ProductName(r["Name"], r["SizeOrVariant"]);
            decimal price = Convert.ToDecimal(r["UnitPrice"]);
            int id = Convert.ToInt32(r["ProductID"]);

            try
            {
                if (_admin)
                {
                    decimal? chosen = Dialogs.Price(this, display, price);
                    if (!chosen.HasValue || chosen.Value == price) return;
                    Repo.UpdatePrice(id, chosen.Value);
                    r["UnitPrice"] = chosen.Value;
                    ShowRows();
                    _status.Text = display + " is now " + Ui.PriceTag(chosen.Value) + ".";
                }
                else
                {
                    int stock = Convert.ToInt32(r["CurrentStock"]);
                    if (Convert.ToString(r["Status"]) != "Available" || stock <= 0)
                    {
                        Ui.Warn(display + " is sold out.");
                        return;
                    }
                    string message;
                    if (!Cart.TryAdd(id, display, price, stock, out message)) { Ui.Warn(message); return; }
                    _status.Text = "Added: " + display;
                }
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not complete that.", ex);
            }
        }
    }
}
