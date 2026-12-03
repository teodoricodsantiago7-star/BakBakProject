using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace BakBakProject
{
    /// <summary>
    /// Prints whatever a report grid currently shows. The preview window has a Print button;
    /// choosing "Microsoft Print to PDF" as the printer gives a PDF file.
    /// </summary>
    internal static class ReportPrinter
    {
        public static void Print(IWin32Window owner, string title, DataGridView grid)
        {
            if (grid.Rows.Count == 0)
            {
                Ui.Info("There is nothing to print. Generate a report first.");
                return;
            }

            try
            {
                DataGridViewColumn[] cols = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && !(c is DataGridViewButtonColumn)).ToArray();
                var font = new Font("Segoe UI", 9F);
                var bold = new Font("Segoe UI", 9F, FontStyle.Bold);
                var big = new Font("Segoe UI", 14F, FontStyle.Bold);

                int nextRow = 0;
                int pageNo = 0;
                float[] widths = null;

                var doc = new PrintDocument();
                doc.DefaultPageSettings.Landscape = true;
                doc.DocumentName = title;

                doc.BeginPrint += (s, e) => { nextRow = 0; pageNo = 0; widths = null; };
                doc.PrintPage += (s, e) =>
                {
                    Graphics g = e.Graphics;
                    RectangleF box = e.MarginBounds;
                    pageNo++;

                    if (widths == null) widths = ColumnWidths(g, grid, cols, font, bold, box.Width);

                    float y = box.Top;
                    g.DrawString(title, big, Brushes.Black, box.Left, y);
                    y += big.GetHeight(g) + 2;
                    g.DrawString("BakBak  -  printed " + DateTime.Now.ToString("MMM dd, yyyy hh:mm tt") + "  by " + Session.DisplayName,
                        font, Brushes.DimGray, box.Left, y);
                    y += font.GetHeight(g) + 10;

                    float rowH = font.GetHeight(g) + 6;
                    var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                    // header
                    float x = box.Left;
                    g.FillRectangle(Brushes.LightGray, box.Left, y, box.Width, rowH);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        g.DrawString(cols[c].HeaderText, bold, Brushes.Black,
                            new RectangleF(x + 3, y + 3, widths[c] - 6, rowH), fmt);
                        x += widths[c];
                    }
                    y += rowH;

                    float bottom = box.Bottom - font.GetHeight(g) - 6;   // leave room for the page number
                    while (nextRow < grid.Rows.Count && y + rowH <= bottom)
                    {
                        DataGridViewRow r = grid.Rows[nextRow];
                        x = box.Left;
                        for (int c = 0; c < cols.Length; c++)
                        {
                            string text = Convert.ToString(r.Cells[cols[c].Index].Value);
                            g.DrawString(text, font, Brushes.Black, new RectangleF(x + 3, y + 3, widths[c] - 6, rowH), fmt);
                            x += widths[c];
                        }
                        g.DrawLine(Pens.Gainsboro, box.Left, y + rowH, box.Right, y + rowH);
                        y += rowH;
                        nextRow++;
                    }

                    g.DrawString("Page " + pageNo, font, Brushes.DimGray, box.Right - 50, box.Bottom - font.GetHeight(g));
                    e.HasMorePages = nextRow < grid.Rows.Count;
                };

                using (var preview = new PrintPreviewDialog())
                {
                    preview.Document = doc;
                    preview.Width = 1000;
                    preview.Height = 700;
                    preview.StartPosition = FormStartPosition.CenterParent;
                    preview.ShowDialog(owner);
                }
            }
            catch (Exception ex)
            {
                Ui.Warn("Could not print the report.\r\n\r\n" + ex.Message);
            }
        }

        private static float[] ColumnWidths(Graphics g, DataGridView grid, DataGridViewColumn[] cols,
                                            Font font, Font bold, float total)
        {
            var w = new float[cols.Length];
            int sample = Math.Min(grid.Rows.Count, 300);
            for (int c = 0; c < cols.Length; c++)
            {
                float max = g.MeasureString(cols[c].HeaderText, bold).Width;
                for (int r = 0; r < sample; r++)
                {
                    string t = Convert.ToString(grid.Rows[r].Cells[cols[c].Index].Value);
                    max = Math.Max(max, g.MeasureString(t, font).Width);
                }
                w[c] = Math.Min(Math.Max(max + 12, 50f), 320f);
            }

            float sum = w.Sum();
            float scale = total / sum;          // stretch or shrink to the page width
            for (int c = 0; c < w.Length; c++) w[c] *= scale;
            return w;
        }
    }
}
