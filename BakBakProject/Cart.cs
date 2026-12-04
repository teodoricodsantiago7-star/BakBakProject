using System;
using System.Collections.Generic;
using System.Linq;

namespace BakBakProject
{
    internal sealed class CartLine
    {
        public int ProductId;
        public string Display;
        public decimal Price;
        public int Quantity;
        public int Stock;
        public string Note = "";

        public decimal Total { get { return Price * Quantity; } }
    }

    internal static class Cart
    {
        private static readonly List<CartLine> _lines = new List<CartLine>();

        public static IList<CartLine> Lines { get { return _lines; } }
        public static event EventHandler Changed;

        public static int Count { get { return _lines.Sum(l => l.Quantity); } }
        public static decimal Total { get { return _lines.Sum(l => l.Total); } }

        private static void Raise()
        {
            EventHandler handler = Changed;
            if (handler != null) handler(null, EventArgs.Empty);
        }

        public static bool TryAdd(int productId, string display, decimal price, int stock, out string message)
        {
            message = null;
            CartLine line = _lines.FirstOrDefault(l => l.ProductId == productId);
            int newQty = (line == null ? 0 : line.Quantity) + 1;

            if (newQty > stock)
            {
                message = stock <= 0
                    ? display + " is out of stock."
                    : "Only " + stock + " left of " + display + ".";
                return false;
            }

            if (line == null)
            {
                line = new CartLine { ProductId = productId, Display = display };
                _lines.Add(line);
            }
            line.Price = price;
            line.Stock = stock;
            line.Quantity = newQty;
            Raise();
            return true;
        }

        public static bool TryChange(int productId, int delta, out string message)
        {
            message = null;
            CartLine line = _lines.FirstOrDefault(l => l.ProductId == productId);
            if (line == null) return false;

            int newQty = line.Quantity + delta;
            if (newQty <= 0)
            {
                _lines.Remove(line);
            }
            else
            {
                if (delta > 0 && newQty > line.Stock)
                {
                    message = "Only " + line.Stock + " left of " + line.Display + ".";
                    return false;
                }
                line.Quantity = newQty;
            }
            Raise();
            return true;
        }

        public static void SetNote(int productId, string note)
        {
            CartLine line = _lines.FirstOrDefault(l => l.ProductId == productId);
            if (line == null) return;
            line.Note = (note ?? "").Trim();
            Raise();
        }

        public static void Remove(int productId)
        {
            _lines.RemoveAll(l => l.ProductId == productId);
            Raise();
        }

        public static void Touch()
        {
            Raise();
        }

        public static void Clear()
        {
            _lines.Clear();
            Raise();
        }

        public static void Load(IEnumerable<CartLine> lines)
        {
            _lines.Clear();
            foreach (CartLine l in lines)
                _lines.Add(new CartLine
                {
                    ProductId = l.ProductId, Display = l.Display, Price = l.Price,
                    Quantity = l.Quantity, Stock = l.Stock, Note = l.Note
                });
            Raise();
        }
    }

    internal static class CartRefresh
    {
        public static string Run()
        {
            if (Cart.Lines.Count == 0) return null;
            string ids = string.Join(",", Cart.Lines.Select(l => l.ProductId.ToString()));
            System.Data.DataTable t = Db.Query("SELECT ProductID, UnitPrice, CurrentStock, Status FROM Products WHERE IsArchived = 0 AND ProductID IN (" + ids + ")");
            var notes = new List<string>();

            foreach (CartLine l in Cart.Lines.ToList())
            {
                System.Data.DataRow r = t.Select("ProductID = " + l.ProductId).FirstOrDefault();
                int stock = r == null ? 0 : Convert.ToInt32(r["CurrentStock"]);
                bool sellable = r != null && Convert.ToString(r["Status"]) == "Available" && stock > 0;
                if (!sellable)
                {
                    Cart.Remove(l.ProductId);
                    notes.Add(l.Display + " is no longer available and was removed.");
                    continue;
                }

                decimal price = Convert.ToDecimal(r["UnitPrice"]);
                if (price != l.Price)
                {
                    notes.Add(l.Display + " price changed: " + Ui.Peso(l.Price) + " -> " + Ui.Peso(price) + ".");
                    l.Price = price;
                }
                l.Stock = stock;
                if (l.Quantity > stock)
                {
                    notes.Add("Only " + stock + " left of " + l.Display + "; quantity lowered from " + l.Quantity + ".");
                    l.Quantity = stock;
                }
            }
            Cart.Touch();
            return notes.Count == 0 ? null : string.Join("\r\n", notes);
        }
    }

