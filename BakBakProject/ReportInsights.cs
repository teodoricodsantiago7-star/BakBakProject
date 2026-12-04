using System.Data;

namespace BakBakProject
{
    internal sealed class Insight
    {
        public ChartSpec Chart = new ChartSpec();
        public List<KeyValuePair<string, string>> Kpis = new List<KeyValuePair<string, string>>();
        public void Add(string caption, string value) { Kpis.Add(new KeyValuePair<string, string>(caption, value)); }
    }

    internal static class ReportInsights
    {
        private static double D(DataRow r, string col)
        {
            return r[col] == DBNull.Value ? 0 : Convert.ToDouble(r[col]);
        }

        private static string S(DataRow r, string col)
        {
            return r[col] == DBNull.Value ? "" : Convert.ToString(r[col]);
        }

        private static string Money(double v) { return Ui.Peso((decimal)v); }
        private static string Count(double v) { return v.ToString("N0"); }

        private static List<ChartPoint> Top(IEnumerable<ChartPoint> pts, int n)
        {
            return pts.OrderByDescending(p => p.Value).Take(n).ToList();
        }

        private static List<ChartPoint> Group(IEnumerable<DataRow> rows, Func<DataRow, string> key, Func<DataRow, double> value)
        {
            return rows.GroupBy(key).Select(g => new ChartPoint { Label = g.Key.Length == 0 ? "(none)" : g.Key, Value = g.Sum(value) }).ToList();
        }

