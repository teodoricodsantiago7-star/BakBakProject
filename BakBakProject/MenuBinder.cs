using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BakBakProject
{
    internal static class MenuMap
    {
        public static readonly Dictionary<string, string> Codes = Build();

        private static string Code(int n)
        {
            return "PRD-" + n.ToString("000");
        }

        private static Dictionary<string, string> Build()
        {
            var map = new Dictionary<string, string>();

            string[] rice = { "Original", "SoyGarlic", "BakbakSpec", "SmokeyBBQ", "JackDaniels",
                              "GarlicParmesan", "Yangnyeom", "SaltedEgg", "WhiteCheddar" };
            for (int i = 0; i < rice.Length; i++)
            {
                map[rice[i] + "RiceMeal2pcs"] = Code(1 + 2 * i);
                map[rice[i] + "RiceMeal3pcs"] = Code(2 + 2 * i);
            }

            map["OriginalKpopBowls"] = Code(19);
            map["BakbakSpecKpopBowls"] = Code(20);
            map["SoyGarlicKpopBowls"] = Code(21);

            string[] chicken = { "Original", "BakbakSpec", "SoyGarlic", "SmokeyBBQ", "JackDaniels",
                                 "WhiteCheddar", "GarlicParmesan", "Yangnyeom", "SaltedEgg" };
            for (int i = 0; i < chicken.Length; i++)
            {
                map[chicken[i] + "Chicken6pcs"] = Code(22 + 2 * i);
                map[chicken[i] + "Chicken12pcs"] = Code(23 + 2 * i);
            }

            string[] others =
            {
                "SamyangCarbonara", "SamyangCarbonaraWithChicken",
                "BBuringkle", "SourCheese", "OriginalCheeseBalls",
                "Sotteok", "SpicyTteokbokki",
                "PlainFries", "TruffleFries", "NoriNoriFries", "SourCheeseFries", "BBCOverloadFries",
                "BottledWater", "LiptonSoda", "Sprite", "Coke", "RitenLite", "Coke15L",
                "JinroSoju", "Yakult",
                "RanchSmall", "RanchLarge", "CheeseSmall", "CheeseLarge",
                "KoreanMayoSmall", "KoreanMayoLarge",
                "PlainRice", "KimchiFriedRice", "RadishPickle", "AddSauce", "Kimchi", "KimchiTub"
            };
            for (int i = 0; i < others.Length; i++)
                map[others[i]] = Code(40 + i);

            return map;
        }

        public static readonly HashSet<string> NoCard = new HashSet<string> { "KimchiTub" };

        public static HashSet<string> CardCodes()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in Codes)
                if (!NoCard.Contains(kv.Key)) set.Add(kv.Value);
            return set;
        }

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "SourCheeseCheeseBalls", "SourCheese" },
            { "BBQOverloadFries", "BBCOverloadFries" },
            { "Coke1Point5Liters", "Coke15L" },
            { "CheeseDipsLarge", "CheeseLarge" },
            { "CheeseDipsSmall", "CheeseSmall" },
        };

        public static string KeyFor(string controlName)
        {
            string key;
            if (controlName.StartsWith("lblPrice")) key = controlName.Substring(8);
            else if (controlName.StartsWith("lbPricel")) key = controlName.Substring(8);
            else if (controlName.StartsWith("btnPlusPrice")) key = controlName.Substring(12);
            else if (controlName.StartsWith("btnPlus")) key = controlName.Substring(7);
            else return null;

            key = key.Replace("JaclDaniels", "JackDaniels").Replace("BakbakSpecial", "BakbakSpec")
                     .Replace("OriginaChicken", "OriginalChicken");
            if (key.StartsWith("Smokey") && !key.StartsWith("SmokeyBBQ")) key = "SmokeyBBQ" + key.Substring(6);

            string alias;
            if (Aliases.TryGetValue(key, out alias)) key = alias;
            return key.Length == 0 ? null : key;
        }

        public static string Normalize(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in text ?? "")
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
    }

    internal sealed class MenuItemState
    {
        public int ProductId;
        public string Display;
        public decimal Price;
        public int Stock;
        public int MinStock;
        public string Status;
        public readonly List<Control> Labels = new List<Control>();
        public readonly List<Control> Buttons = new List<Control>();
    }

    internal static class MenuBinder
    {
        public static Action Bind(Form form, bool adminMode)
        {
            var labels = new Dictionary<string, List<Control>>();
            var buttons = new Dictionary<string, List<Control>>();
            Collect(form, labels, buttons);

            var states = new Dictionary<string, MenuItemState>();
            var resolver = new Resolver(Repo.MenuProducts());

            var keys = new HashSet<string>(labels.Keys);
            keys.UnionWith(buttons.Keys);

            foreach (string key in keys)
            {
                List<Control> lbls, btns;
                labels.TryGetValue(key, out lbls);
                buttons.TryGetValue(key, out btns);

                var state = new MenuItemState();
                if (lbls != null) state.Labels.AddRange(lbls);
                if (btns != null) state.Buttons.AddRange(btns);
                states[key] = state;

                DataRow row = resolver.Find(key);
                if (row == null)
                {
                    state.ProductId = 0;
                    state.Display = key;
                    state.Status = "Missing";
                }
                else
                {
                    Apply(state, row);
                }

                ShowState(state, adminMode);

                MenuItemState captured = state;
                EventHandler handler;
                if (adminMode)
                    handler = (s, e) => ChangePrice(form, captured);
                else
                    handler = (s, e) => AddToCart(captured);

                foreach (Control c in state.Labels) { c.Cursor = Cursors.Hand; c.Click += handler; }
                foreach (Control c in state.Buttons) { c.Cursor = Cursors.Hand; c.Click += handler; }
            }

            return () =>
            {
                var fresh = new Resolver(Repo.MenuProducts());
                foreach (KeyValuePair<string, MenuItemState> kv in states)
                {
                    DataRow row = fresh.Find(kv.Key);
                    if (row != null)
                    {
                        Apply(kv.Value, row);
                        ShowState(kv.Value, adminMode);
                    }
                }
            };
        }

        private sealed class Resolver
        {
            private readonly Dictionary<string, DataRow> _byCode = new Dictionary<string, DataRow>(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, DataRow> _byName = new Dictionary<string, DataRow>();

            public Resolver(DataTable products)
            {
                foreach (DataRow r in products.Rows)
                {
                    _byCode[Convert.ToString(r["ProductCode"])] = r;
                    string name = MenuMap.Normalize(Convert.ToString(r["Name"]));
                    string full = MenuMap.Normalize(Ui.ProductName(r["Name"], r["SizeOrVariant"]));
                    if (name.Length > 0 && !_byName.ContainsKey(name)) _byName[name] = r;
                    if (full.Length > 0 && !_byName.ContainsKey(full)) _byName[full] = r;
                }
            }

            public DataRow Find(string key)
            {
                DataRow row;
                string code;
                if (MenuMap.Codes.TryGetValue(key, out code) && _byCode.TryGetValue(code, out row)) return row;
                if (_byName.TryGetValue(MenuMap.Normalize(key), out row)) return row;
                return null;
            }
        }

        private static void Apply(MenuItemState state, DataRow row)
        {
            state.ProductId = Convert.ToInt32(row["ProductID"]);
            state.Price = Convert.ToDecimal(row["UnitPrice"]);
            state.Stock = Convert.ToInt32(row["CurrentStock"]);
            state.MinStock = Convert.ToInt32(row["MinimumStockThreshold"]);
            state.Status = Convert.ToString(row["Status"]);

            string display = Ui.ProductName(row["Name"], row["SizeOrVariant"]);
            string cat = Convert.ToString(row["CategoryCode"]);
            if (cat == "CAT-RICE" || cat == "CAT-KPOP" || cat == "CAT-CHK")
                display += " - " + Convert.ToString(row["CategoryName"]);
            state.Display = display;
        }

        private static void ShowState(MenuItemState state, bool adminMode)
        {
            string text;
            bool canOrder = state.ProductId != 0 && state.Status == "Available" && state.Stock > 0;

            if (state.ProductId == 0) text = "N/A";
            else if (adminMode || canOrder) text = Ui.PriceTag(state.Price);
            else text = state.Status == "Discontinued" ? "Unavailable" : "Sold out";

            foreach (Control c in state.Labels)
            {
                c.Text = text;
                ShowStock(c, state);
            }

            bool enabled = adminMode ? state.ProductId != 0 : canOrder;
            foreach (Control c in state.Buttons) c.Enabled = enabled;
        }

        private static readonly ToolTip StockTip = new ToolTip();

        private static void ShowStock(Control priceLabel, MenuItemState state)
        {
            string text; Color color;
            if (state.ProductId == 0) { text = "not in Products"; color = Color.Gray; }
            else if (state.Stock <= 0 || state.Status == "Out of Stock") { text = "0 in stock"; color = Color.Firebrick; }
            else
            {
                text = state.Stock + " in stock" + (state.Status == "Discontinued" ? " (off)" : "");
                color = state.Status == "Discontinued" ? Color.Gray : (state.Stock <= state.MinStock ? Color.DarkOrange : Color.SeaGreen);
            }

            StockTip.SetToolTip(priceLabel, text);

            Label stock = priceLabel.Tag as Label;
            if (stock == null && priceLabel.Tag == null && priceLabel.Parent != null)
            {
                Font font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                Size want = TextRenderer.MeasureText("9999 in stock (off)", font);
                Control parent = priceLabel.Parent;
                int lowest = priceLabel.Bottom;
                int reach = priceLabel.Left + want.Width;
                foreach (Control sib in parent.Controls)
                    if (sib != priceLabel && sib.Visible && !(sib is Label) &&
                        sib.Right > priceLabel.Left && sib.Left < reach &&
                        sib.Top < priceLabel.Bottom && sib.Bottom > priceLabel.Top)
                        lowest = Math.Max(lowest, sib.Bottom);

                bool below = parent.ClientSize.Height - lowest >= want.Height - 2;
                Rectangle spot;
                ContentAlignment align;
                if (below)
                {
                    int x = Math.Max(0, Math.Min(priceLabel.Left, parent.ClientSize.Width - want.Width - 2));
                    spot = new Rectangle(x, lowest, want.Width, want.Height);
                    align = ContentAlignment.MiddleLeft;
                }
                else
                {
                    spot = new Rectangle(Math.Max(0, priceLabel.Left - want.Width - 10), priceLabel.Top, want.Width, priceLabel.Height);
                    align = ContentAlignment.MiddleRight;
                }
                {
                    stock = new Label();
                    stock.AutoSize = false;
                    stock.BackColor = Color.Transparent;
                    stock.Font = font;
                    stock.AutoEllipsis = true;
                    stock.Bounds = spot;
                    stock.TextAlign = align;
                    parent.Controls.Add(stock);
                    stock.BringToFront();
                    priceLabel.Tag = stock;
                }
            }

            if (stock != null) { stock.Text = text; stock.ForeColor = color; }
        }

        private static void ChangePrice(Form form, MenuItemState state)
        {
            if (state.ProductId == 0)
            {
                Ui.Warn("This item is not in the Products table yet. Add it under Products first.");
                return;
            }

            try
            {
                decimal? chosen = Dialogs.Price(form, state.Display, state.Price);
                if (!chosen.HasValue || chosen.Value == state.Price) return;

                Repo.UpdatePrice(state.ProductId, chosen.Value);
                state.Price = chosen.Value;
                ShowState(state, true);
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not update the price.", ex);
            }
        }

        private static void AddToCart(MenuItemState state)
        {
            string message;
            if (!Cart.TryAdd(state.ProductId, state.Display, state.Price, state.Stock, out message))
                Ui.Warn(message);
        }

        private static void Collect(Control parent,
            Dictionary<string, List<Control>> labels, Dictionary<string, List<Control>> buttons)
        {
            foreach (Control c in parent.Controls)
            {
                string key = MenuMap.KeyFor(c.Name ?? "");
                if (key != null)
                {
                    bool isLabel = c.Name.StartsWith("lblPrice") || c.Name.StartsWith("lbPricel");
                    Dictionary<string, List<Control>> target = isLabel ? labels : buttons;
                    List<Control> list;
                    if (!target.TryGetValue(key, out list))
                    {
                        list = new List<Control>();
                        target[key] = list;
                    }
                    list.Add(c);
                }
                if (c.HasChildren) Collect(c, labels, buttons);
            }
        }
    }
}