    internal sealed class HeldOrder
    {
        public string Label;
        public DateTime Time;
        public string OrderType;
        public List<CartLine> Lines;

        public int Items { get { return Lines.Sum(l => l.Quantity); } }
        public decimal Total { get { return Lines.Sum(l => l.Total); } }

        public bool Matches(string q)
        {
            if (string.IsNullOrWhiteSpace(q)) return true;
            foreach (string word in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool hit =
                    Contains(Label, word) || Contains(OrderType, word) ||
                    Contains(Total.ToString("0.##"), word) || Contains(Time.ToString("hh:mm tt"), word) ||
                    Lines.Any(l => Contains(l.Display, word) || Contains(l.Note, word));
                if (!hit) return false;
            }
            return true;
        }

        private static bool Contains(string text, string word)
        {
            return text != null && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    internal static class HeldOrders
    {
        private static readonly List<HeldOrder> _held = new List<HeldOrder>();
        private static int _counter;

        public static event EventHandler Changed;
        public static IList<HeldOrder> All { get { return _held; } }
        public static int Count { get { return _held.Count; } }

        private static void Raise()
        {
            EventHandler h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        public static string NextLabel()
        {
            return "Held #" + (_counter + 1);
        }

        public static void Add(string label, string orderType)
        {
            _counter++;
            _held.Add(new HeldOrder
            {
                Label = string.IsNullOrWhiteSpace(label) ? "Held #" + _counter : label.Trim(),
                Time = DateTime.Now,
                OrderType = orderType,
                Lines = Cart.Lines.Select(l => new CartLine
                {
                    ProductId = l.ProductId, Display = l.Display, Price = l.Price,
                    Quantity = l.Quantity, Stock = l.Stock, Note = l.Note
                }).ToList()
            });
            Raise();
        }

        public static void Remove(HeldOrder order)
        {
            _held.Remove(order);
            Raise();
        }

        public static void Clear()
        {
            _held.Clear();
            Raise();
        }
    }

    internal sealed class HeldOrdersForm : System.Windows.Forms.Form
    {
        private readonly System.Windows.Forms.TextBox _search = new System.Windows.Forms.TextBox();
        private readonly System.Windows.Forms.ListBox _list = new System.Windows.Forms.ListBox();
        private readonly System.Windows.Forms.Label _details = new System.Windows.Forms.Label();
        private readonly List<HeldOrder> _shown = new List<HeldOrder>();
        public HeldOrder Chosen;

        public HeldOrdersForm()
        {
            Text = "Held orders";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new System.Drawing.Size(520, 470);
            BackColor = System.Drawing.Color.Cornsilk;
            Font = new System.Drawing.Font("Segoe UI", 9.5F);

            var lbl = new System.Windows.Forms.Label();
            lbl.Text = "Search";
            lbl.Location = new System.Drawing.Point(12, 17);
            lbl.AutoSize = true;
            Controls.Add(lbl);

            _search.Location = new System.Drawing.Point(72, 13);
            _search.Size = new System.Drawing.Size(436, 27);
            _search.TextChanged += (s, e) => Fill();
            _search.KeyDown += Search_KeyDown;
            Controls.Add(_search);

            _list.Location = new System.Drawing.Point(12, 50);
            _list.Size = new System.Drawing.Size(496, 200);
            _list.Font = new System.Drawing.Font("Segoe UI", 10F);
            _list.IntegralHeight = false;
            _list.DoubleClick += (s, e) => Recall();
            _list.SelectedIndexChanged += (s, e) => ShowDetails();
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == System.Windows.Forms.Keys.Enter) { e.SuppressKeyPress = true; Recall(); }
            };
            Controls.Add(_list);

            _details.Location = new System.Drawing.Point(12, 258);
            _details.Size = new System.Drawing.Size(496, 140);
            _details.BackColor = System.Drawing.Color.White;
            _details.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            _details.Padding = new System.Windows.Forms.Padding(6);
            Controls.Add(_details);

            var recall = MakeButton("Recall", 12, System.Drawing.Color.FromArgb(255, 255, 128));
            recall.Click += (s, e) => Recall();
            var discard = MakeButton("Discard", 130, System.Drawing.Color.White);
            discard.Click += (s, e) => Discard();
            var close = MakeButton("Close", 408, System.Drawing.Color.White);
            close.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            Controls.Add(recall);
            Controls.Add(discard);
            Controls.Add(close);
            CancelButton = close;

            Fill();
            Shown += (s, e) => _search.Focus();
        }

        private void Search_KeyDown(object sender, System.Windows.Forms.KeyEventArgs e)
        {
            if (e.KeyCode == System.Windows.Forms.Keys.Down && _list.Items.Count > 0)
            {
                e.SuppressKeyPress = true;
                _list.Focus();
            }
            else if (e.KeyCode == System.Windows.Forms.Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Recall();
            }
        }

        private System.Windows.Forms.Button MakeButton(string text, int x, System.Drawing.Color back)
        {
            var b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Size = new System.Drawing.Size(100, 34);
            b.Location = new System.Drawing.Point(x, 418);
            b.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            b.BackColor = back;
            return b;
        }

        private void Fill()
        {
            _shown.Clear();
            _list.Items.Clear();
            foreach (HeldOrder h in HeldOrders.All)
            {
                if (!h.Matches(_search.Text)) continue;
                _shown.Add(h);
                _list.Items.Add(h.Label + "  -  " + h.OrderType + "  -  " + h.Items + " item(s)  -  " +
                                Ui.Peso(h.Total) + "  -  " + Ago(h.Time));
            }
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            else ShowDetails();
        }

        private static string Ago(DateTime t)
        {
            TimeSpan d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "just now";
            if (d.TotalMinutes < 60) return (int)d.TotalMinutes + " min ago";
            return t.ToString("hh:mm tt");
        }

        private void ShowDetails()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count)
            {
                _details.Text = HeldOrders.Count == 0 ? "" : "No held order matches your search.";
                return;
            }
            HeldOrder h = _shown[_list.SelectedIndex];
            var sb = new System.Text.StringBuilder();
            foreach (CartLine l in h.Lines)
            {
                sb.AppendLine(l.Quantity + " x " + l.Display + "   " + Ui.Peso(l.Total));
                if (!string.IsNullOrEmpty(l.Note)) sb.AppendLine("      note: " + l.Note);
            }
            _details.Text = sb.ToString().TrimEnd();
        }

        private void Recall()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count) return;
            Chosen = _shown[_list.SelectedIndex];
            DialogResult = System.Windows.Forms.DialogResult.OK;
        }

        private void Discard()
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _shown.Count) return;
            HeldOrder h = _shown[_list.SelectedIndex];
            if (!Ui.Confirm("Discard \"" + h.Label + "\"? Its items are removed for good.")) return;
            HeldOrders.Remove(h);
            if (HeldOrders.Count == 0) { DialogResult = System.Windows.Forms.DialogResult.Cancel; return; }
            Fill();
        }
    }
}
