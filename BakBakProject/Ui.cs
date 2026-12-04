using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace BakBakProject
{
    internal static class Ui
    {
        public static string Peso(decimal amount)
        {
            return "₱" + amount.ToString("N2");
        }

        public static string PriceTag(decimal amount)
        {
            return amount == Math.Floor(amount)
                ? "₱" + amount.ToString("N0")
                : "₱" + amount.ToString("N2");
        }

        public static string ProductName(object name, object variant)
        {
            string n = Convert.ToString(name);
            string v = (variant == null || variant == DBNull.Value) ? "" : Convert.ToString(variant).Trim();
            return v.Length == 0 ? n : n + " (" + v + ")";
        }

        public static void Info(string text)
        {
            MessageBox.Show(text, "BakBak", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Warn(string text)
        {
            MessageBox.Show(text, "BakBak", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public static bool Confirm(string text, string title = "Please confirm")
        {
            return MessageBox.Show(text, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question)
                   == DialogResult.Yes;
        }

        public static string DbMessage(Exception ex)
        {
            var sql = ex as SqlException;
            if (sql != null)
            {
                if (sql.Number == 2627 || sql.Number == 2601)
                    return "That code or username is already used. Please pick a different one.\r\n(It may belong to an archived item: see Settings > Archive.)";
                if (sql.Number == 547)
                    return "This record is still used by other data (for example products that were already sold), so it can't be removed.";
            }
            return ex.Message;
        }

        public static void ShowError(string what, Exception ex)
        {
            MessageBox.Show(what + Environment.NewLine + Environment.NewLine + DbMessage(ex),
                "Database error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static void PrepareGrid(DataGridView grid)
        {
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.ReadOnly = true;
            grid.MultiSelect = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        }

        public static void Fill(DataGridView grid, DataTable table,
                                Func<DataRow, object[]> toCells, string idColumn = null)
        {
            int scroll = grid.FirstDisplayedScrollingRowIndex;
            object selectedTag = grid.CurrentRow != null ? grid.CurrentRow.Tag : null;

            grid.Rows.Clear();
            foreach (DataRow row in table.Rows)
            {
                int index = grid.Rows.Add(toCells(row));
                if (idColumn != null) grid.Rows[index].Tag = row[idColumn];
            }

            try
            {
                if (selectedTag != null && grid.Rows.Count > 0)
                    foreach (DataGridViewRow r in grid.Rows)
                        if (r.Tag != null && r.Tag.Equals(selectedTag)) { r.Selected = true; break; }
                if (scroll > 0 && scroll < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = scroll;
            }
            catch (Exception) { }
        }

        public static int? SelectedId(DataGridView grid)
        {
            if (grid.CurrentRow == null || grid.CurrentRow.Tag == null) return null;
            return Convert.ToInt32(grid.CurrentRow.Tag);
        }

        public static void AddActionButtons(DataGridView grid, params (string Text, Action<int> Click)[] actions)
        {
            bool first = true;
            foreach ((string Text, Action<int> Click) a in actions)
            {
                var col = new DataGridViewButtonColumn();
                col.Name = "action_" + a.Text;
                col.HeaderText = first ? "Actions" : "";
                col.Text = a.Text;
                col.UseColumnTextForButtonValue = true;
                col.FlatStyle = FlatStyle.Flat;
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                col.Resizable = DataGridViewTriState.False;
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                col.Width = Math.Max(66, 26 + a.Text.Length * 8);
                col.DefaultCellStyle.BackColor = Color.FromArgb(255, 255, 128);
                col.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 255, 128);
                col.DefaultCellStyle.SelectionForeColor = Color.Black;
                col.DefaultCellStyle.ForeColor = (a.Text == "Archive" || a.Text == "Delete" || a.Text == "Void") ? Color.Firebrick : Color.Black;
                col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                grid.Columns.Add(col);
                first = false;
            }

            grid.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                DataGridViewColumn column = grid.Columns[e.ColumnIndex];
                if (!(column is DataGridViewButtonColumn) || !column.Name.StartsWith("action_")) return;

                DataGridViewRow row = grid.Rows[e.RowIndex];
                if (row.Tag == null) return;
                grid.ClearSelection();
                grid.CurrentCell = row.Cells[0];
                row.Selected = true;

                string text = column.Name.Substring("action_".Length);
                foreach ((string Text, Action<int> Click) a in actions)
                    if (a.Text == text) { a.Click(Convert.ToInt32(row.Tag)); break; }
            };
        }

        public static void OnClick(Action action, params Control[] controls)
        {
            foreach (Control c in controls)
            {
                c.Cursor = Cursors.Hand;
                c.Click += (s, e) => action();
            }
        }

        public static Bitmap EyeIcon(bool slashed)
        {
            var bmp = new Bitmap(24, 24);
            using (Graphics g = Graphics.FromImage(bmp))
            using (var pen = new Pen(Color.DimGray, 2f))
            using (var fill = new SolidBrush(Color.DimGray))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawEllipse(pen, 2, 6, 20, 12);
                g.FillEllipse(fill, 9, 9, 6, 6);
                if (slashed) g.DrawLine(pen, 4, 21, 20, 3);
            }
            return bmp;
        }

        public static void AddPasswordToggle(Guna2TextBox box)
        {
            Image eye = EyeIcon(false);
            Image eyeSlash = EyeIcon(true);

            box.IconRightSize = new Size(22, 22);
            box.IconRightCursor = Cursors.Hand;
            box.IconRight = box.UseSystemPasswordChar ? eye : eyeSlash;
            box.IconRightClick += (s, e) =>
            {
                bool show = box.UseSystemPasswordChar;
                box.UseSystemPasswordChar = !show;
                box.IconRight = show ? eyeSlash : eye;
            };
        }

        public static void AutoRefresh(Form form, int seconds, Action action)
        {
            var timer = new System.Windows.Forms.Timer { Interval = seconds * 1000 };
            timer.Tick += (s, e) =>
            {
                if (!form.Visible || !form.CanFocus) return;
                try { action(); } catch (Exception) { }
            };
            form.FormClosed += (s, e) => { timer.Stop(); timer.Dispose(); };
            timer.Start();
        }

        public static void SetupSearch(Guna2TextBox box, Control button,
                                       string placeholder, Action<string> run)
        {
            box.DefaultText = "";
            box.Text = "";
            box.PlaceholderText = placeholder;

            var timer = new System.Windows.Forms.Timer { Interval = 300 };
            timer.Tick += (s, e) => { timer.Stop(); run(box.Text.Trim()); };

            box.TextChanged += (s, e) => { timer.Stop(); timer.Start(); };
            if (button != null)
            {
                button.Cursor = Cursors.Hand;
                button.Click += (s, e) => { timer.Stop(); run(box.Text.Trim()); };
            }
        }
    }
}
