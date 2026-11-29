using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppLibrary
{
    internal sealed partial class TileGrid
    {
        private sealed class Section
        {
            public string Name;
            public int Count;
            public RectangleF Header;
            public RectangleF Body;
        }
        public readonly List<string> GroupNames = new List<string>();
        public bool ShowEmptyGroups = true;
        public event Action<string[], string> GroupFilesDropped;
        public event Action<string, Point> GroupMenuRequested;
        private readonly List<Section> sections = new List<Section>();
        private readonly List<RectangleF> tileRects = new List<RectangleF>();
        private readonly Font sectionFont = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold);
        private readonly Font sectionCountFont = new Font("Microsoft YaHei UI", 8.5F);
        private int layoutHeight;
        private string dropGroup;
        private bool Grouped { get { return CurrentCategory != null && GroupNames.Count > 0; } }

        private void OrderForGroups()
        {
            if (!Grouped) return;
            Items.Sort(delegate(Item a, Item b)
            {
                int ar = GroupNames.IndexOf(a.Group) + 1, br = GroupNames.IndexOf(b.Group) + 1;
                int rank = ar.CompareTo(br);
                return rank != 0 ? rank : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
        }
        private void RebuildLayout()
        {
            sections.Clear(); tileRects.Clear();
            for (int i = 0; i < Items.Count; i++) tileRects.Add(RectangleF.Empty);
            int columns = Columns(); float top = padY;
            if (!Grouped)
            {
                for (int i = 0; i < Items.Count; i++) tileRects[i] = new RectangleF(padX + (i % columns) * (tileW + gapX), top + (i / columns) * (tileH + gapY), tileW, tileH);
                int rows = (Items.Count + columns - 1) / columns;
                layoutHeight = rows == 0 ? 0 : padY * 2 + rows * (tileH + gapY) - gapY;
                return;
            }
            var groups = new List<string>(); groups.Add(""); groups.AddRange(GroupNames);
            foreach (string name in groups)
            {
                var indices = new List<int>();
                for (int i = 0; i < Items.Count; i++)
                    if ((GroupNames.Contains(Items[i].Group) ? Items[i].Group : "") == name) indices.Add(i);
                if (indices.Count == 0 && (name.Length == 0 || !ShowEmptyGroups)) continue;
                var section = new Section { Name = name, Count = indices.Count, Header = new RectangleF(padX, top, Math.Max(1, ClientSize.Width - padX * 2), Theme.S(34)) };
                top += Theme.S(42);
                int rows = (indices.Count + columns - 1) / columns;
                float height = rows == 0 ? Theme.S(76) : rows * (tileH + gapY) - gapY;
                section.Body = new RectangleF(padX, top, Math.Max(1, ClientSize.Width - padX * 2), height);
                for (int n = 0; n < indices.Count; n++) tileRects[indices[n]] = new RectangleF(padX + (n % columns) * (tileW + gapX), top + (n / columns) * (tileH + gapY), tileW, tileH);
                sections.Add(section); top += height + Theme.S(28);
            }
            layoutHeight = sections.Count == 0 ? 0 : (int)top + padY;
        }
        public int ItemIndexAt(Point client)
        {
            PointF point = new PointF(client.X - AutoScrollPosition.X, client.Y - AutoScrollPosition.Y);
            for (int i = 0; i < tileRects.Count; i++) if (tileRects[i].Contains(point)) return i;
            return -1;
        }
        public string HeaderGroupAt(Point client)
        {
            PointF point = new PointF(client.X, client.Y - AutoScrollPosition.Y);
            foreach (Section section in sections) if (section.Header.Contains(point)) return section.Name;
            return null;
        }
        public string GroupAt(Point client)
        {
            float y = client.Y - AutoScrollPosition.Y;
            foreach (Section section in sections) if (y < section.Body.Bottom + Theme.S(14)) return section.Name;
            return sections.Count > 0 ? sections[sections.Count - 1].Name : "";
        }
        public void ScrollToGroup(string group)
        {
            foreach (Section section in sections) if (section.Name == group) { AutoScrollPosition = new Point(0, Math.Max(0, (int)section.Header.Top - padY)); return; }
        }
        private void PaintSections(Graphics g)
        {
            foreach (Section section in sections)
            {
                if (section.Body.Bottom + AutoScrollPosition.Y < 0 || section.Header.Top + AutoScrollPosition.Y > ClientSize.Height) continue;
                string name = section.Name.Length == 0 ? "未分组" : section.Name;
                Draw.Fill(g, new RectangleF(section.Header.X, section.Header.Y + Theme.S(9), Theme.S(3), Theme.S(16)), Theme.S(2), section.Name.Length == 0 ? Theme.Faint : Theme.Accent);
                float textWidth = Math.Min(section.Header.Width - Theme.S(90), TextRenderer.MeasureText(name, sectionFont).Width + Theme.S(8));
                Draw.Text(g, name, sectionFont, new RectangleF(section.Header.X + Theme.S(14), section.Header.Y, textWidth, section.Header.Height), Theme.Ink, StringAlignment.Near, true);
                float countX = section.Header.X + Theme.S(16) + textWidth;
                Draw.Text(g, section.Count.ToString(), sectionCountFont, new RectangleF(countX, section.Header.Y, Theme.S(35), section.Header.Height), Theme.Dim, StringAlignment.Near, false);
                float start = countX + Theme.S(37);
                using (var pen = new Pen(Theme.Border))
                    if (start < section.Header.Right - Theme.S(44)) g.DrawLine(pen, start, section.Header.Y + section.Header.Height / 2, section.Header.Right - Theme.S(44), section.Header.Y + section.Header.Height / 2);
                if (section.Name.Length > 0)
                    Draw.Text(g, "···", sectionFont, new RectangleF(section.Header.Right - Theme.S(34), section.Header.Y, Theme.S(34), section.Header.Height), Theme.Dim, StringAlignment.Center, false);
                if (section.Count == 0)
                {
                    using (var pen = new Pen(dropHot == 1 && dropGroup == section.Name ? Theme.Accent : Theme.Border, 1f))
                    using (var path = Draw.RoundRect(section.Body, Theme.S(12)))
                    { pen.DashStyle = DashStyle.Dash; g.DrawPath(pen, path); }
                    Draw.Text(g, "把软件或文件拖到这里，放入「" + name + "」", emptyHintFont, section.Body, Theme.Dim, StringAlignment.Center, true);
                }
                if (dropHot == 1 && dropGroup == section.Name)
                {
                    RectangleF outline = RectangleF.Union(section.Header, section.Body); outline.Inflate(Theme.S(6), Theme.S(4));
                    Draw.Stroke(g, outline, Theme.S(12), Theme.Accent, Theme.S(2));
                }
            }
        }
    }
}
