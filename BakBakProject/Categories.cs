using System.Data;

namespace BakBakProject
{
    /// <summary>Add, edit and delete categories (opened from Settings). Built in code.</summary>
    internal sealed class CategoriesForm : Form
    {
        private readonly DataGridView _grid = new DataGridView();

        public static void Open(IWin32Window owner)
        {
            using (var f = new CategoriesForm()) f.ShowDialog(owner);
        }

        private CategoriesForm()
        {
            Text = "Categories";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(620, 460);
            MinimizeBox = false;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            BackColor = Color.Cornsilk;

            var bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = 48;
            bar.Padding = new Padding(10, 8, 0, 0);
            bar.Controls.Add(MakeButton("Add category", Add));

            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Color.White;
            _grid.RowHeadersVisible = false;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.Columns.Add("code", "Code");
            _grid.Columns.Add("name", "Category name");
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 255, 128);
            _grid.DefaultCellStyle.SelectionForeColor = Color.Black;
            Ui.PrepareGrid(_grid);
            Ui.AddActionButtons(_grid, ("Edit", Edit), ("Archive", Archive));

            Controls.Add(_grid);
            Controls.Add(bar);
            Load += (s, e) => LoadCategories();
        }

        private static Button MakeButton(string text, Action click)
        {
            var b = new Button();
            b.Text = text;
            b.Size = new Size(130, 32);
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Color.FromArgb(255, 255, 128);
            b.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.Click += (s, e) => click();
            return b;
        }

        private void Run(Action<int> action)
        {
            int? id = Ui.SelectedId(_grid);
            if (!id.HasValue) { Ui.Info("Select a category first."); return; }
            action(id.Value);
        }

        private void LoadCategories()
        {
            try
            {
                Ui.Fill(_grid, Repo.Categories(""), r => new object[]
                {
                    r["CategoryCode"], r["CategoryName"]
                }, "CategoryID");
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not load categories.", ex);
            }
        }

        private void Add()
        {
            try { if (Dialogs.Category(this, null)) LoadCategories(); }
            catch (Exception ex) { Ui.ShowError("Could not add the category.", ex); }
        }

        private void Edit(int id)
        {
            try { if (Dialogs.Category(this, id)) LoadCategories(); }
            catch (Exception ex) { Ui.ShowError("Could not edit the category.", ex); }
        }

        private void Archive(int id)
        {
            try
            {
                int products = Repo.ProductCountInCategory(id);
                string question = products > 0
                    ? "This category has " + products + " active product(s). Archiving it archives them too.\r\n\r\n" +
                      "Nothing is deleted; you can restore them in Settings > Archive.\r\n\r\nArchive the category?"
                    : "Move this category to the archive?\r\n\r\nIt stays in the database and can be restored in Settings > Archive.";
                if (!Ui.Confirm(question, "Archive category")) return;

                Repo.ArchiveCategory(id);
                LoadCategories();
            }
            catch (Exception ex)
            {
                Ui.ShowError("Could not archive the category.", ex);
            }
        }
    }
}
