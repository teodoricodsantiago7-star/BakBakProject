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
    public partial class AdminReports : Form
    {
        private static readonly string[] ReportTypes =
        {
            "List of Products", "Low Stock", "Expiring Soon (30 days)", "Sales by Day", "Sales by Product", "Stock Movements", "Activity Log",
            "Sales by Cashier", "Day Closings", "Wastage", "Reorder List", "Out of Stock"
        };

        private static readonly string[] TabTitles =
        {
            "Products", "Low Stock", "Out of Stock", "Expiring", "Reorder", "Sales by Day", "Sales by Product", "Sales by Cashier",
            "Stock Movements", "Wastage", "Day Closings", "Activity Log"
        };
        private static readonly int[] TabKinds = { 0, 1, 11, 2, 10, 3, 4, 7, 5, 9, 8, 6 };

        private TabControl _tabs;
        private Panel _insight;
        private DataChart _chart;
        private KpiStrip _kpis;
        private Label _hint;

        private int Kind
        {
            get { return (_tabs != null && _tabs.SelectedIndex >= 0) ? TabKinds[_tabs.SelectedIndex] : 0; }
        }

        private DateTimePicker _from, _to;
        private ComboBox _period;
        private bool _syncing;

        private readonly List<int?> _categoryIds = new List<int?>();
        private readonly List<int?> _supplierIds = new List<int?>();

        public static int StartWith = 0;

        private bool _loading;

        public AdminReports()
        {
            InitializeComponent();
            Nav.WireAdmin(this);

            Ui.PrepareGrid(dgvReports);
            BuildToolbar();

            BuildTabs();

            cmbCategories.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbSupplier.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbCategories.SelectedIndexChanged += (s, e) => AutoGenerate();
            cmbSupplier.SelectedIndexChanged += (s, e) => AutoGenerate();

            Load += (s, e) =>
            {
                LoadFilters();
                Generate();
            };
        }

        private void BuildTabs()
        {
            cmbReportType.Visible = false;
            label2.Visible = false;
            foreach (Control c in new Control[] { label3, cmbCategories }) c.Left -= 340;
            foreach (Control c in new Control[] { label4, cmbSupplier }) c.Left -= 340;

            _hint = new Label();
            _hint.AutoSize = false;
            _hint.BackColor = Color.Transparent;
            _hint.ForeColor = label3.ForeColor;
            _hint.Font = new Font("Segoe UI", 9.5F, FontStyle.Italic);
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.Location = new Point(cmbSupplier.Right + 24, label4.Top);
            _hint.Size = new Size(Math.Max(120, cmbSupplier.Parent.Width - _hint.Left - 8), cmbSupplier.Bottom - label4.Top);
            cmbSupplier.Parent.Controls.Add(_hint);

            Control host = dgvReports.Parent;
            _tabs = new TabControl();
            _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _tabs.SizeMode = TabSizeMode.Fixed;
            _tabs.ItemSize = new Size(Math.Max(100, (host.Width - 30) / TabTitles.Length), 30);
            _tabs.Padding = new Point(6, 4);
            _tabs.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            _tabs.Location = new Point(dgvReports.Left, 46);
            _tabs.Size = new Size(host.Width - dgvReports.Left * 2, 34);
            _tabs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            foreach (string t in TabTitles) _tabs.TabPages.Add(new TabPage(t));
            _tabs.DrawItem += (s, e) =>
            {
                bool on = e.Index == _tabs.SelectedIndex;
                Rectangle r = _tabs.GetTabRect(e.Index);
                using (var back = new SolidBrush(on ? Color.FromArgb(255, 255, 128) : Color.White))
                    e.Graphics.FillRectangle(back, r);
                e.Graphics.DrawRectangle(Pens.Black, r.X, r.Y, r.Width - 1, r.Height - 1);
                TextRenderer.DrawText(e.Graphics, TabTitles[e.Index], _tabs.Font, r, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };
            _tabs.SelectedIndexChanged += (s, e) => { UpdateFilterState(); AutoGenerate(); };

            const int insightH = 232;
            _insight = new Panel();
            _insight.BackColor = Color.Transparent;
            _insight.SetBounds(dgvReports.Left, 88, host.Width - dgvReports.Left * 2, insightH);
            _insight.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _chart = new DataChart();
            _kpis = new KpiStrip();
            _insight.Controls.Add(_chart);
            _insight.Controls.Add(_kpis);
            Action layoutInsight = () =>
            {
                int chartW = (int)(_insight.Width * 0.62);
                _chart.SetBounds(0, 0, chartW, _insight.Height);
                _kpis.SetBounds(chartW + 12, 0, _insight.Width - chartW - 12, _insight.Height);
            };
            _insight.Resize += (s, e) => layoutInsight();
            layoutInsight();
            host.Controls.Add(_insight);

            int gridTop = 88 + insightH + 10;
            dgvReports.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvReports.SetBounds(0, gridTop, 0, Math.Max(150, host.Height - gridTop - 14), BoundsSpecified.Y | BoundsSpecified.Height);
            host.Controls.Add(_tabs);
            _tabs.BringToFront();
        }

        private void AutoGenerate()
        {
            if (!_loading) Generate();
        }

        private void BuildToolbar()
        {
            int left = cmbSupplier.Parent.Right + 14;
            var bar = new Panel();
            bar.BackColor = Color.Transparent;
            bar.Location = new Point(left, cmbSupplier.Parent.Top);
            bar.Size = new Size(ClientSize.Width - left - 12, cmbSupplier.Parent.Height);
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(bar);
            bar.BringToFront();

            Func<string, int, int, Label> label = (text, x, y) =>
            {
                var l = new Label();
                l.Text = text;
                l.AutoSize = true;
                l.BackColor = Color.Transparent;
                l.Font = new Font("Segoe UI", 10F);
                l.Location = new Point(x, y + 4);
                bar.Controls.Add(l);
                return l;
            };
            Func<int, int, DateTimePicker> picker = (x, y) =>
            {
                var d = new DateTimePicker();
                d.Format = DateTimePickerFormat.Short;
                d.ShowCheckBox = true;
                d.Checked = false;
                d.Width = 120;
                d.Location = new Point(x, y);
                bar.Controls.Add(d);
                return d;
            };
            Func<string, int, int, Action, Button> button = (text, x, w, click) =>
            {
                var b = new Button();
                b.Text = text;
                b.Size = new Size(w, 30);
                b.Location = new Point(x, 40);
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = Color.FromArgb(255, 255, 128);
                b.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
                b.Cursor = Cursors.Hand;
                b.Click += (s, e) => click();
                bar.Controls.Add(b);
                return b;
            };

            label("Period", 0, 4);
            _period = new ComboBox();
            _period.DropDownStyle = ComboBoxStyle.DropDownList;
            _period.Width = 130;
            _period.Location = new Point(56, 4);
            _period.Items.AddRange(new object[] { "All dates", "Today", "Last 7 days", "Last 30 days", "This month", "Custom" });
            _period.SelectedIndex = 0;
            bar.Controls.Add(_period);

            label("From", 200, 4);
            _from = picker(240, 4);
            label("To", 372, 4);
            _to = picker(398, 4);

            _period.SelectedIndexChanged += (s, e) => ApplyPeriod();
            _from.ValueChanged += (s, e) => DatesEdited();
            _to.ValueChanged += (s, e) => DatesEdited();

            button("Generate", 0, 110, Generate);
            button("Print / PDF", 120, 120, () =>
            {
                ReportPrinter.Print(this, ReportTypes[Kind], dgvReports);
            });
            button("Export CSV", 250, 120, ExportCsv);
        }

        private void ApplyPeriod()
        {
            string choice = Convert.ToString(_period.SelectedItem);
            if (choice == "Custom") return;

            DateTime today = DateTime.Today;
            DateTime? from = null, to = null;
            if (choice == "Today") { from = today; to = today; }
            else if (choice == "Last 7 days") { from = today.AddDays(-6); to = today; }
            else if (choice == "Last 30 days") { from = today.AddDays(-29); to = today; }
            else if (choice == "This month") { from = new DateTime(today.Year, today.Month, 1); to = today; }

            _syncing = true;
            try
            {
                SetPicker(_from, from);
                SetPicker(_to, to);
            }
            finally
            {
                _syncing = false;
            }
            AutoGenerate();
        }

        private static void SetPicker(DateTimePicker picker, DateTime? value)
        {
            if (value.HasValue) { picker.Value = value.Value; picker.Checked = true; }
            else picker.Checked = false;
        }

        private void DatesEdited()
        {
            if (_syncing) return;
            _syncing = true;
            try
            {
                _period.SelectedItem = "Custom";
            }
            finally
            {
                _syncing = false;
            }
            AutoGenerate();
        }

        private void LoadFilters()
        {
            try
            {
                _loading = true;
                int start = Array.IndexOf(TabKinds, StartWith);
                _tabs.SelectedIndex = start >= 0 ? start : 0;
                StartWith = 0;

                FillFilter(cmbCategories, _categoryIds, Repo.Categories(""), "CategoryID", "CategoryName");
                FillFilter(cmbSupplier, _supplierIds, Repo.Suppliers(""), "SupplierID", "Name");
                UpdateFilterState();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load the report filters.", ex);
            }
            finally
            {
                _loading = false;
            }
        }

        private static void FillFilter(ComboBox box, List<int?> ids, DataTable table, string idColumn, string nameColumn)
        {
            box.Items.Clear();
            ids.Clear();
            box.Items.Add("All");
            ids.Add(null);
            foreach (DataRow r in table.Rows)
            {
                box.Items.Add(Convert.ToString(r[nameColumn]));
                ids.Add(Convert.ToInt32(r[idColumn]));
            }
            box.SelectedIndex = 0;
        }

        private void UpdateFilterState()
        {
            int kind = Kind;
            bool products = kind == 0 || kind == 1 || kind == 11 || kind == 2 || kind == 4 || kind == 5 || kind == 9 || kind == 10;
            cmbCategories.Enabled = products;
            cmbSupplier.Enabled = products;

            bool dated = kind == 3 || kind == 4 || kind == 5 || kind == 6 || kind == 7 || kind == 8 || kind == 9;
            if (_from != null) { _from.Enabled = dated; _to.Enabled = dated; _period.Enabled = dated; }

            if (_hint != null)
            {
                var used = new List<string>();
                if (products) used.Add("Category");
                if (products) used.Add("Supplier");
                if (dated) used.Add("dates");
                _hint.Text = used.Count == 0 ? "No filters apply to this report."
                    : "Filters used here: " + string.Join(", ", used) + ".";
            }
        }

        private static int? PickedId(ComboBox box, List<int?> ids)
        {
            int i = box.SelectedIndex;
            return (i >= 0 && i < ids.Count) ? ids[i] : null;
        }

        private void Generate()
        {
            try
            {
                int? cat = PickedId(cmbCategories, _categoryIds);
                int? sup = PickedId(cmbSupplier, _supplierIds);

                DateTime? from = _from.Enabled && _from.Checked ? (DateTime?)_from.Value.Date : null;
                DateTime? to = _to.Enabled && _to.Checked ? (DateTime?)_to.Value.Date : null;
                if (from.HasValue && to.HasValue && from.Value > to.Value)
                {
                    Ui.Warn("The From date is after the To date.");
                    return;
                }
                int? user = null;

                DataTable table;
                switch (Kind)
                {
                    case 1: table = Repo.ReportLowStock(cat, sup); break;
                    case 2: table = Repo.ReportExpiring(cat, sup); break;
                    case 3: table = Repo.ReportSalesByDay(from, to, user); break;
                    case 4: table = Repo.ReportSalesByProduct(cat, sup, from, to, user); break;
                    case 5: table = Repo.ReportStockLog(cat, sup, from, to); break;
                    case 6: table = Repo.ReportActivity(from, to); break;
                    case 7: table = Repo.ReportSalesByCashier(from, to); break;
                    case 8: table = Repo.ReportDayClose(from, to); break;
                    case 9: table = Repo.ReportWastage(cat, sup, from, to); break;
                    case 10: table = Repo.ReportReorder(cat, sup); break;
                    case 11: table = Repo.ReportOutOfStock(cat, sup); break;
                    default: table = Repo.ReportProducts(cat, sup); break;
                }

                ShowTable(table);
                UpdateInsight(table);

                string name = ReportTypes[Kind];
                string range = "";
                if (from.HasValue || to.HasValue)
                    range = "  [" + (from.HasValue ? from.Value.ToString("MMM dd, yyyy") : "start") + " to " +
                            (to.HasValue ? to.Value.ToString("MMM dd, yyyy") : "today") + "]";
                string total = "";
                if (table.Columns.Contains("Revenue") && table.Rows.Count > 0)
                    total = "  -  Total revenue " + Ui.Peso(table.Rows.Cast<DataRow>()
                        .Sum(r => r["Revenue"] == DBNull.Value ? 0m : Convert.ToDecimal(r["Revenue"])));
                label10.Text = name + range + "  (" + table.Rows.Count + " row" + (table.Rows.Count == 1 ? "" : "s") + ")" + total;
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not generate the report.", ex);
            }
        }

        private void UpdateInsight(DataTable table)
        {
            try
            {
                Insight ins = ReportInsights.Build(Kind, table);
                _chart.Spec = ins.Chart;
                _kpis.Items = ins.Kpis;
            }
            catch (Exception)
            {
                _chart.Spec = new ChartSpec { Title = "", Empty = "The chart could not be drawn for this report." };
                _kpis.Items = null;
            }
        }

        private void ShowTable(DataTable table)
        {
            DataGridView g = dgvReports;
            g.Rows.Clear();
            g.Columns.Clear();
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            foreach (DataColumn c in table.Columns)
            {
                var col = new DataGridViewTextBoxColumn();
                col.HeaderText = c.ColumnName;
                col.Name = "col" + c.Ordinal;
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                g.Columns.Add(col);
            }

            foreach (DataRow row in table.Rows)
            {
                var cells = new object[table.Columns.Count];
                for (int i = 0; i < cells.Length; i++)
                    cells[i] = Format(table.Columns[i].ColumnName, row[i]);
                g.Rows.Add(cells);
            }
        }

        private static string Format(string column, object value)
        {
            if (value == null || value == DBNull.Value) return "";
            if (value is DateTime)
                return ((DateTime)value).ToString(column == "When" ? "MMM dd, yyyy hh:mm tt" : "MMM dd, yyyy");
            if (value is decimal && (column == "Unit Price" || column == "Revenue" || column == "Discounts" ||
                                     column == "Refunded" || column == "Value" || column == "Opening Float" ||
                                     column == "Cash Sales" || column == "Expected" || column == "Counted" ||
                                     column == "Over / Short"))
                return Ui.Peso((decimal)value);
            return Convert.ToString(value);
        }

        private void ExportCsv()
        {
            if (dgvReports.Rows.Count == 0)
            {
                Ui.Info("There is nothing to export. Generate a report first.");
                return;
            }

            try
            {
                using (var dialog = new SaveFileDialog())
                {
                    dialog.Filter = "CSV file (*.csv)|*.csv";
                    dialog.FileName = "report-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".csv";
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;

                    var sb = new StringBuilder();
                    sb.AppendLine(string.Join(",", dgvReports.Columns.Cast<DataGridViewColumn>()
                        .Select(c => Csv(c.HeaderText))));
                    foreach (DataGridViewRow row in dgvReports.Rows)
                        sb.AppendLine(string.Join(",", row.Cells.Cast<DataGridViewCell>()
                            .Select(c => Csv(Convert.ToString(c.Value)))));

                    File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
                    Ui.Info("Report saved to:\r\n" + dialog.FileName);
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
            return text.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0
                ? "\"" + text.Replace("\"", "\"\"") + "\""
                : text;
        }
    }
}
