using System;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;

namespace BakBakProject
{
    internal static class Receipt
    {
        private const int Width = 38;

        private static string Money(decimal d)
        {
            return "P" + d.ToString("N2");
        }

        private static string Center(string s)
        {
            if (s.Length >= Width) return s;
            return new string(' ', (Width - s.Length) / 2) + s;
        }

        private static string Row(string left, string right)
        {
            int space = Width - right.Length;
            if (left.Length > space - 1) left = left.Substring(0, Math.Max(0, space - 1));
            return left.PadRight(space) + right;
        }

        public static string Build(int orderId)
        {
            DataRow o = Repo.OrderHeader(orderId);
            if (o == null) return "Order not found.";

            DataTable lines = Repo.OrderLines(orderId);
            string line = new string('-', Width);
            var sb = new StringBuilder();

            if (StoreInfo.Name.Length > 0) sb.AppendLine(Center(StoreInfo.Name));
            if (StoreInfo.Tagline.Length > 0) sb.AppendLine(Center(StoreInfo.Tagline));
            if (StoreInfo.Address.Length > 0) sb.AppendLine(Center(StoreInfo.Address));
            if (StoreInfo.Phone.Length > 0) sb.AppendLine(Center(StoreInfo.Phone));
            sb.AppendLine(line);
            sb.AppendLine(Row("Order #" + orderId, Convert.ToString(o["OrderType"])));
            sb.AppendLine(Convert.ToDateTime(o["OrderDate"]).ToString("MMM dd, yyyy  hh:mm tt"));
            sb.AppendLine("Cashier: " + Convert.ToString(o["FullName"]));
            sb.AppendLine(line);

            foreach (DataRow r in lines.Rows)
            {
                string name = Convert.ToInt32(r["Quantity"]) + " x " + Ui.ProductName(r["Name"], r["SizeOrVariant"]);
                sb.AppendLine(Row(name, Money(Convert.ToDecimal(r["Subtotal"]))));
                if (r["RefundedQty"] != DBNull.Value && Convert.ToInt32(r["RefundedQty"]) > 0)
                    sb.AppendLine("   (refunded " + Convert.ToInt32(r["RefundedQty"]) + ")");
                if (r["Note"] != DBNull.Value && Convert.ToString(r["Note"]).Length > 0)
                    sb.AppendLine("   * " + Convert.ToString(r["Note"]));
            }

            sb.AppendLine(line);
            decimal total = Convert.ToDecimal(o["TotalAmount"]);
            decimal discount = o["DiscountAmount"] == DBNull.Value ? 0m : Convert.ToDecimal(o["DiscountAmount"]);
            if (discount > 0)
            {
                sb.AppendLine(Row("Subtotal", Money(total + discount)));
                sb.AppendLine(Row("Discount (" + Convert.ToString(o["DiscountType"]) + ")", "-" + Money(discount)));
                if (o["DiscountCardNo"] != DBNull.Value && Convert.ToString(o["DiscountCardNo"]).Length > 0)
                    sb.AppendLine("   Card/ID: " + Convert.ToString(o["DiscountCardNo"]));
                if (o["DiscountHolder"] != DBNull.Value && Convert.ToString(o["DiscountHolder"]).Length > 0)
                    sb.AppendLine("   Name: " + Convert.ToString(o["DiscountHolder"]));
            }
            sb.AppendLine(Row("TOTAL", Money(total)));
            decimal refunded = o["RefundedAmount"] == DBNull.Value ? 0m : Convert.ToDecimal(o["RefundedAmount"]);
            if (refunded > 0) sb.AppendLine(Row("Refunded so far", Money(refunded)));
            decimal paidTotal = total + refunded;

            if (o["PaymentMethod"] != DBNull.Value)
            {
                sb.AppendLine(Row("Payment (" + Convert.ToString(o["PaymentMethod"]) + ")",
                    o["AmountTendered"] == DBNull.Value ? Money(total) : Money(Convert.ToDecimal(o["AmountTendered"]))));
                if (o["AmountTendered"] != DBNull.Value)
                    sb.AppendLine(Row("Change", Money(Convert.ToDecimal(o["AmountTendered"]) - paidTotal)));
            }

            sb.AppendLine(line);
            if (Convert.ToString(o["Status"]) == "Voided")
            {
                sb.AppendLine(Center("*** VOIDED ***"));
                sb.AppendLine(line);
            }
            if (StoreInfo.Footer.Length > 0) sb.AppendLine(Center(StoreInfo.Footer));
            return sb.ToString();
        }

