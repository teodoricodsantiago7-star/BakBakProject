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

    /// <summary>
    /// The order being built by the cashier. Static so it survives moving between the
    /// Chickens / Others / Orders screens.
    /// </summary>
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

        /// <summary>+1 / -1 on an existing line. Going to zero removes it.</summary>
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

        public static void Clear()
        {
            _lines.Clear();
            Raise();
        }

        /// <summary>Replaces the order with copies of the given lines (recall of a held order).</summary>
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

    internal sealed class HeldOrder
    {
        public string Label;
        public DateTime Time;
        public string OrderType;
        public List<CartLine> Lines;

        public int Items { get { return Lines.Sum(l => l.Quantity); } }
        public decimal Total { get { return Lines.Sum(l => l.Total); } }
    }

    /// <summary>Orders parked while the cashier serves someone else. Kept in memory for the session.</summary>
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

    /// <summary>Pick a held order to bring back (or discard).</summary>
    internal sealed class HeldOrdersForm : System.Windows.Forms.Form
    {
        private readonly System.Windows.Forms.ListBox _list = new System.Windows.Forms.ListBox();
        public HeldOrder Chosen;

        public HeldOrdersForm()
        {
            Text = "Held orders";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new System.Drawing.Size(460, 330);
            BackColor = System.Drawing.Color.Cornsilk;

            _list.Location = new System.Drawing.Point(12, 12);
            _list.Size = new System.Drawing.Size(436, 258);
            _list.Font = new System.Drawing.Font("Segoe UI", 10F);
            _list.DoubleClick += (s, e) => Recall();
            Controls.Add(_list);

            var recall = MakeButton("Recall", 12, System.Drawing.Color.FromArgb(255, 255, 128));
            recall.Click += (s, e) => Recall();
            var discard = MakeButton("Discard", 130, System.Drawing.Color.White);
            discard.Click += (s, e) => Discard();
            var close = MakeButton("Close", 348, System.Drawing.Color.White);
            close.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            Controls.Add(recall);
            Controls.Add(discard);
            Controls.Add(close);
            CancelButton = close;

            Fill();
        }

        private System.Windows.Forms.Button MakeButton(string text, int x, System.Drawing.Color back)
        {
            var b = new System.Windows.Forms.Button();
            b.Text = text;
            b.Size = new System.Drawing.Size(100, 34);
            b.Location = new System.Drawing.Point(x, 284);
            b.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            b.BackColor = back;
            return b;
        }

        private void Fill()
        {
            _list.Items.Clear();
            foreach (HeldOrder h in HeldOrders.All)
                _list.Items.Add(h.Label + "  -  " + h.OrderType + "  -  " + h.Items + " item(s)  -  " +
                                Ui.Peso(h.Total) + "  -  " + h.Time.ToString("hh:mm tt"));
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        }

        private void Recall()
        {
            if (_list.SelectedIndex < 0) return;
            Chosen = HeldOrders.All[_list.SelectedIndex];
            DialogResult = System.Windows.Forms.DialogResult.OK;
        }

        private void Discard()
        {
            if (_list.SelectedIndex < 0) return;
            HeldOrder h = HeldOrders.All[_list.SelectedIndex];
            if (!Ui.Confirm("Discard \"" + h.Label + "\"? Its items are removed for good.")) return;
            HeldOrders.Remove(h);
            Fill();
            if (HeldOrders.Count == 0) DialogResult = System.Windows.Forms.DialogResult.Cancel;
        }
    }
}
