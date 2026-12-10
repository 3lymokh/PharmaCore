using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PharmaCore
{
    internal sealed class PageLayout
    {
        private readonly Control surface;
        private readonly int viewportHeight;
        private readonly int left;
        private readonly int gap;
        private int top;
        private readonly int padding;
        private int Width { get; }
        private int Bottom => top + padding;

        private PageLayout(Control surface, int height, int padding, int maxWidth)
        {
            this.surface = surface;
            viewportHeight = height;
            this.padding = Pixels(padding);
            gap = Pixels(8);
            Width = Math.Max(1, surface.ClientSize.Width - 2 * this.padding);
            if (maxWidth > 0) Width = Math.Min(Width, Pixels(maxWidth));
            left = (surface.ClientSize.Width - Width) / 2;
            top = this.padding;
        }

        private int Pixels(int logical) => (int)Math.Round(logical * surface.DeviceDpi / 96.0);

        public static void FitWindow(Form form, int width, int height, int minWidth, int minHeight)
        {
            form.FormBorderStyle = FormBorderStyle.Sizable;
            form.MaximizeBox = true;
            var area = Screen.FromControl(form).WorkingArea.Size;
            double scale = form.DeviceDpi / 96.0;
            form.MinimumSize = new Size(Math.Min(area.Width, (int)(minWidth * scale)),
                                        Math.Min(area.Height, (int)(minHeight * scale)));
            form.Size = new Size(Math.Min(area.Width, (int)(width * scale)),
                                 Math.Min(area.Height, (int)(height * scale)));
        }

        public static Action Attach(Control host, Action<PageLayout> arrange,
                                  int padding = 16, int maxWidth = 0, bool centerVertically = false)
        {
            var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var content = new Panel { Dock = DockStyle.Top };
            host.SuspendLayout();
            foreach (var control in host.Controls.Cast<Control>().Reverse().ToArray())
            {
                control.Dock = DockStyle.None;
                control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                content.Controls.Add(control);
            }
            viewport.Controls.Add(content);
            host.Controls.Add(viewport);
            bool arranging = false;
            Action resize = () =>
            {
                if (arranging || content.Width <= 1) return;
                arranging = true;
                try
                {
                    int width;
                    do
                    {
                        width = content.Width;
                        var page = new PageLayout(content, viewport.ClientSize.Height, padding, maxWidth);
                        arrange(page);
                        if (centerVertically && page.Bottom < viewport.ClientSize.Height)
                        {
                            int offset = (viewport.ClientSize.Height - page.Bottom) / 2;
                            foreach (Control control in content.Controls) control.Top += offset;
                        }
                        content.Height = Math.Max(page.Bottom, viewport.ClientSize.Height);
                    }
                    while (width != content.Width);
                }
                finally { arranging = false; }
            };
            content.SizeChanged += (s, e) => resize();
            viewport.SizeChanged += (s, e) => resize();
            host.ResumeLayout(true);
            resize();
            return resize;
        }

        private static void Place(Control control, int x, int y, int width, int height)
        {
            control.Dock = DockStyle.None;
            control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            control.AutoSize = false;
            control.SetBounds(x, y, Math.Max(1, width), Math.Max(1, height));
        }

        private int HeightOf(Control control)
        {
            if (control is Label) return control.Font.Height + Pixels(6);
            if (control is ButtonBase) return Math.Max(Pixels(32), control.Font.Height + Pixels(12));
            return Math.Max(control.PreferredSize.Height, Pixels(32));
        }

        public void Block(Control control, int logicalHeight = 0)
        {
            int height = logicalHeight == 0 ? HeightOf(control) : Pixels(logicalHeight);
            Place(control, left, top, Width, height);
            top += height + gap;
        }

        public void Heading(Label subtitle, Label title, Panel badge = null)
        {
            Block(subtitle);
            if (badge != null)
            {
                int width = Pixels(70);
                subtitle.Width = Math.Max(1, Width - width - gap);
                Place(badge, left + Width - width, subtitle.Top, width, subtitle.Height);
            }
            Block(title);
        }

        public void Row(params Control[] controls)
        {
            int x = 0, rowHeight = 0;
            foreach (var control in controls)
            {
                int width;
                if (control is TextBox) width = Pixels(260);
                else if (control is ProgressBar) width = Pixels(156);
                else
                {
                    width = TextRenderer.MeasureText(control.Text, control.Font).Width;
                    width += control.Padding.Horizontal + (control is ButtonBase ? Pixels(24) : gap);
                }
                width = Math.Min(Width, Math.Max(width, control is Button ? Pixels(84) : 1));
                if (x > 0 && x + width > Width)
                {
                    top += rowHeight + gap;
                    x = rowHeight = 0;
                }
                int height = control is ProgressBar ? Pixels(26) : HeightOf(control);
                Place(control, left + x, top, width, height);
                x += width + gap;
                rowHeight = Math.Max(rowHeight, height);
            }
            top += rowHeight + gap;
        }

        public void Fields(int maxColumns, params Control[] pairs)
        {
            int columns = Math.Max(1, Math.Min(maxColumns, (Width + gap) / (Pixels(195) + gap)));
            int cellWidth = (Width - (columns - 1) * gap) / columns;
            for (int first = 0; first < pairs.Length; first += columns * 2)
            {
                int end = Math.Min(first + columns * 2, pairs.Length);
                int labelHeight = 0, fieldHeight = 0;
                for (int i = first; i < end; i += 2)
                    labelHeight = Math.Max(labelHeight, HeightOf(pairs[i]));
                for (int i = first; i < end; i += 2)
                {
                    int x = left + (i - first) / 2 * (cellWidth + gap);
                    var field = pairs[i + 1];
                    Place(pairs[i], x, top, cellWidth, labelHeight);
                    int height = HeightOf(field);
                    Place(field, x, top + labelHeight, cellWidth, height);
                    fieldHeight = Math.Max(fieldHeight, height);
                }
                top += labelHeight + fieldHeight + gap;
            }
        }

        public void Tiles(int minWidth, int height, params Control[] items)
        {
            int columns = Math.Max(1, Math.Min(items.Length, (Width + gap) / (Pixels(minWidth) + gap)));
            if (items.Length == 4 && columns == 3) columns = 2;
            int tileWidth = (Width - (columns - 1) * gap) / columns;
            int tileHeight = Pixels(height);
            for (int i = 0; i < items.Length; i++)
            {
                Place(items[i], left + i % columns * (tileWidth + gap), top, tileWidth, tileHeight);
                if (i % columns == columns - 1 || i == items.Length - 1) top += tileHeight + gap;
            }
        }

        public void Fill(Control control, int minimumHeight = 140, int reserve = 0)
        {
            int available = viewportHeight - top - padding - gap - Pixels(reserve);
            int height = Math.Max(Pixels(minimumHeight), available);
            Place(control, left, top, Width, height);
            top += height + gap;
        }

        public void Group(Panel panel, Action<PageLayout> arrange, int padding = 12)
        {
            Place(panel, left, top, Width, Math.Max(1, viewportHeight - top - this.padding - gap));
            var group = new PageLayout(panel, panel.ClientSize.Height, padding, 0);
            arrange(group);
            panel.Height = group.Bottom + panel.Height - panel.ClientSize.Height;
            top += panel.Height + gap;
        }

        public static void StatCard(Panel panel, Label title, Label value, Control icon = null)
        {
            var card = new PageLayout(panel, panel.ClientSize.Height, 10, 0);
            int inset = card.left;
            if (icon != null)
            {
                int size = card.Pixels(36);
                Place(icon, inset, (panel.ClientSize.Height - size) / 2, size, size);
                inset += size + card.gap;
            }
            int width = panel.ClientSize.Width - inset - card.padding;
            Place(title, inset, card.top, width, card.HeightOf(title));
            Place(value, inset, title.Bottom + card.gap, width, card.HeightOf(value));
            value.AutoEllipsis = true;
        }

        public static void StretchColumns(DataGridView grid)
        {
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            Action fit = () =>
            {
                if (!grid.IsHandleCreated || !grid.Visible) return;
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    int headerWidth = TextRenderer.MeasureText(column.HeaderText, grid.Font).Width;
                    column.MinimumWidth = Math.Max(72 * grid.DeviceDpi / 96, headerWidth + 16);
                }
            };
            grid.VisibleChanged += (s, e) => fit();
            grid.DataBindingComplete += (s, e) => fit();
        }

        public static void GridCard(Panel panel, Label title, DataGridView grid)
        {
            var card = new PageLayout(panel, panel.ClientSize.Height, 10, 0);
            card.Block(title);
            card.Fill(grid, 50);
        }
    }
}