        public static string Preview(string name, string tagline, string address, string phone, string footer)
        {
            string line = new string('-', Width);
            var sb = new StringBuilder();
            if (name.Length > 0) sb.AppendLine(Center(name));
            if (tagline.Length > 0) sb.AppendLine(Center(tagline));
            if (address.Length > 0) sb.AppendLine(Center(address));
            if (phone.Length > 0) sb.AppendLine(Center(phone));
            sb.AppendLine(line);
            sb.AppendLine(Row("Order #123", "Dine-in"));
            sb.AppendLine(DateTime.Now.ToString("MMM dd, yyyy  hh:mm tt"));
            sb.AppendLine("Cashier: Cashier 01");
            sb.AppendLine(line);
            sb.AppendLine(Row("2 x Original (6pcs)", Money(520m)));
            sb.AppendLine(Row("1 x Plain Rice", Money(25m)));
            sb.AppendLine(line);
            sb.AppendLine(Row("TOTAL", Money(545m)));
            sb.AppendLine(Row("Payment (Cash)", Money(600m)));
            sb.AppendLine(Row("Change", Money(55m)));
            sb.AppendLine(line);
            if (footer.Length > 0) sb.AppendLine(Center(footer));
            return sb.ToString();
        }

        public static void Show(IWin32Window owner, int orderId)
        {
            try
            {
                using (var form = new ReceiptForm(Build(orderId), "Receipt - Order #" + orderId))
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not show the receipt.", ex);
            }
        }
    }

    internal sealed class ReceiptForm : Form
    {
        private readonly string _text;

        public ReceiptForm(string text, string title)
        {
            _text = text;

            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(400, 540);
            BackColor = Color.Cornsilk;

            var box = new TextBox();
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Vertical;
            box.Font = new Font("Courier New", 10F);
            box.BackColor = Color.White;
            box.Dock = DockStyle.Fill;
            box.Text = text;
            box.SelectionStart = 0;
            box.SelectionLength = 0;
            Controls.Add(box);

            var bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 52;

            var print = new Button();
            print.Text = "Print";
            print.Size = new Size(110, 34);
            print.Location = new Point(170, 9);
            print.FlatStyle = FlatStyle.Flat;
            print.BackColor = Color.FromArgb(255, 255, 128);
            print.Click += (s, e) => PrintReceipt();

            var close = new Button();
            close.Text = "Close";
            close.Size = new Size(100, 34);
            close.Location = new Point(290, 9);
            close.FlatStyle = FlatStyle.Flat;
            close.BackColor = Color.White;
            close.DialogResult = DialogResult.Cancel;

            bottom.Controls.Add(print);
            bottom.Controls.Add(close);
            Controls.Add(bottom);
            CancelButton = close;
        }

        private void PrintReceipt()
        {
            try
            {
                using (var doc = new PrintDocument())
                {
                    doc.PrintPage += (s, e) =>
                    {
                        using (var font = new Font("Courier New", 9F))
                            e.Graphics.DrawString(_text, font, Brushes.Black, e.MarginBounds.Left, e.MarginBounds.Top);
                    };
                    using (var dialog = new PrintDialog())
                    {
                        dialog.Document = doc;
                        if (dialog.ShowDialog(this) == DialogResult.OK) doc.Print();
                    }
                }
            }
            catch (Exception ex)
            {
                Ui.Warn("Could not print.\r\n\r\n" + ex.Message);
            }
        }
    }
}