        public static Insight Build(int kind, DataTable t)
        {
            var ins = new Insight();
            List<DataRow> rows = t.Rows.Cast<DataRow>().ToList();
            ChartSpec c = ins.Chart;

            switch (kind)
            {
                case 0:
                {
                    c.Title = "Products by status"; c.Kind = ChartKind.Donut;
                    c.Points = Group(rows, r => S(r, "Status"), r => 1);
                    foreach (ChartPoint p in c.Points)
                        p.Color = p.Label == "Available" ? Color.SeaGreen : p.Label == "Out of Stock" ? Color.Firebrick : Color.Gray;
                    ins.Add("Products", Count(rows.Count));
                    ins.Add("Units in stock", Count(rows.Sum(r => D(r, "Stock"))));
                    ins.Add("Stock value (at menu price)", Money(rows.Sum(r => D(r, "Stock") * D(r, "Unit Price"))));
                    ins.Add("Low or out of stock", Count(rows.Count(r => S(r, "Status") != "Discontinued" && D(r, "Stock") <= D(r, "Min Stock"))));
                    break;
                }
                case 1:
                {
                    c.Title = "Lowest stock (units left)"; c.Kind = ChartKind.HBars;
                    c.Points = rows.OrderBy(r => D(r, "Stock")).Take(10)
                        .Select(r => new ChartPoint { Label = S(r, "Product"), Value = D(r, "Stock"), Color = Color.Firebrick }).ToList();
                    ins.Add("Items running low", Count(rows.Count));
                    ins.Add("Units short of minimum", Count(rows.Sum(r => Math.Max(0, D(r, "Min Stock") - D(r, "Stock")))));
                    ins.Add("Lowest", rows.Count == 0 ? "-" : S(rows.OrderBy(r => D(r, "Stock")).First(), "Product"));
                    break;
                }
                case 11:
                {
                    c.Title = "Out of stock by category"; c.Kind = ChartKind.HBars;
                    c.Points = Group(rows, r => S(r, "Category"), r => 1);
                    foreach (ChartPoint p in c.Points) p.Color = Color.Firebrick;
                    ins.Add("Items out of stock", Count(rows.Count));
                    ins.Add("Categories affected", Count(rows.Select(r => S(r, "Category")).Distinct().Count()));
                    ins.Add("Suppliers to call", Count(rows.Select(r => S(r, "Supplier")).Distinct().Count()));
                    break;
                }
                case 2:
                {
                    c.Title = "Days until expiry (soonest first)"; c.Kind = ChartKind.HBars;
                    Func<DataRow, double> days = r => Math.Max(0, (Convert.ToDateTime(r["Expires"]).Date - DateTime.Today).TotalDays);
                    c.Points = rows.Where(r => r["Expires"] != DBNull.Value).OrderBy(days).Take(10)
                        .Select(r => new ChartPoint { Label = S(r, "Product"), Value = days(r),
                            Color = days(r) <= StoreInfo.ExpiryWarnDays ? Color.Firebrick : Color.FromArgb(255, 193, 7) }).ToList();
                    c.Fmt = v => v.ToString("0") + " d";
                    ins.Add("Expiring within 30 days", Count(rows.Count));
                    ins.Add("Within " + StoreInfo.ExpiryWarnDays + " days", Count(rows.Count(r => r["Expires"] != DBNull.Value && days(r) <= StoreInfo.ExpiryWarnDays)));
                    ins.Add("Units affected", Count(rows.Sum(r => D(r, "Stock"))));
                    break;
                }
                case 3:
                {
                    c.Title = "Revenue per day"; c.Kind = ChartKind.Line; c.Fmt = Money;
                    c.Points = rows.OrderBy(r => Convert.ToDateTime(r["Date"]))
                        .Select(r => new ChartPoint { Label = Convert.ToDateTime(r["Date"]).ToString("MMM dd"), Value = D(r, "Revenue") }).ToList();
                    double revenue = rows.Sum(r => D(r, "Revenue")), orders = rows.Sum(r => D(r, "Orders"));
                    ins.Add("Total revenue", Money(revenue));
                    ins.Add("Orders", Count(orders));
                    ins.Add("Average order", orders > 0 ? Money(revenue / orders) : "-");
                    if (rows.Count > 0)
                    {
                        DataRow best = rows.OrderByDescending(r => D(r, "Revenue")).First();
                        ins.Add("Best day", Convert.ToDateTime(best["Date"]).ToString("MMM dd") + "  " + Money(D(best, "Revenue")));
                    }
                    else ins.Add("Best day", "-");
                    break;
                }
                case 4:
                {
                    c.Title = "Top products by revenue"; c.Kind = ChartKind.HBars; c.Fmt = Money;
                    c.Points = Top(rows.Select(r => new ChartPoint { Label = S(r, "Product"), Value = D(r, "Revenue") }), 10);
                    ins.Add("Revenue", Money(rows.Sum(r => D(r, "Revenue"))));
                    ins.Add("Units sold", Count(rows.Sum(r => D(r, "Units Sold"))));
                    ins.Add("Products sold", Count(rows.Count));
                    ins.Add("Top seller", rows.Count == 0 ? "-" : S(rows.OrderByDescending(r => D(r, "Units Sold")).First(), "Product"));
                    break;
                }
                case 5:
                {
                    c.Title = "Units moved, by reason"; c.Kind = ChartKind.HBars;
                    c.Points = Top(Group(rows, r => ReasonGroup(S(r, "Reason")), r => Math.Abs(D(r, "Change"))), 8);
                    ins.Add("Movements", Count(rows.Count));
                    ins.Add("Units in", Count(rows.Where(r => D(r, "Change") > 0).Sum(r => D(r, "Change"))));
                    ins.Add("Units out", Count(rows.Where(r => D(r, "Change") < 0).Sum(r => -D(r, "Change"))));
                    ins.Add("Net change", Count(rows.Sum(r => D(r, "Change"))));
                    break;
                }
                case 6:
                {
                    c.Title = "Activity by type"; c.Kind = ChartKind.HBars;
                    c.Points = Top(Group(rows, r => S(r, "Action"), r => 1), 10);
                    ins.Add("Entries", Count(rows.Count));
                    ins.Add("People active", Count(rows.Select(r => S(r, "User")).Distinct().Count()));
                    ins.Add("Most common", c.Points.Count == 0 ? "-" : c.Points[0].Label);
                    break;
                }
                case 7:
                {
                    c.Title = "Revenue by cashier"; c.Kind = ChartKind.HBars; c.Fmt = Money;
                    c.Points = Top(rows.Select(r => new ChartPoint { Label = S(r, "Cashier"), Value = D(r, "Revenue") }), 10);
                    ins.Add("Revenue", Money(rows.Sum(r => D(r, "Revenue"))));
                    ins.Add("Orders", Count(rows.Sum(r => D(r, "Orders"))));
                    ins.Add("Voided orders", Count(rows.Sum(r => D(r, "Voided"))));
                    ins.Add("Top cashier", rows.Count == 0 ? "-" : S(rows.OrderByDescending(r => D(r, "Revenue")).First(), "Cashier"));
                    break;
                }
                case 8:
                {
                    c.Title = "Cash over (+) / short (-) per closing"; c.Kind = ChartKind.Bars; c.Fmt = Money;
                    c.Points = rows.OrderBy(r => Convert.ToDateTime(r["When"]))
                        .Select(r => new ChartPoint { Label = Convert.ToDateTime(r["When"]).ToString("MMM dd"), Value = D(r, "Over / Short") }).ToList();
                    ins.Add("Closings", Count(rows.Count));
                    ins.Add("Total over / short", Money(rows.Sum(r => D(r, "Over / Short"))));
                    ins.Add("Closings short", Count(rows.Count(r => D(r, "Over / Short") < 0)));
                    ins.Add("Cash sales", Money(rows.Sum(r => D(r, "Cash Sales"))));
                    break;
                }
                case 9:
                {
                    c.Title = "Wastage by reason (units)"; c.Kind = ChartKind.Donut;
                    c.Points = Group(rows, r => WasteReason(S(r, "Reason")), r => D(r, "Qty"));
                    ins.Add("Records", Count(rows.Count));
                    ins.Add("Units wasted", Count(rows.Sum(r => D(r, "Qty"))));
                    ins.Add("Value lost", Money(rows.Sum(r => D(r, "Value"))));
                    ins.Add("Main reason", c.Points.Count == 0 ? "-" : c.Points.OrderByDescending(p => p.Value).First().Label);
                    break;
                }
                default:
                {
                    c.Title = "Suggested order quantity"; c.Kind = ChartKind.HBars;
                    c.Points = Top(rows.Select(r => new ChartPoint { Label = S(r, "Product"), Value = D(r, "Suggested Order") }), 10);
                    ins.Add("Items to reorder", Count(rows.Count));
                    ins.Add("Units to order", Count(rows.Sum(r => D(r, "Suggested Order"))));
                    ins.Add("Suppliers involved", Count(rows.Select(r => S(r, "Supplier")).Distinct().Count()));
                    break;
                }
            }

            c.Empty = "Nothing to chart for these filters.";
            return ins;
        }

        private static string ReasonGroup(string reason)
        {
            string s = reason ?? "";
            int i = s.IndexOf(':'); if (i > 0) s = s.Substring(0, i);
            i = s.IndexOf(" #"); if (i > 0) s = s.Substring(0, i);
            return s.Trim();
        }

        private static string WasteReason(string reason)
        {
            string s = reason ?? "";
            if (s.StartsWith("Wastage", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            s = s.TrimStart(':', ' ');
            int i = s.IndexOf(" - "); if (i > 0) s = s.Substring(0, i);
            s = s.Trim();
            return s.Length == 0 ? "Other" : s;
        }
    }
}
