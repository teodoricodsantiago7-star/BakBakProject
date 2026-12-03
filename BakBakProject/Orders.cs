using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BakBakProject
{
    public partial class Orders : Form
    {
        private DataGridView _orders;
        private DataGridView _lines;
        private Label _ordersTitle;
        private DateTimePicker _day;

        public Orders()
        {
            InitializeComponent();
            Nav.WireStaff(this);

            BuildHistory();

            CartPanel cart = CartPanel.Attach(guna2Panel35, 122);
            Nav.WireShortcuts(this, cart);
            cart.OrderPlaced += (s, e) => LoadOrders();

            Load += (s, e) => LoadOrders();
        }

        // ----- today's orders (top) and the items of the selected order (bottom) -----

        private void BuildHistory()
        {
            var layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 5;
            layout.Padding = new Padding(8);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));     // title
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));      // today's orders
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));      // gap
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));     // title
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));      // items
            // the free area between the sidebar and the order panel
            var host = new Panel();
            host.BackColor = Color.Cornsilk;
            host.Location = new Point(262, 92);
            host.Size = new Size(guna2Panel35.Left - 262 - 8, guna2Panel35.Bottom - 92);
            host.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(host);
            host.Controls.Add(layout);

            // title on the left, "view another day" on the right
            var titleRow = new Panel();
            titleRow.Dock = DockStyle.Fill;
            titleRow.Margin = new Padding(0);
            _ordersTitle = MakeTitle("Today's Orders");
            titleRow.Controls.Add(_ordersTitle);

            _day = new DateTimePicker();
            _day.Format = DateTimePickerFormat.Short;
            _day.MaxDate = DateTime.Today;
            _day.Value = DateTime.Today;
            _day.Width = 110;
            _day.Dock = DockStyle.Right;
            _day.ValueChanged += (s, e) => LoadOrders();
            var todayButton = new Button();
            todayButton.Text = "Today";
            todayButton.Width = 70;
            todayButton.Dock = DockStyle.Right;
            todayButton.FlatStyle = FlatStyle.Flat;
            todayButton.BackColor = Color.White;
            todayButton.Cursor = Cursors.Hand;
            todayButton.Click += (s, e) => { _day.Value = DateTime.Today; LoadOrders(); };
            titleRow.Controls.Add(_day);
            titleRow.Controls.Add(todayButton);
            _day.BringToFront();
            todayButton.BringToFront();
            layout.Controls.Add(titleRow, 0, 0);

            _orders = MakeGrid("Order #", "Time", "Type", "Cashier", "Items", "Total", "Payment", "Status");
            _orders.SelectionChanged += (s, e) => ShowLines();
            layout.Controls.Add(_orders, 0, 1);

            // per-row buttons: Receipt / Refund / Void
            Ui.AddActionButtons(_orders, ("Receipt", ShowReceipt), ("Refund", RefundItem), ("Void", VoidOrder));
            layout.Controls.Add(new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) }, 0, 2);   // small gap

            layout.Controls.Add(MakeTitle("Items in the selected order"), 0, 3);

            _lines = MakeGrid("Item", "Qty", "Price", "Subtotal");
            layout.Controls.Add(_lines, 0, 4);
        }

        private static Label MakeTitle(string text)
        {
            var l = new Label();
            l.Text = text;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Font = new Font("Bahnschrift SemiCondensed", 13F, FontStyle.Bold);
            return l;
        }

        private static DataGridView MakeGrid(params string[] headers)
        {
            var g = new DataGridView();
            g.Dock = DockStyle.Fill;
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.MultiSelect = false;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.BackgroundColor = Color.White;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 255, 128);
            g.DefaultCellStyle.SelectionForeColor = Color.Black;
            foreach (string h in headers)
            {
                var c = new DataGridViewTextBoxColumn();
                c.HeaderText = h;
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                g.Columns.Add(c);
            }
            return g;
        }

        private void LoadOrders()
        {
            try
            {
                bool today = _day.Value.Date == DateTime.Today;
                DataTable orders = today ? Repo.TodaysOrders() : RepoExtras.OrdersOn(_day.Value);
                Ui.Fill(_orders, orders, r => new object[]
                {
                    r["OrderID"],
                    Convert.ToDateTime(r["OrderDate"]).ToString("hh:mm tt"),
                    r["OrderType"], r["FullName"],
                    r["Items"] == DBNull.Value ? 0 : r["Items"],
                    Ui.Peso(Convert.ToDecimal(r["TotalAmount"])),
                    r["PaymentMethod"], r["Status"]
                }, "OrderID");

                decimal sum = 0;
                int count = 0;
                for (int i = 0; i < orders.Rows.Count; i++)
                {
                    bool voided = Convert.ToString(orders.Rows[i]["Status"]) == "Voided";
                    if (voided)
                    {
                        _orders.Rows[i].DefaultCellStyle.ForeColor = Color.Gray;
                        _orders.Rows[i].DefaultCellStyle.Font = new Font(_orders.Font, FontStyle.Strikeout);
                    }
                    else
                    {
                        sum += Convert.ToDecimal(orders.Rows[i]["TotalAmount"]);
                        count++;
                    }
                }
                _ordersTitle.Text = (today ? "Today's Orders" : "Orders on " + _day.Value.ToString("ddd, MMM d, yyyy")) +
                    "  -  " + count + " order(s), " + Ui.Peso(sum);

                ShowLines();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load today's orders.", ex);
            }
        }

        private void ShowReceipt(int orderId)
        {
            Receipt.Show(this, orderId);
        }

        private void RefundItem(int orderId)
        {
            RefundChoice choice = Dialogs.Refund(this, orderId);
            if (choice == null) return;
            try
            {
                decimal amount = Repo.RefundItem(orderId, choice.ProductId, choice.Qty, choice.Reason, Session.UserId);
                LoadOrders();
                Ui.Info("Refunded " + Ui.Peso(amount) + ".\r\nGive the customer that amount. The items are back in stock.");
            }
            catch (InvalidOperationException ex)
            {
                Ui.Warn(ex.Message);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not refund the item.", ex);
            }
        }

        private void VoidOrder(int orderId)
        {
            string reason = Dialogs.VoidReason(this, orderId);
            if (reason == null) return;
            if (!Ui.Confirm("Void order #" + orderId + " (" + reason + ")?\r\n\nThis can't be undone.", "Void Order")) return;
            try
            {
                Repo.VoidOrder(orderId, Session.UserId, reason);
                LoadOrders();
                Ui.Info("Order #" + orderId + " was voided and its stock restored.");
            }
            catch (InvalidOperationException ex)
            {
                Ui.Warn(ex.Message);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not void the order.", ex);
            }
        }

        private void ShowLines()
        {
            _lines.Rows.Clear();
            int? id = Ui.SelectedId(_orders);
            if (!id.HasValue) return;

            try
            {
                Ui.Fill(_lines, Repo.OrderLines(id.Value), r => new object[]
                {
                    Ui.ProductName(r["Name"], r["SizeOrVariant"]), r["Quantity"],
                    Ui.Peso(Convert.ToDecimal(r["Price"])), Ui.Peso(Convert.ToDecimal(r["Subtotal"]))
                });
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the order items.", ex);
            }
        }
    }
}
