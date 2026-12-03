using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BakBakProject
{
    internal sealed class ChartPanel : Panel
    {
        public ChartPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    /// <summary>Best sellers as a bar chart (today / last 7 days / last 30 days). Drawn in code.</summary>
    internal sealed class TopSellersForm : Form
    {
        private readonly ComboBox _range = new ComboBox();
        private readonly ChartPanel _chart = new ChartPanel();
        private DataTable _data = new DataTable();

        public static void Open(IWin32Window owner)
        {
            try
            {
                using (var form = new TopSellersForm())
                    form.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not open the top sellers chart.", ex);
            }
        }

        private TopSellersForm()
        {
            Text = "Top sellers";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(720, 460);
            BackColor = Color.Cornsilk;

            var top = new Panel { Dock = DockStyle.Top, Height = 44 };
            var label = new Label { Text = "Show:", AutoSize = true, Location = new Point(12, 14) };
            _range.DropDownStyle = ComboBoxStyle.DropDownList;
            _range.Items.AddRange(new object[] { "Today", "Last 7 days", "Last 30 days" });
            _range.Location = new Point(60, 10);
            _range.Width = 160;
            top.Controls.Add(label);
            top.Controls.Add(_range);

            _chart.Dock = DockStyle.Fill;
            _chart.BackColor = Color.White;
            _chart.Paint += (s, e) => Draw(e.Graphics, _chart.ClientSize);

            Controls.Add(_chart);
            Controls.Add(top);
            top.BringToFront();

            _range.SelectedIndexChanged += (s, e) => LoadData();
            _range.SelectedIndex = 1;      // last 7 days
        }

        private void LoadData()
        {
            int days = _range.SelectedIndex == 0 ? 1 : (_range.SelectedIndex == 1 ? 7 : 30);
            _data = Repo.TopSellers(days, 10);
            _chart.Invalidate();
        }

        private void Draw(Graphics g, Size size)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            using (var titleFont = new Font("Segoe UI", 12F, FontStyle.Bold))
            using (var font = new Font("Segoe UI", 9.5F))
            using (var bold = new Font("Segoe UI", 9.5F, FontStyle.Bold))
            {
                g.DrawString("Units sold - " + Convert.ToString(_range.SelectedItem), titleFont, Brushes.Black, 14, 10);

                if (_data.Rows.Count == 0)
                {
                    g.DrawString("No sales in this period yet.", font, Brushes.DimGray, 14, 50);
                    return;
                }

                int max = 1;
                foreach (DataRow r in _data.Rows) max = Math.Max(max, Convert.ToInt32(r["Qty"]));

                const int labelWidth = 230;
                const int top = 48;
                int rowH = Math.Min(38, Math.Max(22, (size.Height - top - 12) / Math.Max(1, _data.Rows.Count)));
                int barMax = size.Width - labelWidth - 80;

                using (var bar = new SolidBrush(Color.FromArgb(255, 193, 7)))
                using (var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center })
                using (var right = new StringFormat { LineAlignment = StringAlignment.Center })
                {
                    for (int i = 0; i < _data.Rows.Count; i++)
                    {
                        DataRow r = _data.Rows[i];
                        int qty = Convert.ToInt32(r["Qty"]);
                        int y = top + i * rowH;

                        g.DrawString(Convert.ToString(r["Item"]), font, Brushes.Black,
                            new RectangleF(14, y, labelWidth - 10, rowH), fmt);

                        int w = Math.Max(3, (int)((long)barMax * qty / max));
                        var rect = new Rectangle(labelWidth, y + 4, w, rowH - 8);
                        g.FillRectangle(bar, rect);
                        g.DrawString(qty.ToString(), bold, Brushes.Black,
                            new RectangleF(labelWidth + w + 6, y, 70, rowH), right);
                    }
                }
            }
        }
    }
}
