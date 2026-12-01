using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AppLibrary
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(245, 247, 251);
        public static readonly Color Surface = Color.White;
        public static readonly Color RailBg = Color.FromArgb(235, 239, 247);
        public static readonly Color Border = Color.FromArgb(232, 234, 239);
        public static readonly Color BorderSoft = Color.FromArgb(238, 240, 244);
        public static readonly Color Ink = Color.FromArgb(28, 41, 63);
        public static readonly Color Dim = Color.FromArgb(106, 119, 139);
        public static readonly Color Faint = Color.FromArgb(135, 147, 166);
        public static readonly Color Accent = Color.FromArgb(62, 99, 221);
        public static readonly Color AccentSoft = Color.FromArgb(221, 230, 253);
        public static readonly Color Hover = Color.FromArgb(243, 245, 249);

        private static readonly float ScaleValue = InitScale();

        private static float InitScale()
        {
            uint dpi = 96;
            try { dpi = Native.GetDpiForSystem(); } catch { }
            if (dpi < 96) dpi = 96;
            return dpi / 96f;
        }

        public static int S(int pixels)
        {
            return (int)Math.Round(pixels * ScaleValue);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color color, float alpha)
        {
            int a = (int)(alpha * 255f);
            if (a < 0) a = 0;
            if (a > 255) a = 255;
            return Color.FromArgb(a, color.R, color.G, color.B);
        }
    }

    internal static class Draw
    {
        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Fill(Graphics g, RectangleF rect, float radius, Color color)
        {
            using (var path = RoundRect(rect, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void Stroke(Graphics g, RectangleF rect, float radius, Color color, float width)
        {
            using (var path = RoundRect(rect, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        public static float EaseOut(float t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            float inv = 1 - t;
            return 1 - inv * inv * inv;
        }

        public static void Text(Graphics g, string text, Font font, RectangleF rect, Color color, StringAlignment align, bool ellipsis)
        {
            using (var brush = new SolidBrush(color))
            using (var format = new StringFormat())
            {
                format.Alignment = align;
                format.LineAlignment = StringAlignment.Center;
                format.Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None;
                format.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, font, brush, rect, format);
            }
        }

        public static void Image(Graphics g, Image image, Rectangle rect, float alpha)
        {
            if (image == null) return;
            if (alpha >= 0.995f)
            {
                g.DrawImage(image, rect);
                return;
            }
            var matrix = new ColorMatrix();
            matrix.Matrix33 = alpha;
            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                g.DrawImage(image, rect, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        public static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        }
    }

    internal sealed class SoftButton : Control
    {
        private bool hover;
        private bool pressed;
        private bool emphasized;

        public bool Emphasized
        {
            get { return emphasized; }
            set { emphasized = value; Invalidate(); }
        }

        public bool Danger { get; set; }

        public SoftButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.StandardClick | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9F);
            ForeColor = Theme.Ink;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Theme.S(8);
            Color fill;
            Color ink;
            Color edge;
            if (emphasized)
            {
                Color baseColor = Danger ? Color.FromArgb(214, 72, 72) : Theme.Accent;
                fill = pressed ? Theme.Mix(baseColor, Color.Black, 0.14f)
                     : (hover ? Theme.Mix(baseColor, Color.White, 0.14f) : baseColor);
                ink = Color.White;
                edge = baseColor;
            }
            else
            {
                fill = pressed ? Theme.Mix(Theme.Hover, Theme.Border, 0.6f) : (hover ? Theme.Hover : Theme.Surface);
                ink = Theme.Ink;
                edge = hover ? Theme.Mix(Theme.Border, Theme.Accent, 0.25f) : Theme.Border;
            }
            if (!Enabled) { fill = Theme.Bg; ink = Theme.Faint; edge = Theme.BorderSoft; }
            Draw.Fill(e.Graphics, rect, radius, fill);
            Draw.Stroke(e.Graphics, rect, radius, edge, 1f);
            Draw.Text(e.Graphics, Text, Font, new RectangleF(0, 0, Width, Height), ink, StringAlignment.Center, false);
        }
    }

    internal sealed class SearchField : Control
    {
        private readonly TextBox input = new TextBox();
        private bool focused;

        public event EventHandler ValueChanged;

        public bool ShowIcon = true;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hwnd, uint msg, IntPtr wparam, string text);

        public TextBox InputBox { get { return input; } }

        public SearchField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;

            input.BorderStyle = BorderStyle.None;
            input.Font = new Font("Microsoft YaHei UI", 10F);
            input.BackColor = Theme.RailBg;
            input.ForeColor = Theme.Ink;
            input.TextChanged += delegate
            {
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            };
            input.GotFocus += delegate { focused = true; input.BackColor = Theme.Surface; Invalidate(); };
            input.LostFocus += delegate { focused = false; input.BackColor = Theme.RailBg; Invalidate(); };
            input.HandleCreated += delegate { if (ShowIcon) SendMessage(input.Handle, 0x1501, IntPtr.Zero, "搜索名称  ·  Ctrl+F"); };
            Controls.Add(input);
        }

        public string Value
        {
            get { return input.Text; }
            set { input.Text = value ?? ""; }
        }

        public void FocusInput()
        {
            input.Focus();
            input.SelectAll();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int top = (Height - input.PreferredHeight) / 2;
            int left = ShowIcon ? Theme.S(40) : Theme.S(14);
            int right = ShowIcon ? Theme.S(54) : Theme.S(28);
            input.SetBounds(left, top, Math.Max(10, Width - right), input.PreferredHeight);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            input.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Theme.S(9);
            Draw.Fill(e.Graphics, rect, radius, focused ? Theme.Surface : Theme.RailBg);
            Draw.Stroke(e.Graphics, rect, radius, focused ? Theme.Mix(Theme.Accent, Theme.Surface, 0.25f) : Theme.Border, 1f);

            if (!ShowIcon) return;

            var pen = new Pen(focused ? Theme.Accent : Theme.Faint, 1.6f);
            try
            {
                float cx = Theme.S(20);
                float cy = Height / 2f;
                float r = Theme.S(6);
                e.Graphics.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
                e.Graphics.DrawLine(pen, cx + r * 0.7f, cy + r * 0.7f, cx + r * 1.8f, cy + r * 1.8f);
            }
            finally
            {
                pen.Dispose();
            }
        }
    }

    internal sealed class Sidebar : ScrollableControl
    {
        public readonly List<CategoryRow> Rows = new List<CategoryRow>();
        public int SelectedIndex = -1;
        public event EventHandler SelectionChanged;
        public event Action<string, string[]> FilesDropped;
        public event EventHandler AddRequested;

        private int hoverIndex = -1;
        private int dropIndex = -1;
        private float pillTop;
        private float pillTarget;
        private bool pillReady;
        private System.Windows.Forms.Timer pillTimer;
        private readonly Font rowFont = new Font("Microsoft YaHei UI", 9.5F);
        private readonly Font rowFontBold = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);
        private readonly Font countFont = new Font("Microsoft YaHei UI", 8.5F);
        private int rowHeight = Theme.S(42);
        private int padTop = Theme.S(10);

        public Sidebar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.RailBg;
            AllowDrop = true;
            AutoScroll = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = RowAt(e.Location);
            if (index != hoverIndex) { hoverIndex = index; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1) { hoverIndex = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int index = RowAt(e.Location);
            if (e.Button == MouseButtons.Right)
            {
                if (index >= 0 && index < Rows.Count && index != SelectedIndex) Select(index, true);
                base.OnMouseDown(e);
                return;
            }
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (index == Rows.Count)
            {
                if (AddRequested != null) AddRequested(this, EventArgs.Empty);
                return;
            }
            if (index >= 0) Select(index, true);
        }

        public void Select(int index, bool notify)
        {
            if (index < 0 || index >= Rows.Count) return;
            SelectedIndex = index;
            pillTarget = RowTop(index);
            if (!pillReady) { pillTop = pillTarget; pillReady = true; }
            StartPill();
            Invalidate();
            if (notify && SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        public CategoryRow SelectedRow()
        {
            if (SelectedIndex < 0 || SelectedIndex >= Rows.Count) return null;
            return Rows[SelectedIndex];
        }

        public void SetRows(List<CategoryRow> rows)
        {
            int keep = SelectedIndex;
            Rows.Clear();
            Rows.AddRange(rows);
            int visible = (Rows.Count + 1) * rowHeight + padTop * 2;
            AutoScrollMinSize = new Size(0, visible + Theme.S(8));
            if (keep < 0 || keep >= Rows.Count) keep = 0;
            SelectedIndex = keep;
            pillTarget = RowTop(keep);
            if (!pillReady) { pillTop = pillTarget; pillReady = true; }
            Invalidate();
        }

        public void RefreshCounts()
        {
            Invalidate();
        }

        private int RowTop(int index)
        {
            return padTop + index * rowHeight;
        }

        private int RowAt(Point client)
        {
            int y = client.Y - AutoScrollPosition.Y - padTop;
            if (y < 0) return -1;
            int index = y / rowHeight;
            if (index < 0) return -1;
            return index <= Rows.Count ? index : -1;
        }

        private void StartPill()
        {
            if (pillTimer == null)
            {
                pillTimer = new System.Windows.Forms.Timer();
                pillTimer.Interval = 16;
                pillTimer.Tick += delegate
                {
                    float delta = pillTarget - pillTop;
                    if (Math.Abs(delta) < 0.4f)
                    {
                        pillTop = pillTarget;
                        pillTimer.Stop();
                    }
                    else
                    {
                        pillTop += delta * 0.28f;
                    }
                    Invalidate();
                };
            }
            if (!pillTimer.Enabled) pillTimer.Start();
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffect & DragDropEffects.Move) != 0 ? DragDropEffects.Move : DragDropEffects.None;
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            e.Effect = (e.AllowedEffect & DragDropEffects.Move) != 0 ? DragDropEffects.Move : DragDropEffects.None;
            Point client = PointToClient(new Point(e.X, e.Y));
            int index = RowAt(client);
            if (index != dropIndex) { dropIndex = index; Invalidate(); }
        }

        protected override void OnDragLeave(EventArgs e)
        {
            dropIndex = -1;
            Invalidate();
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            dropIndex = -1;
            Invalidate();
            if ((e.AllowedEffect & DragDropEffects.Move) == 0) { e.Effect = DragDropEffects.None; return; }
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            Point client = PointToClient(new Point(e.X, e.Y));
            int index = RowAt(client);
            if (index < 0 || index >= Rows.Count) return;
            var row = Rows[index];
            if (row.IsAll) return;
            if (FilesDropped != null) FilesDropped(row.Name, paths);
            e.Effect = DragDropEffects.Move;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { if (pillTimer != null) pillTimer.Dispose(); rowFont.Dispose(); rowFontBold.Dispose(); countFont.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var g = e.Graphics;
            using (var back = new SolidBrush(Theme.RailBg))
                g.FillRectangle(back, ClientRectangle);

            var state = g.Save();
            g.TranslateTransform(0, AutoScrollPosition.Y);

            float radius = Theme.S(9);
            for (int i = 0; i < Rows.Count; i++)
            {
                int top = RowTop(i);
                var rect = new RectangleF(Theme.S(10), top + Theme.S(2), Width - Theme.S(20), rowHeight - Theme.S(4));

                if (i == hoverIndex && i != SelectedIndex)
                    Draw.Fill(g, rect, radius, Theme.Mix(Theme.RailBg, Theme.Hover, 0.9f));
                if (i == dropIndex && !Rows[i].IsAll)
                    Draw.Fill(g, rect, radius, Theme.Mix(Theme.AccentSoft, Theme.Accent, 0.06f));
            }

            if (pillReady && SelectedIndex >= 0)
            {
                var pill = new RectangleF(Theme.S(10), pillTop + Theme.S(2), Width - Theme.S(20), rowHeight - Theme.S(4));
                Draw.Fill(g, pill, radius, Theme.AccentSoft);
            }

            for (int i = 0; i < Rows.Count; i++)
            {
                var row = Rows[i];
                int top = RowTop(i);
                bool selected = i == SelectedIndex;
                var textRect = new RectangleF(Theme.S(24), top, Width - Theme.S(24) - Theme.S(58), rowHeight);
                Draw.Text(g, row.Name, selected ? rowFontBold : rowFont, textRect,
                    selected ? Theme.Accent : Theme.Ink, StringAlignment.Near, true);

                var countRect = new RectangleF(0, top, Width - Theme.S(20), rowHeight);
                Draw.Text(g, row.Count.ToString(), countFont, countRect,
                    selected ? Theme.Mix(Theme.Accent, Theme.Surface, 0.35f) : Theme.Faint, StringAlignment.Far, false);
            }

            int addTop = RowTop(Rows.Count);
            var addRect = new RectangleF(Theme.S(10), addTop + Theme.S(2), Width - Theme.S(20), rowHeight - Theme.S(4));
            if (hoverIndex == Rows.Count) Draw.Fill(g, addRect, radius, Theme.Mix(Theme.RailBg, Theme.Hover, 0.9f));
            var addText = new RectangleF(Theme.S(24), addTop, Width - Theme.S(44), rowHeight);
            Draw.Text(g, "＋ 新建分类", rowFont, addText, Theme.Faint, StringAlignment.Near, false);

            g.Restore(state);

            using (var line = new Pen(Theme.BorderSoft, 1f))
                g.DrawLine(line, Width - 1, 0, Width - 1, Height);
        }
    }

    internal sealed partial class TileGrid : ScrollableControl
    {
        public readonly List<Item> Items = new List<Item>();
        public Func<Item, Image> IconProvider;
        public event Action<Keys> CommandRequested;
        public event Action<Item> OpenRequested;
        public event Action<string[]> FilesDropped;
        public event EventHandler SelectionChanged;
        public event Action DragFinished;
        public event Action<string[]> CopiedOut;

        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int hoverIndex = -1;
        private int dropHot;
        private Point dragOrigin;
        private bool dragArmed;
        private float reveal = 1f;
        private System.Windows.Forms.Timer revealTimer;
        private readonly Font nameFont = new Font("Microsoft YaHei UI", 9F);
        private readonly Font emptyFont = new Font("Microsoft YaHei UI", 10F);
        private readonly Font emptyHintFont = new Font("Microsoft YaHei UI", 9F);
        private readonly ToolTip itemTip = new ToolTip { InitialDelay = 600, ReshowDelay = 150, AutoPopDelay = 8000 };

        private int padX = Theme.S(24);
        private int padY = Theme.S(20);
        private int tileW = Theme.S(120);
        private int tileH = Theme.S(132);
        private int gapX = Theme.S(12);
        private int gapY = Theme.S(12);

        public TileGrid()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            AllowDrop = true;
            TabStop = true;
            AutoScroll = true;
        }

        public string CurrentCategory { get; set; }
        public string EmptyTitle = "把桌面上的快捷方式拖进来";
        public string EmptyHint = "拖进来会从桌面移动到这里，桌面图标随即消失";

        public void SetItems(List<Item> items, bool animate)
        {
            Items.Clear();
            Items.AddRange(items);
            OrderForGroups();
            RebuildLayout();
            selected.RemoveWhere(delegate (string path) { return !Contains(path); });
            AutoScrollMinSize = new Size(0, ContentHeight());
            // A short shared fade, independent of item count.
            if (animate) StartReveal(); else { reveal = 1f; if (revealTimer != null) revealTimer.Stop(); }
            Invalidate();
            RaiseSelectionChanged();
        }

        private bool Contains(string path)
        {
            foreach (var item in Items) if (string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void ClearSelection()
        {
            selected.Clear();
            Invalidate();
            RaiseSelectionChanged();
        }

        public string[] SelectedPaths()
        {
            var list = new List<string>();
            foreach (var item in Items)
                if (selected.Contains(item.Path)) list.Add(item.Path);
            return list.ToArray();
        }

        private void RaiseSelectionChanged()
        {
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private void StartReveal()
        {
            reveal = 0f;
            if (revealTimer == null)
            {
                revealTimer = new System.Windows.Forms.Timer();
                revealTimer.Interval = 16;
                revealTimer.Tick += delegate
                {
                    reveal += 0.18f;
                    if (reveal >= 1f)
                    {
                        reveal = 1f;
                        revealTimer.Stop();
                    }
                    Invalidate();
                };
            }
            if (!revealTimer.Enabled) revealTimer.Start();
        }

        private int Columns()
        {
            int usable = Width - padX * 2 - Theme.S(12);
            int columns = usable / (tileW + gapX);
            return Math.Max(1, columns);
        }

        private int ContentHeight() { return layoutHeight; }
        private RectangleF TileRect(int index) { return tileRects[index]; }
        private int IndexAt(Point client) { return ItemIndexAt(client); }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RebuildLayout();
            AutoScrollMinSize = new Size(0, ContentHeight());
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = IndexAt(e.Location);
            if (index != hoverIndex)
            {
                hoverIndex = index;
                itemTip.SetToolTip(this, index < 0 ? null : Items[index].Name + "\n" + Items[index].Category + (Items[index].Group.Length > 0 ? " / " + Items[index].Group : "") + " · " + Items[index].Path);
                Invalidate();
            }
            if (dragArmed)
            {
                if (Math.Abs(e.X - dragOrigin.X) > Theme.S(5) || Math.Abs(e.Y - dragOrigin.Y) > Theme.S(5))
                {
                    dragArmed = false;
                    Capture = false;
                    StartDrag();
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1) { hoverIndex = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int index = IndexAt(e.Location);
            if (e.Button == MouseButtons.Left && index < 0)
            {
                string header = HeaderGroupAt(e.Location);
                if (header != null && header.Length > 0 && e.X > ClientSize.Width - padX - Theme.S(36))
                { if (GroupMenuRequested != null) GroupMenuRequested(header, e.Location); return; }
            }
            if (e.Button == MouseButtons.Right)
            {
                if (index >= 0 && !selected.Contains(Items[index].Path))
                {
                    selected.Clear();
                    selected.Add(Items[index].Path);
                    Invalidate();
                    RaiseSelectionChanged();
                }
                if (index < 0) { selected.Clear(); Invalidate(); RaiseSelectionChanged(); }
                base.OnMouseDown(e);
                return;
            }
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (index < 0)
            {
                if (selected.Count > 0) { selected.Clear(); Invalidate(); RaiseSelectionChanged(); }
                return;
            }
            dragOrigin = e.Location;
            dragArmed = true;
            Capture = true;
            string path = Items[index].Path;
            bool ctrl = (ModifierKeys & Keys.Control) == Keys.Control;
            if (ctrl)
            {
                if (selected.Contains(path)) selected.Remove(path);
                else selected.Add(path);
            }
            else if (!selected.Contains(path))
            {
                selected.Clear();
                selected.Add(path);
            }
            Invalidate();
            RaiseSelectionChanged();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragArmed = false;
            if (Capture) Capture = false;
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragArmed = false;
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            Point client = PointToClient(Cursor.Position);
            int index = IndexAt(client);
            if (index < 0) return;
            if (OpenRequested != null) OpenRequested(Items[index]);
        }

        private void StartDrag()
        {
            var paths = SelectedPaths();
            if (paths.Length == 0) return;

            bool copy = (ModifierKeys & Keys.Control) == Keys.Control;
            var data = new DataObject();
            data.SetData(DataFormats.FileDrop, paths);
            using (var stream = new MemoryStream(BitConverter.GetBytes(copy ? 1 : 2)))
            {
                data.SetData("Preferred DropEffect", stream);

            // Allow only Move unless the user holds Ctrl: letting the drop target
            // choose makes Explorer copy by default, and the item never leaves.
            DragDropEffects allowed = copy
                ? (DragDropEffects.Copy | DragDropEffects.Move)
                : DragDropEffects.Move;
            if (DoDragDrop(data, allowed) == DragDropEffects.Copy && CopiedOut != null) CopiedOut(paths);
            }

            if (DragFinished != null) DragFinished();
            Invalidate();
        }

        protected override void OnDragEnter(DragEventArgs e)
        {
            dropHot = e.Data.GetDataPresent(DataFormats.FileDrop) ? 1 : 0;
            dropGroup = GroupAt(PointToClient(new Point(e.X, e.Y)));
            e.Effect = dropHot == 1 && (e.AllowedEffect & DragDropEffects.Move) != 0 ? DragDropEffects.Move : DragDropEffects.None;
            Invalidate();
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffect & DragDropEffects.Move) != 0 ? DragDropEffects.Move : DragDropEffects.None;
            Point client = PointToClient(new Point(e.X, e.Y));
            if (e.Effect == DragDropEffects.Move && (client.Y < Theme.S(32) || client.Y > ClientSize.Height - Theme.S(32)))
            {
                int direction = client.Y < Theme.S(32) ? -1 : 1;
                AutoScrollPosition = new Point(0, Math.Max(0, -AutoScrollPosition.Y + direction * Theme.S(14)));
                Invalidate();
            }
            string group = GroupAt(client);
            if (dropGroup != group) { dropGroup = group; Invalidate(); }
        }

        protected override void OnDragLeave(EventArgs e)
        {
            dropHot = 0;
            Invalidate();
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            dropHot = 0;
            Invalidate();
            if ((e.AllowedEffect & DragDropEffects.Move) == 0) { e.Effect = DragDropEffects.None; return; }
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            if (GroupFilesDropped != null) GroupFilesDropped(paths, GroupAt(PointToClient(new Point(e.X, e.Y))));
            else if (FilesDropped != null) FilesDropped(paths);
            e.Effect = DragDropEffects.Move;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Enter || keyData == Keys.Left || keyData == Keys.Right ||
                keyData == Keys.Up || keyData == Keys.Down) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.A)
            {
                foreach (Item item in Items) selected.Add(item.Path);
            }
            else if (e.KeyCode == Keys.Enter)
            {
                foreach (Item item in Items) if (selected.Contains(item.Path)) { if (OpenRequested != null) OpenRequested(item); break; }
            }
            else if (e.KeyCode == Keys.Delete || e.KeyCode == Keys.F2)
            {
                if (CommandRequested != null) CommandRequested(e.KeyCode);
            }
            else if (e.KeyCode == Keys.Escape) selected.Clear();
            else if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                int index = Items.FindIndex(delegate(Item item) { return selected.Contains(item.Path); });
                int delta = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -Columns() : Columns();
                index = index < 0 ? 0 : Math.Max(0, Math.Min(Items.Count - 1, index + delta));
                if (Items.Count > 0)
                {
                    if (!e.Shift) selected.Clear();
                    selected.Add(Items[index].Path);
                    RectangleF rect = TileRect(index);
                    int scroll = -AutoScrollPosition.Y;
                    if (rect.Top < scroll) AutoScrollPosition = new Point(0, (int)rect.Top);
                    else if (rect.Bottom > scroll + ClientSize.Height) AutoScrollPosition = new Point(0, (int)rect.Bottom - ClientSize.Height);
                }
            }
            else return;
            e.Handled = true; e.SuppressKeyPress = true; Invalidate(); RaiseSelectionChanged();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { sectionFont.Dispose(); sectionCountFont.Dispose(); if (revealTimer != null) revealTimer.Dispose(); itemTip.Dispose(); nameFont.Dispose(); emptyFont.Dispose(); emptyHintFont.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var g = e.Graphics;
            using (var back = new SolidBrush(Theme.Bg))
                g.FillRectangle(back, ClientRectangle);

            if (Items.Count == 0 && sections.Count == 0)
            {
                PaintEmpty(g);
                return;
            }

            var state = g.Save();
            g.TranslateTransform(0, AutoScrollPosition.Y);
            PaintSections(g);

            int columns = Columns();
            for (int i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                var rect = TileRect(i);
                if (rect.Bottom + AutoScrollPosition.Y < 0 || rect.Top + AutoScrollPosition.Y > ClientSize.Height) continue;
                float local = reveal;
                if (local < 0) local = 0;
                if (local > 1) local = 1;
                float appear = Draw.EaseOut(local);
                if (appear <= 0.001f) continue;

                float lift = (1 - appear) * Theme.S(10);
                var drawRect = new RectangleF(rect.X, rect.Y + lift, rect.Width, rect.Height);

                var shadow = new RectangleF(drawRect.X, drawRect.Y + Theme.S(2), drawRect.Width, drawRect.Height);
                Draw.Fill(g, shadow, Theme.S(14), Color.FromArgb(232, 236, 244));
                Draw.Fill(g, drawRect, Theme.S(14), Theme.Surface);
                bool isSelected = selected.Contains(item.Path);
                if (isSelected)
                {
                    Draw.Fill(g, drawRect, Theme.S(12), Theme.AccentSoft);
                    Draw.Stroke(g, drawRect, Theme.S(12), Theme.Mix(Theme.Accent, Theme.Surface, 0.45f), 1.2f);
                }
                else if (i == hoverIndex)
                {
                    Draw.Stroke(g, drawRect, Theme.S(14), Theme.Mix(Theme.Accent, Color.White, 0.6f), 1.2f);
                }

                if (dropHot == 1 && i == 0)
                {
                    // highlight the drop zone once
                }

                Image icon = IconProvider == null ? null : IconProvider(item);
                int iconSize = Theme.S(44);
                var iconRect = new Rectangle(
                    (int)(drawRect.X + (drawRect.Width - iconSize) / 2f),
                    (int)(drawRect.Y + Theme.S(18)),
                    iconSize, iconSize);
                if (icon != null)
                {
                    Draw.Image(g, icon, iconRect, appear);
                }
                else
                {
                    var holder = new RectangleF(iconRect.X + Theme.S(2), iconRect.Y + Theme.S(2), iconRect.Width - Theme.S(4), iconRect.Height - Theme.S(4));
                    Draw.Fill(g, holder, Theme.S(10), Theme.Alpha(Theme.Mix(Theme.Hover, Theme.Border, 0.5f), appear));
                    string letter = string.IsNullOrEmpty(item.Name) ? "?" : item.Name.Substring(0, 1).ToUpperInvariant();
                    using (var font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold))
                        Draw.Text(g, letter, font, holder, Theme.Alpha(Theme.Faint, appear), StringAlignment.Center, false);
                }

                var nameRect = new RectangleF(drawRect.X + Theme.S(8), drawRect.Y + Theme.S(70),
                    drawRect.Width - Theme.S(16), Theme.S(36));
                using (var brush = new SolidBrush(Theme.Alpha(Theme.Ink, appear)))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.LineLimit })
                    g.DrawString(item.Name, nameFont, brush, nameRect, format);
                string kind = item.IsDirectory ? "文件夹" : Path.GetExtension(item.Path).ToLowerInvariant();
                if (kind == ".lnk" || kind == ".url") kind = "快捷方式";
                else if (!item.IsDirectory) kind = kind.TrimStart('.').ToUpperInvariant();
                using (var small = new Font("Microsoft YaHei UI", 7.5F))
                    Draw.Text(g, kind, small, new RectangleF(drawRect.X + Theme.S(8), drawRect.Y + Theme.S(106), drawRect.Width - Theme.S(16), Theme.S(18)), Theme.Dim, StringAlignment.Center, true);
            }

            g.Restore(state);
            if (dropHot == 1 && !Grouped)
            {
                var zone = new RectangleF(Theme.S(8), Theme.S(8), ClientSize.Width - Theme.S(16), ClientSize.Height - Theme.S(16));
                Draw.Stroke(g, zone, Theme.S(16), Theme.Accent, Theme.S(2));
            }
        }

        private void PaintEmpty(Graphics g)
        {
            float cx = Width / 2f;
            float cy = Height / 2f - Theme.S(30);
            int size = Theme.S(120);
            var box = new RectangleF(cx - size / 2f, cy - size / 2f, size, size);

            using (var pen = new Pen(Theme.Mix(Theme.Border, Theme.Faint, 0.25f), 1.4f))
            {
                pen.DashStyle = DashStyle.Dash;
                using (var path = Draw.RoundRect(box, Theme.S(18)))
                    g.DrawPath(pen, path);
            }

            using (var pen = new Pen(Theme.Faint, 1.6f))
            {
                float plus = Theme.S(13);
                g.DrawLine(pen, cx - plus, cy, cx + plus, cy);
                g.DrawLine(pen, cx, cy - plus, cx, cy + plus);
            }

            var titleRect = new RectangleF(0, box.Bottom + Theme.S(18), Width, Theme.S(28));
            Draw.Text(g, EmptyTitle, emptyFont, titleRect, Theme.Mix(Theme.Dim, Theme.Ink, 0.35f), StringAlignment.Center, false);

            var hintRect = new RectangleF(0, box.Bottom + Theme.S(48), Width, Theme.S(24));
            Draw.Text(g, EmptyHint, emptyHintFont, hintRect, Theme.Faint, StringAlignment.Center, false);
        }
    }

    internal sealed class BrandHeader : Control
    {
        public Image Logo;
        public BrandHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Theme.RailBg;
            Cursor = Cursors.Default;
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var g = e.Graphics;
            using (var back = new SolidBrush(Theme.RailBg))
                g.FillRectangle(back, ClientRectangle);

            int size = Theme.S(42);
            int x = Theme.S(18);
            int y = (Height - size) / 2;
            var logoRect = new RectangleF(x, y, size, size);
            Draw.Fill(g, logoRect, Theme.S(13), Theme.Accent);
            for (int r = 0; r < 2; r++) for (int c = 0; c < 2; c++)
                Draw.Fill(g, new RectangleF(x + Theme.S(11 + c * 12), y + Theme.S(11 + r * 12), Theme.S(8), Theme.S(8)), Theme.S(2), Color.White);

            float textX = x + size + Theme.S(11);
            float textW = Width - textX - Theme.S(16);
            float blockTop = (Height - Theme.S(38)) / 2f;

            using (var font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold))
                Draw.Text(g, "应用库", font, new RectangleF(textX, blockTop, textW, Theme.S(22)), Theme.Ink, StringAlignment.Near, false);
            using (var font = new Font("Microsoft YaHei UI", 8F))
                Draw.Text(g, "让桌面轻一点", font, new RectangleF(textX, blockTop + Theme.S(21), textW, Theme.S(16)), Theme.Faint, StringAlignment.Near, false);

            using (var pen = new Pen(Theme.BorderSoft, 1f))
                g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
        }
    }
    internal sealed partial class MainForm : Form
    {
        private readonly Store store = new Store();
        private readonly string startupArgument;

        private Sidebar sidebar;
        private BrandHeader brand;
        private Image logoImage;
        private TileGrid grid;
        private SearchField search;
        private Label status;
        private IconService icons;
        private DesktopShortcuts desktopShortcuts;
        private List<Item> allItems = new List<Item>();
        private bool transferring;
        private int reloadQueued;
        private Label pageTitle;
        private Label pageHint;
        private SoftButton newGroupButton;
        private System.Windows.Forms.Timer searchTimer;
        private Thread transferThread;

        private string currentCategory;
        private bool suppressEvents;
        private FileSystemWatcher watcher;
        private System.Windows.Forms.Timer watchTimer;
        private bool wasMinimized;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public MainForm(string startupArg)
        {
            startupArgument = startupArg;
            store.Load();

            uint dpi = 96;
            try { dpi = Native.GetDpiForSystem(); } catch { }
            DoubleBuffered = true;

            Text = "应用库";
            Font = new Font("Microsoft YaHei UI", 9F);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Theme.S(1060), Theme.S(720));
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(Theme.S(820), Theme.S(540));
            BackColor = Theme.Bg;
            ShowInTaskbar = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            BuildUi();
            icons = new IconService(store, delegate { grid.Invalidate(); });
            KeyPreview = true;

            if (store.LastBounds != Rectangle.Empty) ApplySavedBounds();
            if (store.LastMaximized) WindowState = FormWindowState.Maximized;

            Shown += delegate
            {
                ReloadCategories(0);
                ReloadItems(false);
                StartWatcher();
                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR")))
                {
                    desktopShortcuts = new DesktopShortcuts(store.Root, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
                    desktopShortcuts.Start();
                }
                if (startupArgument == "--startup")
                {
                    BeginInvoke((Action)delegate { WindowState = FormWindowState.Minimized; });
                }
                else
                {
                    BeginAnimateIn();
                }
            };
            FormClosing += OnClosingHandler;
        }

        // ------------------------------------------------------------------ ui

        private void BuildUi()
        {
            var root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 2;
            root.RowCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(204)));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(root);

            var left = new TableLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0);
            left.ColumnCount = 1;
            left.RowCount = 3;
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(104)));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(72)));
            left.BackColor = Theme.RailBg;
            root.Controls.Add(left, 0, 0);

            brand = new BrandHeader();
            brand.Dock = DockStyle.Fill;
            brand.Margin = new Padding(0);
            brand.Logo = LoadLogo();
            left.Controls.Add(brand, 0, 0);

            sidebar = new Sidebar();
            sidebar.Dock = DockStyle.Fill;
            sidebar.Margin = new Padding(0);
            sidebar.SelectionChanged += delegate
            {
                if (suppressEvents) return;
                var row = sidebar.SelectedRow();
                currentCategory = row == null || row.IsAll ? null : row.Name;
                ReloadItems(true);
            };
            sidebar.FilesDropped += delegate (string category, string[] paths)
            {
                Transfer(paths, category, false);
            };
            sidebar.AddRequested += delegate { CreateCategory(); };
            sidebar.MouseDown += delegate (object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) ShowCategoryMenu(e.Location);
            };
            left.Controls.Add(sidebar, 0, 1);
            var settingsButton = new SoftButton { Text = "设置与偏好", Dock = DockStyle.Fill, Margin = new Padding(Theme.S(18), Theme.S(14), Theme.S(18), Theme.S(18)) };
            settingsButton.Click += delegate { OpenSettings(); };
            left.Controls.Add(settingsButton, 0, 2);

            var right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.Margin = new Padding(0);
            right.ColumnCount = 1;
            right.RowCount = 4;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(96)));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(68)));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(42)));
            right.BackColor = Theme.Bg;
            root.Controls.Add(right, 1, 0);

            var heading = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), Padding = new Padding(Theme.S(26), Theme.S(22), Theme.S(24), 0) };
            pageTitle = new Label { Text = "全部收纳", Dock = DockStyle.Top, Height = Theme.S(36), Font = new Font("Microsoft YaHei UI", 19F, FontStyle.Bold), ForeColor = Theme.Ink };
            pageHint = new Label { Text = "拖进来，桌面留白。拖出去，文件归位。", Dock = DockStyle.Bottom, Height = Theme.S(26), Font = new Font("Microsoft YaHei UI", 9F), ForeColor = Theme.Dim };
            heading.Controls.Add(pageTitle); heading.Controls.Add(pageHint); right.Controls.Add(heading, 0, 0);

            var bar = new TableLayoutPanel();
            bar.Dock = DockStyle.Fill;
            bar.Margin = new Padding(0);
            bar.ColumnCount = 3;
            bar.RowCount = 1;
            bar.Padding = new Padding(Theme.S(26), Theme.S(12), Theme.S(26), Theme.S(14));
            bar.BackColor = Theme.Bg;
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(126)));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(112)));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            right.Controls.Add(bar, 0, 1);

            search = new SearchField();
            search.Dock = DockStyle.Fill;
            search.Margin = new Padding(0, 0, Theme.S(10), 0);
            searchTimer = new System.Windows.Forms.Timer { Interval = 100 };
            searchTimer.Tick += delegate { searchTimer.Stop(); ReloadItems(false); };
            search.ValueChanged += delegate { searchTimer.Stop(); searchTimer.Start(); };
            bar.Controls.Add(search, 0, 0);

            var openFolder = new SoftButton();
            openFolder.Text = "打开文件夹";
            openFolder.Dock = DockStyle.Fill;
            openFolder.Margin = new Padding(0);
            openFolder.Click += delegate { OpenCurrentFolder(); };
            newGroupButton = new SoftButton { Text = "＋ 新建分组", Dock = DockStyle.Fill, Margin = new Padding(0, 0, Theme.S(10), 0) };
            newGroupButton.Click += delegate { CreateGroup(false); };
            bar.Controls.Add(newGroupButton, 1, 0);
            bar.Controls.Add(openFolder, 2, 0);

            grid = new TileGrid();
            grid.Dock = DockStyle.Fill;
            grid.Margin = new Padding(0);
            grid.IconProvider = LoadIcon;
            grid.CopiedOut += delegate(string[] paths)
            {
                try { if (desktopShortcuts != null) desktopShortcuts.KeepCopies(paths); }
                catch (Exception ex) { ThemeDialog.Info(this, "保存桌面例外失败", ex.Message); }
            };
            grid.OpenRequested += delegate (Item item) { OpenItem(item); };
            grid.SelectionChanged += delegate { UpdateStatus(); };
            grid.GroupFilesDropped += delegate(string[] paths, string group) { ImportToGroup(paths, group); };
            grid.GroupMenuRequested += delegate(string group, Point location) { ShowGroupMenu(group, location); };
            grid.DragFinished += delegate
            {
                // A drop outside the window may have moved the file away.
                ReloadCategories(0);
                ReloadItems(false);
            };
            grid.DragEnter += delegate (object sender, DragEventArgs e) { if (grid != null) grid.Invalidate(); };
            grid.MouseDown += delegate (object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) ShowGridMenu(e.Location);
            };
            grid.CommandRequested += delegate(Keys key) { if (key == Keys.Delete) RemoveSelection(); else if (key == Keys.F2) RenameSelection(); };
            right.Controls.Add(grid, 0, 2);

            status = new Label();
            status.Dock = DockStyle.Fill;
            status.Margin = new Padding(0);
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(Theme.S(24), 0, Theme.S(20), 0);
            status.ForeColor = Theme.Dim;
            status.BackColor = Theme.Bg;
            status.Font = new Font("Microsoft YaHei UI", 8.5F);
            right.Controls.Add(status, 0, 3);
        }

        private Image LoadLogo()
        {
            if (logoImage != null) return logoImage;
            try
            {
                using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("AppLibrary.logo.png"))
                using (var image = Image.FromStream(stream)) logoImage = new Bitmap(image);
            }
            catch
            {
                logoImage = null;
            }
            return logoImage;
        }

        private void OpenSettings()
        {
            bool autoStart = false;
            try { autoStart = File.Exists(StartupShortcut()); }
            catch { }

            using (var settings = new SettingsForm(LoadLogo(), autoStart,
                delegate (bool on) { SetAutoStart(on); },
                delegate
                {
                    CreateDesktopShortcut();
                    ThemeDialog.Info(this, "创建快捷方式", "已经在桌面放了一个「应用库」快捷方式。");
                },
                delegate
                {
                    ThemeDialog.Info(this, "固定到任务栏",
                        "在任务栏上右键「应用库」图标，选择「固定到任务栏」。\n开机后它会最小化在任务栏，点一下就能用。");
                },
                delegate { Process.Start("explorer.exe", store.Root); },
                delegate { Close(); }, desktopShortcuts))
            {
                settings.ShowDialog(this);
            }
        }

        private void StartWatcher()
        {
            try
            {
                watchTimer = new System.Windows.Forms.Timer();
                watchTimer.Interval = 350;
                watchTimer.Tick += delegate
                {
                    watchTimer.Stop();
                    if (transferring) return;
                    SyncCategories();
                    ReloadCategories(0);
                    ReloadItems(false);
                };

                watcher = new FileSystemWatcher(store.ItemsDir);
                watcher.IncludeSubdirectories = true;
                watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite;
                FileSystemEventHandler changed = delegate(object sender, FileSystemEventArgs e) { if (RelevantChange(e.FullPath)) QueueReload(); };
                RenamedEventHandler renamed = delegate(object sender, RenamedEventArgs e) { if (RelevantChange(e.FullPath) || RelevantChange(e.OldFullPath)) QueueReload(); };
                watcher.Created += changed;
                watcher.Deleted += changed;
                watcher.Changed += changed;
                watcher.Renamed += renamed;
                watcher.Error += delegate(object sender, ErrorEventArgs e) { Store.Log("目录监听", e.GetException()); QueueReload(); };
                watcher.EnableRaisingEvents = true;
            }
            catch
            {
            }
        }

        private bool RelevantChange(string path)
        {
            string relative = path.Substring(Math.Min(path.Length, store.ItemsDir.Length)).TrimStart(Path.DirectorySeparatorChar);
            return relative.Split(Path.DirectorySeparatorChar).Length <= 2;
        }

        private void SyncCategories()
        {
            try
            {
                foreach (string dir in Directory.GetDirectories(store.ItemsDir))
                {
                    string name = Path.GetFileName(dir);
                    if (!store.Categories.Contains(name)) store.Categories.Add(name);
                }
                store.Categories.RemoveAll(delegate(string name) { return !Directory.Exists(store.CategoryDir(name)); });
                if (store.Categories.Count == 0) store.AddCategory("其他");
                store.Save();
            }
            catch (Exception ex) { Store.Log("同步分类", ex); }
        }

        private void QueueReload()
        {
            if (Interlocked.Exchange(ref reloadQueued, 1) == 1) return;
            try
            {
                BeginInvoke((Action)delegate
                {
                    Interlocked.Exchange(ref reloadQueued, 0);
                    if (IsDisposed || transferring || watchTimer == null) return;
                    watchTimer.Stop(); watchTimer.Start();
                });
            }
            catch (InvalidOperationException) { Interlocked.Exchange(ref reloadQueued, 0); }
        }

        // ------------------------------------------------------------------ data

        private void ReloadCategories(int selectIndex)
        {
            string keep = currentCategory;
            var rows = new List<CategoryRow>();
            var all = new CategoryRow();
            all.IsAll = true;
            all.Name = "全部";
            try { store.Groups.RemoveMissing(); allItems = store.ListItems(null); }
            catch (Exception ex) { Store.Log("刷新列表", ex); status.Text = "读取文件列表失败，请检查数据目录。"; return; }
            all.Count = allItems.Count;
            rows.Add(all);
            foreach (string category in store.Categories)
            {
                var row = new CategoryRow();
                row.Name = category;
                row.Count = allItems.FindAll(delegate(Item item) { return string.Equals(item.Category, category, StringComparison.OrdinalIgnoreCase); }).Count;
                rows.Add(row);
            }

            int index = 0;
            if (keep != null)
            {
                for (int i = 0; i < rows.Count; i++)
                    if (!rows[i].IsAll && rows[i].Name == keep) { index = i; break; }
            }
            else if (selectIndex > 0 && selectIndex < rows.Count)
            {
                index = selectIndex;
            }

            suppressEvents = true;
            sidebar.SetRows(rows);
            sidebar.Select(index, false);
            suppressEvents = false;

            var chosen = sidebar.SelectedRow();
            currentCategory = chosen == null || chosen.IsAll ? null : chosen.Name;
        }

        private void ReloadItems(bool animate)
        {
            if (grid == null) return;
            string query = search == null ? "" : search.Value.Trim();
            var items = currentCategory == null ? allItems : allItems.FindAll(delegate(Item item) { return string.Equals(item.Category, currentCategory, StringComparison.OrdinalIgnoreCase); });
            var filtered = new List<Item>();
            foreach (var item in items)
            {
                if (query.Length > 0 && item.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                filtered.Add(item);
            }
            grid.CurrentCategory = currentCategory;
            grid.GroupNames.Clear(); grid.GroupNames.AddRange(store.Groups.Names(currentCategory));
            grid.ShowEmptyGroups = query.Length == 0;
            newGroupButton.Enabled = currentCategory != null && !transferring;
            bool searching = query.Length > 0;
            if (searching && filtered.Count == 0 && items.Count > 0)
            {
                grid.EmptyTitle = "没有匹配的应用";
                grid.EmptyHint = "换个关键词，或者按 Esc 清空搜索";
            }
            else if (items.Count == 0)
            {
                grid.EmptyTitle = "给桌面留一点空间";
                grid.EmptyHint = "把快捷方式、文件或文件夹拖到这里收纳";
            }
            grid.SetItems(filtered, animate);
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (status == null) return;
            if (transferring) return;
            string where = currentCategory == null ? "全部收纳" : currentCategory;
            pageTitle.Text = where;
            pageHint.Text = currentCategory == null ? "拖入会移动原文件 · 向外拖动时按 Ctrl 可复制" : "从桌面拖入会移动原文件 · 库内拖动可调整分组";
            int total = allItems.Count;
            if (total == 0)
            {
                status.Text = "文件保存在本机 · 支持拖入与拖出";
                return;
            }
            int selected = grid.SelectedPaths().Length;
            if (selected > 1) status.Text = where + " · 已选 " + selected + " 项";
            else status.Text = where + " · 共 " + grid.Items.Count + " 项　　" +
                "双击打开　 ·　Ctrl 多选　 ·　右键管理";
        }

        private Image LoadIcon(Item item) { return icons == null ? null : icons.Get(item); }

        private void Transfer(string[] paths, string category, bool desktop, string group = "")
        {
            if (transferring || paths.Length == 0) return;
            RunFiles(paths, desktop ? "正在移回桌面…" : "正在收纳…", delegate(string path)
            {
                if (desktop)
                {
                    string dest = Store.UniquePath(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.GetFileName(path));
                    Store.MovePath(path, dest); store.Groups.FileMoved(path, dest);
                }
                else
                {
                    string dest = store.IsManaged(path) ? store.MoveItem(path, category) : store.Import(path, category, false);
                    store.Groups.Assign(new string[] { dest }, category, group);
                }
            });
        }

        private void RunFiles(string[] paths, string label, Action<string> operation)
        {
            if (transferring) return;
            transferring = true; grid.AllowDrop = false; sidebar.AllowDrop = false;
            newGroupButton.Enabled = false;
            grid.Enabled = false; sidebar.Enabled = false;
            status.Text = label; watchTimer.Stop();
            transferThread = new Thread(delegate()
            {
                var errors = new List<string>(); int succeeded = 0;
                foreach (string path in paths)
                {
                    try { operation(path); succeeded++; }
                    catch (Exception ex) { errors.Add(Path.GetFileName(path) + "：" + ex.Message); Store.Log("文件操作失败", ex); }
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        transferring = false; grid.AllowDrop = true; sidebar.AllowDrop = true;
                        grid.Enabled = true; sidebar.Enabled = true;
                        ReloadCategories(0); ReloadItems(false);
                        status.Text = "已完成 " + succeeded + " 项" + (errors.Count > 0 ? "，失败 " + errors.Count + " 项" : " · 文件已移动");
                        if (errors.Count > 0) ThemeDialog.Info(this, "部分文件未完成", string.Join("\n", errors.GetRange(0, Math.Min(errors.Count, 5)).ToArray()));
                    });
                }
                catch (InvalidOperationException) { }
            });
            transferThread.IsBackground = false; transferThread.SetApartmentState(ApartmentState.STA); transferThread.Start();
        }

        // --------------------------------------------------------------- actions

        private void OpenItem(Item item)
        {
            try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true }); }
            catch (Exception ex)
            {
                ThemeDialog.Info(this, "打不开", ex.Message);
            }
        }

        private void ImportFiles(string[] paths) { ImportToGroup(paths, ""); }
        private void ImportToGroup(string[] paths, string group)
        {
            string category = currentCategory ?? store.Categories[0];
            bool sameCategory = paths.Length > 0;
            foreach (string path in paths)
                if (!string.Equals(Path.GetDirectoryName(path), store.CategoryDir(category), StringComparison.OrdinalIgnoreCase)) sameCategory = false;
            if (sameCategory)
            {
                if (transferring) return;
                try { store.Groups.Assign(paths, category, group); RefreshGroups(null); }
                catch (Exception ex) { Store.Log("拖入分组", ex); ThemeDialog.Info(this, "移入分组失败", ex.Message); }
                return;
            }
            Transfer(paths, category, false, group);
        }

        private void MoveSelection(string category) { Transfer(grid.SelectedPaths(), category, false); }

        private void RemoveSelection()
        {
            if (transferring) return;
            string[] paths = grid.SelectedPaths(); if (paths.Length == 0) return;
            if (!ThemeDialog.Confirm(this, "移到回收站", "将选中的 " + paths.Length + " 项移到回收站？可以在回收站中恢复。", "移到回收站")) return;
            RunFiles(paths, "正在移到回收站…", delegate(string path)
            {
                if (Directory.Exists(path)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
                else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
                Shell.Deleted(path);
            });
        }

        private void RevealSelection()
        {
            var paths = grid.SelectedPaths();
            if (paths.Length == 0) return;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + paths[0] + "\"") { UseShellExecute = true }); }
            catch { }
        }

        private void MoveSelectionToDesktop() { Transfer(grid.SelectedPaths(), null, true); }

        private void RenameSelection()
        {
            if (transferring) return;
            var paths = grid.SelectedPaths();
            if (paths.Length == 0) return;
            string path = paths[0];
            string name = Directory.Exists(path) ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
            {
                string typed = ThemeDialog.Prompt(this, "重命名", "新的名称（不需要后缀）", name);
                if (typed == null) return;
                string wanted = Store.Sanitize(typed);
                if (wanted.Length == 0) return;
                string dir = Path.GetDirectoryName(path);
                string ext = Directory.Exists(path) ? "" : Path.GetExtension(path);
                string dest = Path.Combine(dir, wanted + ext);
                try
                {
                    if (string.Equals(dest, path, StringComparison.OrdinalIgnoreCase)) return;
                    dest = Store.UniquePath(dir, wanted + ext);
                    Store.MovePath(path, dest);
                    store.Groups.FileMoved(path, dest);
                }
                catch (Exception ex)
                {
                    ThemeDialog.Info(this, "重命名失败", ex.Message);
                    return;
                }
                ReloadCategories(0);
                ReloadItems(false);
            }
        }

        private void OpenCurrentFolder()
        {
            string dir = currentCategory == null ? store.ItemsDir : store.CategoryDir(currentCategory);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            Process.Start("explorer.exe", "\"" + dir + "\"");
        }

        // ----------------------------------------------------------------- menus

        private void ShowItemMenu(Point location)
        {
            if (grid.SelectedPaths().Length == 0) return;
            var menu = Menus.New();
            Menus.Item(menu, "打开", delegate { foreach (var item in SelectedItems()) OpenItem(item); });
            Menus.Item(menu, "打开所在位置", delegate { RevealSelection(); });
            menu.Items.Add(new ToolStripSeparator());

            if (currentCategory != null)
            {
                var groups = Menus.Sub(menu, "移动到分组");
                Menus.Child(groups, "未分组", delegate { AssignGroup(""); });
                foreach (string group in store.Groups.Names(currentCategory))
                { string targetGroup = group; Menus.Child(groups, group, delegate { AssignGroup(targetGroup); }); }
                Menus.Item(menu, "新建分组并移入", delegate { CreateGroup(true); });
            }
            var move = Menus.Sub(menu, "移动到分类");
            foreach (string category in store.Categories)
            {
                string target = category;
                var entry = Menus.Child(move, category, delegate { MoveSelection(target); });
                entry.Enabled = !string.Equals(currentCategory, target, StringComparison.OrdinalIgnoreCase);
            }

            Menus.Item(menu, "重命名", delegate { RenameSelection(); });
            Menus.Item(menu, "移回桌面", delegate { MoveSelectionToDesktop(); });
            menu.Items.Add(new ToolStripSeparator());
            Menus.Danger(menu, "移到回收站", delegate { RemoveSelection(); });
            menu.Show(grid, location);
        }
        private IEnumerable<Item> SelectedItems()
        {
            var set = new HashSet<string>(grid.SelectedPaths(), StringComparer.OrdinalIgnoreCase);
            foreach (var item in grid.Items)
                if (set.Contains(item.Path)) yield return item;
        }

        private void ShowCategoryMenu(Point location)
        {
            var row = sidebar.SelectedRow();
            var menu = Menus.New();
            Menus.Item(menu, "新建分类", delegate { CreateCategory(); });
            if (row != null && !row.IsAll)
            {
                Menus.Item(menu, "新建分组", delegate { CreateGroup(false); });
                menu.Items.Add(new ToolStripSeparator());
                Menus.Item(menu, "重命名分类", delegate { RenameCategory(); });
                menu.Items.Add(new ToolStripSeparator());
                var up = Menus.Item(menu, "上移", delegate { store.MoveCategory(row.Name, -1); ReloadCategories(0); ReloadItems(false); });
                var down = Menus.Item(menu, "下移", delegate { store.MoveCategory(row.Name, 1); ReloadCategories(0); ReloadItems(false); });
                up.Enabled = store.Categories.IndexOf(row.Name) > 0;
                down.Enabled = store.Categories.IndexOf(row.Name) < store.Categories.Count - 1;
                menu.Items.Add(new ToolStripSeparator());
                Menus.Danger(menu, "删除分类", delegate { DeleteCategory(); });
            }
            menu.Show(sidebar, location);
        }
        private void ShowMoreMenu(Control anchor)
        {
            var menu = Menus.New();
            var autoStart = Menus.Item(menu, "开机自动启动", null);
            autoStart.CheckOnClick = true;
            autoStart.Checked = File.Exists(StartupShortcut());
            autoStart.Click += delegate { SetAutoStart(autoStart.Checked); };

            Menus.Item(menu, "固定到任务栏…", delegate
            {
                ThemeDialog.Info(this, "固定到任务栏",
                    "在任务栏上右键「应用库」图标，选择「固定到任务栏」。\n开机时它会自动启动并最小化在任务栏，点一下就能用。");
            });

            Menus.Item(menu, "在桌面创建快捷方式", delegate { CreateDesktopShortcut(); });
            menu.Items.Add(new ToolStripSeparator());
            Menus.Item(menu, "打开数据文件夹", delegate { Process.Start("explorer.exe", store.Root); });
            menu.Items.Add(new ToolStripSeparator());
            Menus.Danger(menu, "退出", delegate { Close(); });
            menu.Show(anchor, new Point(0, anchor.Height + Theme.S(4)));
        }
        private void CreateCategory()
        {
            if (transferring) return;
            {
                string typed = ThemeDialog.Prompt(this, "新建分类", "分类名称", "");
                if (typed == null) return;
                string created = store.AddCategory(typed);
                if (created == null)
                {
                    ThemeDialog.Info(this, "新建分类", "分类名称为空，或者已经有同名分类了。");
                    return;
                }
                currentCategory = created;
                ReloadCategories(0);
                ReloadItems(true);
            }
        }

        private void RenameCategory()
        {
            if (transferring) return;
            var row = sidebar.SelectedRow();
            if (row == null || row.IsAll) return;
            {
                string typed = ThemeDialog.Prompt(this, "重命名分类", "新的分类名称", row.Name);
                if (typed == null) return;
                if (!store.RenameCategory(row.Name, typed.Trim()))
                {
                    ThemeDialog.Info(this, "重命名分类", "改不了：名称可能已经存在。");
                    return;
                }
                currentCategory = Store.Sanitize(typed);
                ReloadCategories(0);
                ReloadItems(false);
            }
        }

        private void DeleteCategory()
        {
            if (transferring) return;
            var row = sidebar.SelectedRow();
            if (row == null || row.IsAll) return;
            if (store.Categories.Count <= 1)
            {
                ThemeDialog.Info(this, "删除分类", "至少得保留一个分类。");
                return;
            }
            if (!ThemeDialog.Confirm(this, "删除分类", "删除「" + row.Name + "」？\n里面的快捷方式会移动到其他分类，不会丢。", "删除")) return;
            if (store.DeleteCategory(row.Name))
            {
                currentCategory = null;
                ReloadCategories(0);
                ReloadItems(false);
            }
        }

        // ------------------------------------------------------------- animation

        private void BeginAnimateIn() { Opacity = 1; }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                wasMinimized = true;
                return;
            }
            if (wasMinimized && Visible)
            {
                wasMinimized = false;
                BeginInvoke((Action)BeginAnimateIn);
            }
        }

        public void ForceShow()
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            BringToFront();
            Activate();
        }

        // ---------------------------------------------------------------- window

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int caption = ColorTranslator.ToWin32(Color.White);
                Native.DwmSetWindowAttribute(Handle, 35, ref caption, 4);
                int text = ColorTranslator.ToWin32(Theme.Ink);
                Native.DwmSetWindowAttribute(Handle, 36, ref text, 4);
            }
            catch
            {
            }
        }

        private void OnClosingHandler(object sender, FormClosingEventArgs e)
        {
            if (transferring) { e.Cancel = true; status.Text = "文件正在移动，完成后即可关闭。"; return; }
            store.LastBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            store.LastMaximized = WindowState == FormWindowState.Maximized;
            store.Save();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F)) { search.FocusInput(); return true; }
            if (keyData == Keys.Escape && search.Value.Length > 0) { search.Value = ""; return true; }
            if (keyData == Keys.F5) { if (!transferring) { SyncCategories(); ReloadCategories(0); ReloadItems(false); } return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (watcher != null) watcher.Dispose();
                if (desktopShortcuts != null) desktopShortcuts.Dispose();
                if (watchTimer != null) watchTimer.Dispose();
                if (searchTimer != null) searchTimer.Dispose();
                if (icons != null) icons.Dispose();
                if (logoImage != null) logoImage.Dispose();
            }
            base.Dispose(disposing);
        }

        private void ApplySavedBounds()
        {
            Rectangle bounds = store.LastBounds;
            bool visible = false;
            foreach (Screen screen in Screen.AllScreens)
                if (screen.WorkingArea.IntersectsWith(bounds)) visible = true;
            if (!visible) return;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
        }

        private static string StartupShortcut()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "应用库.lnk");
        }

        private void SetAutoStart(bool enabled)
        {
            try
            {
                string path = StartupShortcut();
                if (enabled)
                {
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    dynamic shell = Activator.CreateInstance(shellType);
                    dynamic link = shell.CreateShortcut(path);
                    link.TargetPath = Application.ExecutablePath;
                    link.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                    link.Arguments = "--startup";
                    link.IconLocation = Application.ExecutablePath + ",0";
                    link.Description = "应用库";
                    link.Save();
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception ex)
            {
                ThemeDialog.Info(this, "开机自启", "设置失败：" + ex.Message);
            }
        }

        private void CreateDesktopShortcut()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "应用库.lnk");
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic link = shell.CreateShortcut(path);
                link.TargetPath = Application.ExecutablePath;
                link.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                link.IconLocation = Application.ExecutablePath + ",0";
                link.Description = "应用库";
                link.Save();
            }
            catch (Exception ex)
            {
                ThemeDialog.Info(this, "创建快捷方式", "失败：" + ex.Message);
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            for (int index = 0; index < args.Length; index++)
            {
                if (string.Equals(args[index], "--preview", StringComparison.OrdinalIgnoreCase) && index + 1 < args.Length)
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Preview.Render(args[index + 1]);
                    return;
                }
            }

            string startupArg = null;
            foreach (string arg in args)
                if (string.Equals(arg, "--startup", StringComparison.OrdinalIgnoreCase)) startupArg = "--startup";

            bool created;
            using (var mutex = new Mutex(true, "AppLibrary.SingleInstance" + (Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR") ?? "").GetHashCode().ToString("x"), out created))
            {
                if (!created)
                {
                    try
                    {
                        using (var handle = EventWaitHandle.OpenExisting("AppLibrary.Show" + (Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR") ?? "").GetHashCode().ToString("x")))
                            handle.Set();
                    }
                    catch { }
                    return;
                }

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "AppLibrary.Show" + (Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR") ?? "").GetHashCode().ToString("x")))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    var form = new MainForm(startupArg);
                    var waiter = new Thread(delegate ()
                    {
                        while (true)
                        {
                            showEvent.WaitOne();
                            try { form.BeginInvoke((Action)form.ForceShow); }
                            catch { }
                        }
                    });
                    waiter.IsBackground = true;
                    waiter.Start();

                    Application.Run(form);
                }
            }
        }
    }
}
