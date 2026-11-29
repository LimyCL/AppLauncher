using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppLibrary
{
    internal sealed class MenuStyle
    {
        public string Glyph;
        public string Hint;
        public bool Danger;
    }

    internal sealed class RoundedContextMenu : ContextMenuStrip
    {
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style &= ~0x00800000;
                cp.ExStyle &= ~(0x00000100 | 0x00020000 | 0x00000001);
                cp.ClassStyle &= ~0x00020000;
                return cp;
            }
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Menus.Round(this); }
    }

    internal sealed class RoundedDropDown : ToolStripDropDownMenu
    {
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style &= ~0x00800000;
                cp.ExStyle &= ~(0x00000100 | 0x00020000 | 0x00000001);
                cp.ClassStyle &= ~0x00020000;
                return cp;
            }
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Menus.Round(this); }
    }

    internal sealed class ThemedMenuItem : ToolStripMenuItem
    {
        public ThemedMenuItem(string text) : base(text)
        {
            Font = Menus.MenuFont;
            Padding = new Padding(Theme.S(8), Theme.S(9), Theme.S(8), Theme.S(9));
            Margin = Padding.Empty;
            ForeColor = Theme.Ink;
        }
        public override Size GetPreferredSize(Size constrainingSize)
        {
            MenuStyle style = Tag as MenuStyle;
            int hint = style == null || string.IsNullOrEmpty(style.Hint) ? 0 : Theme.S(40);
            return new Size(Math.Max(Theme.S(208), TextRenderer.MeasureText(Text, Font).Width + Theme.S(68) + hint), Theme.S(38));
        }
    }

    internal sealed class ThemedRenderer : ToolStripProfessionalRenderer
    {
        public ThemedRenderer() { RoundedEdges = false; }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Color.White);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Draw.Setup(e.Graphics);
            Draw.Stroke(e.Graphics, new RectangleF(0.5f, 0.5f, e.ToolStrip.Width - 1f, e.ToolStrip.Height - 1f), Theme.S(12), Color.FromArgb(218, 225, 237), 1f);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Draw.Setup(e.Graphics);
            MenuStyle style = e.Item.Tag as MenuStyle;
            bool danger = style != null && style.Danger;
            bool hot = e.Item.Enabled && (e.Item.Selected || e.Item.Pressed);
            if (hot)
                Draw.Fill(e.Graphics, new RectangleF(Theme.S(5), Theme.S(1), e.Item.Width - Theme.S(10), e.Item.Height - Theme.S(2)), Theme.S(8), danger ? Color.FromArgb(255, 238, 239) : Theme.AccentSoft);
            Color ink = !e.Item.Enabled ? Theme.Faint : danger ? Color.FromArgb(205, 64, 77) : hot ? Theme.Accent : Theme.Dim;
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            string glyph = item != null && item.Checked ? "check" : style == null ? "folder" : style.Glyph;
            DrawGlyph(e.Graphics, glyph, new RectangleF(Theme.S(15), (e.Item.Height - Theme.S(16)) / 2f, Theme.S(16), Theme.S(16)), ink);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            MenuStyle style = e.Item.Tag as MenuStyle;
            bool danger = style != null && style.Danger;
            Color ink = !e.Item.Enabled ? Theme.Faint : danger ? Color.FromArgb(205, 64, 77) : e.Item.Selected ? Theme.Accent : Theme.Ink;
            int reserve = style != null && !string.IsNullOrEmpty(style.Hint) ? Theme.S(50) : Theme.S(20);
            Draw.Text(e.Graphics, e.Item.Text, Menus.MenuFont, new RectangleF(Theme.S(44), 0, Math.Max(1, e.Item.Width - Theme.S(44) - reserve), e.Item.Height), ink, StringAlignment.Near, true);
            if (style != null && !string.IsNullOrEmpty(style.Hint))
                Draw.Text(e.Graphics, style.Hint, Menus.HintFont, new RectangleF(0, 0, e.Item.Width - Theme.S(17), e.Item.Height), e.Item.Enabled ? Theme.Dim : Theme.Faint, StringAlignment.Far, false);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.BorderSoft))
                e.Graphics.DrawLine(pen, Theme.S(13), e.Item.Height / 2, e.Item.Width - Theme.S(13), e.Item.Height / 2);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Draw.Setup(e.Graphics);
            float x = e.Item.Width - Theme.S(20), y = e.Item.Height / 2f;
            using (var pen = new Pen(e.Item.Enabled ? Theme.Dim : Theme.Faint, Theme.S(1)))
                e.Graphics.DrawLines(pen, new PointF[] { new PointF(x, y - Theme.S(4)), new PointF(x + Theme.S(4), y), new PointF(x, y + Theme.S(4)) });
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

        private static void DrawGlyph(Graphics g, string glyph, RectangleF box, Color color)
        {
            var state = g.Save(); g.TranslateTransform(box.X, box.Y); g.ScaleTransform(box.Width / 16f, box.Height / 16f);
            using (var pen = new Pen(color, 1.45f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                switch (glyph)
                {
                    case "add": g.DrawLine(pen, 8, 3, 8, 13); g.DrawLine(pen, 3, 8, 13, 8); break;
                    case "rename":
                        g.DrawLines(pen, new PointF[] { new PointF(3, 11), new PointF(3, 14), new PointF(6, 14), new PointF(14, 6), new PointF(11, 3), new PointF(3, 11) }); g.DrawLine(pen, 9, 5, 12, 8); break;
                    case "delete":
                        g.DrawLine(pen, 2, 4, 14, 4); g.DrawLine(pen, 6, 2, 10, 2); g.DrawLines(pen, new PointF[] { new PointF(4, 6), new PointF(5, 14), new PointF(11, 14), new PointF(12, 6) }); g.DrawLine(pen, 7, 7, 7, 11); g.DrawLine(pen, 9, 7, 9, 11); break;
                    case "up": case "down":
                        bool up = glyph == "up"; float tip = up ? 3 : 13, tail = up ? 13 : 3, wing = up ? 7 : 9;
                        g.DrawLine(pen, 8, tail, 8, tip); g.DrawLines(pen, new PointF[] { new PointF(4, wing), new PointF(8, tip), new PointF(12, wing) }); break;
                    case "open":
                        g.DrawLines(pen, new PointF[] { new PointF(7, 3), new PointF(2, 3), new PointF(2, 14), new PointF(13, 14), new PointF(13, 9) }); g.DrawLine(pen, 7, 9, 14, 2); g.DrawLine(pen, 9, 2, 14, 2); g.DrawLine(pen, 14, 2, 14, 7); break;
                    case "desktop":
                        g.DrawRectangle(pen, 1, 2, 14, 10); g.DrawLine(pen, 8, 12, 8, 15); g.DrawLine(pen, 5, 15, 11, 15); break;
                    case "move":
                        g.DrawLine(pen, 2, 5, 13, 5); g.DrawLines(pen, new PointF[] { new PointF(10, 2), new PointF(13, 5), new PointF(10, 8) });
                        g.DrawLine(pen, 14, 12, 3, 12); g.DrawLines(pen, new PointF[] { new PointF(6, 9), new PointF(3, 12), new PointF(6, 15) }); break;
                    case "check": g.DrawLines(pen, new PointF[] { new PointF(3, 8), new PointF(6, 11), new PointF(13, 4) }); break;
                    case "power": g.DrawArc(pen, 2, 2, 12, 12, -50, 280); g.DrawLine(pen, 8, 1, 8, 7); break;
                    default:
                        g.DrawLines(pen, new PointF[] { new PointF(2, 4), new PointF(2, 13), new PointF(14, 13), new PointF(14, 5), new PointF(8, 5), new PointF(6, 3), new PointF(2, 3), new PointF(2, 4) }); break;
                }
            }
            g.Restore(state);
        }
    }

    internal static class Menus
    {
        internal static readonly Font MenuFont = new Font("Microsoft YaHei UI", 9.5F);
        internal static readonly Font HintFont = new Font("Microsoft YaHei UI", 8.5F);
        internal static void Round(Control popup)
        {
            if (popup.Width < 2 || popup.Height < 2) return;
            using (var path = Draw.RoundRect(new RectangleF(0, 0, popup.Width, popup.Height), Theme.S(12)))
            {
                Region old = popup.Region; popup.Region = new Region(path); if (old != null) old.Dispose();
            }
        }
        private static void Configure(ToolStripDropDownMenu menu)
        {
            menu.Renderer = new ThemedRenderer(); menu.Font = MenuFont;
            menu.BackColor = Color.White; menu.ForeColor = Theme.Ink;
            menu.ShowImageMargin = false; menu.ShowCheckMargin = false;
            menu.Padding = new Padding(Theme.S(6), Theme.S(7), Theme.S(6), Theme.S(7));
            menu.MinimumSize = new Size(Theme.S(220), 0); menu.DropShadowEnabled = false;
            menu.Opened += delegate { Round(menu); };
        }
        public static ContextMenuStrip New()
        {
            var menu = new RoundedContextMenu(); Configure(menu);
            menu.Closed += delegate
            {
                try { menu.BeginInvoke((Action)delegate { menu.Dispose(); }); }
                catch (InvalidOperationException) { menu.Dispose(); }
            };
            return menu;
        }
        private static ThemedMenuItem Make(string text, EventHandler click)
        {
            var item = new ThemedMenuItem(text); var style = new MenuStyle { Glyph = "folder" };
            switch (text)
            {
                case "新建分类": case "新建分组": case "新建分组并移入": style.Glyph = "add"; break;
                case "重命名": style.Glyph = "rename"; style.Hint = "F2"; break;
                case "重命名分类": case "重命名分组": style.Glyph = "rename"; break;
                case "删除": case "删除分类": case "删除分组": case "移到回收站": style.Glyph = "delete"; break;
                case "上移": style.Glyph = "up"; break;
                case "下移": style.Glyph = "down"; break;
                case "打开": style.Glyph = "open"; style.Hint = "Enter"; break;
                case "移回桌面": case "在桌面创建快捷方式": style.Glyph = "desktop"; break;
                case "移动到分类": case "移动到分组": style.Glyph = "move"; break;
                case "退出": case "开机自动启动": style.Glyph = "power"; break;
            }
            item.Tag = style; if (click != null) item.Click += click; return item;
        }
        public static ToolStripMenuItem Item(ContextMenuStrip menu, string text, EventHandler click)
        {
            var item = Make(text, click); menu.Items.Add(item); return item;
        }
        public static ToolStripMenuItem Danger(ContextMenuStrip menu, string text, EventHandler click)
        {
            var item = Item(menu, text, click); ((MenuStyle)item.Tag).Danger = true;
            item.ForeColor = Color.FromArgb(205, 64, 77); return item;
        }
        public static ToolStripMenuItem Sub(ContextMenuStrip menu, string text)
        {
            var item = Make(text, null); var dropDown = new RoundedDropDown(); Configure(dropDown);
            item.DropDown = dropDown; menu.Items.Add(item); return item;
        }
        public static ToolStripMenuItem Child(ToolStripMenuItem parent, string text, EventHandler click)
        {
            var item = Make(text, click); parent.DropDownItems.Add(item); return item;
        }
    }

    internal sealed class SettingsForm : Form
    {
        private sealed class Row
        {
            public string Title;
            public string Hint;
            public bool Toggle;
            public bool On;
            public bool Danger;
            public bool Quits;
            public Action Click;
            public Func<bool, bool> ChangeSetting;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly Image logo;
        private readonly Action<bool> onToggle;
        private int hover = -1;
        internal bool PreviewMode;
        private int rowTop;
        private int rowHeight;

        public SettingsForm(Image logoImage, bool autoStart, Action<bool> onAutoStart,
            Action desktopShortcut, Action pinHint, Action openData, Action quit, DesktopShortcuts shortcuts = null)
        {
            logo = logoImage;
            onToggle = onAutoStart;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            ClientSize = new Size(Theme.S(440), Theme.S(shortcuts == null ? 392 : 484));
            Region = new Region(Draw.RoundRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), Theme.S(12)));
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 9F);

            rowTop = Theme.S(104);
            rowHeight = Theme.S(46);

            Add("开机自动启动", "登录 Windows 后在任务栏待命", true, autoStart, null);
            if (shortcuts != null)
            {
                foreach (bool shared in new bool[] { false, true })
                {
                    bool common = shared;
                    Add(common ? "也收回公共桌面的重复图标" : "收回个人桌面的重复图标",
                        common ? "公共桌面的调整对这台电脑上的所有用户生效" : "更新后重建的同名、同启动方式快捷方式会自动收回",
                        true, shortcuts.Enabled(common), null);
                    rows[rows.Count - 1].ChangeSetting = delegate(bool value)
                    {
                        try { shortcuts.Enable(common, value); }
                        catch (Exception ex) { ThemeDialog.Info(this, "设置失败", ex.Message); }
                        return shortcuts.Enabled(common);
                    };
                }
            }
            Add("在桌面创建快捷方式", null, false, false, desktopShortcut);
            Add("固定到任务栏", "右键任务栏上的图标即可固定", false, false, pinHint);
            Add("打开数据文件夹", "快捷方式就存在这个目录里", false, false, openData);
            Add("退出应用", null, false, false, quit);
            rows[rows.Count - 1].Danger = true;
            rows[rows.Count - 1].Quits = true;

            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };
        }

        private void Add(string title, string hint, bool toggle, bool on, Action click)
        {
            var row = new Row();
            row.Title = title;
            row.Hint = hint;
            row.Toggle = toggle;
            row.On = on;
            row.Click = click;
            rows.Add(row);
        }

        protected override bool ShowWithoutActivation
        {
            get { return PreviewMode; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int WM_NCLBUTTONDBLCLK = 0x00A3;
            const int HTCAPTION = 2;
            if (m.Msg == WM_NCLBUTTONDBLCLK) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt32() == 1)
                {
                    int x = (short)(m.LParam.ToInt32() & 0xFFFF);
                    int y = (short)((m.LParam.ToInt32() >> 16) & 0xFFFF);
                    Point client = PointToClient(new Point(x, y));
                    bool onClose = client.X >= ClientSize.Width - Theme.S(54) && client.Y <= Theme.S(50);
                    if (client.Y < Theme.S(88) && !onClose) { m.Result = (IntPtr)HTCAPTION; }
                }
                return;
            }
            base.WndProc(ref m);
        }

        private int RowAt(Point point)
        {
            int offset = point.Y - rowTop;
            if (offset < 0) return -1;
            int index = offset / rowHeight;
            return index >= 0 && index < rows.Count ? index : -1;
        }

        private Rectangle RowRect(int index)
        {
            return new Rectangle(Theme.S(8), rowTop + index * rowHeight - Theme.S(2),
                ClientSize.Width - Theme.S(16), rowHeight);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = RowAt(e.Location);
            if (index == hover) return;
            int previous = hover;
            hover = index;
            if (previous >= 0 && previous < rows.Count) Invalidate(RowRect(previous));
            if (hover >= 0 && hover < rows.Count) Invalidate(RowRect(hover));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover < 0) return;
            int previous = hover;
            hover = -1;
            if (previous < rows.Count) Invalidate(RowRect(previous));
        }


        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            if (e.X >= ClientSize.Width - Theme.S(46) && e.Y <= Theme.S(44))
            {
                Close();
                return;
            }

            int index = RowAt(e.Location);
            if (index < 0) return;
            var row = rows[index];
            if (row.Toggle)
            {
                if (row.ChangeSetting != null) { row.On = row.ChangeSetting(!row.On); Invalidate(); return; }
                row.On = !row.On;
                Invalidate();
                if (onToggle != null) onToggle(row.On);
                row.On = System.IO.File.Exists(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "应用库.lnk"));
                return;
            }
            if (row.Quits) Close();
            if (row.Click != null) row.Click();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var g = e.Graphics;
            var frame = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f);
            Draw.Fill(g, frame, Theme.S(12), Color.White);
            Draw.Stroke(g, frame, Theme.S(12), Theme.Border, 1f);

            int logoSize = Theme.S(46);
            var logoRect = new RectangleF(Theme.S(24), Theme.S(24), logoSize, logoSize);
            Draw.Fill(g, logoRect, Theme.S(14), Theme.Accent);
            for (int r = 0; r < 2; r++) for (int c = 0; c < 2; c++)
                Draw.Fill(g, new RectangleF(Theme.S(37 + c * 12), Theme.S(37 + r * 12), Theme.S(8), Theme.S(8)), Theme.S(2), Color.White);

            using (var font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold))
                Draw.Text(g, "应用库", font, new RectangleF(Theme.S(84), Theme.S(28), ClientSize.Width - Theme.S(140), Theme.S(24)), Theme.Ink, StringAlignment.Near, false);
            using (var font = new Font("Microsoft YaHei UI", 8F))
                Draw.Text(g, "桌面收纳 · 文件整理", font, new RectangleF(Theme.S(84), Theme.S(52), ClientSize.Width - Theme.S(140), Theme.S(18)), Theme.Dim, StringAlignment.Near, false);

            var closeRect = new RectangleF(ClientSize.Width - Theme.S(46), Theme.S(16), Theme.S(28), Theme.S(28));
            using (var brush = new SolidBrush(Theme.Faint))
            using (var font = new Font("Microsoft YaHei UI", 11F))
            using (var format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                g.DrawString("✕", font, brush, closeRect, format);
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                int top = rowTop + i * rowHeight;
                var rect = new RectangleF(Theme.S(12), top + Theme.S(3), ClientSize.Width - Theme.S(24), rowHeight - Theme.S(6));

                if (i == hover) Draw.Fill(g, rect, Theme.S(8), Theme.Mix(Theme.Hover, Theme.AccentSoft, 0.35f));

                Color titleColor = row.Danger ? Color.FromArgb(198, 62, 62) : Theme.Ink;
                if (row.Hint == null)
                {
                    using (var font = new Font("Microsoft YaHei UI", 9.5F))
                        Draw.Text(g, row.Title, font, new RectangleF(rect.X + Theme.S(14), rect.Y, rect.Width - Theme.S(90), rect.Height), titleColor, StringAlignment.Near, true);
                }
                else
                {
                    using (var font = new Font("Microsoft YaHei UI", 9.5F))
                        Draw.Text(g, row.Title, font, new RectangleF(rect.X + Theme.S(14), rect.Y + Theme.S(5), rect.Width - Theme.S(90), Theme.S(22)), titleColor, StringAlignment.Near, true);
                    using (var font = new Font("Microsoft YaHei UI", 8F))
                        Draw.Text(g, row.Hint, font, new RectangleF(rect.X + Theme.S(14), rect.Y + Theme.S(25), rect.Width - Theme.S(90), Theme.S(16)), Theme.Faint, StringAlignment.Near, true);
                }

                if (row.Toggle)
                {
                    float w = Theme.S(40), h = Theme.S(22);
                    float x = rect.Right - w - Theme.S(14);
                    float y = rect.Y + (rect.Height - h) / 2f;
                    var track = new RectangleF(x, y, w, h);
                    Draw.Fill(g, track, h / 2f, row.On ? Theme.Accent : Color.FromArgb(222, 225, 232));
                    float knob = h - Theme.S(4);
                    float kx = row.On ? x + w - knob - Theme.S(2) : x + Theme.S(2);
                    Draw.Fill(g, new RectangleF(kx, y + Theme.S(2), knob, knob), knob / 2f, Color.White);
                }
                else
                {
                    using (var font = new Font("Microsoft YaHei UI", 11F))
                        Draw.Text(g, "›", font, new RectangleF(rect.Right - Theme.S(34), rect.Y, Theme.S(24), rect.Height), Theme.Faint, StringAlignment.Far, false);
                }
            }

            using (var font = new Font("Microsoft YaHei UI", 7.5F))
                Draw.Text(g, "数据目录：" + Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + "\\AppLibrary",
                    font, new RectangleF(Theme.S(24), ClientSize.Height - Theme.S(28), ClientSize.Width - Theme.S(48), Theme.S(16)),
                    Theme.Faint, StringAlignment.Near, true);
        }
    }
    internal sealed class ThemeDialog : Form
    {
        private readonly bool hasInput;
        private readonly bool hasCancel;
        private readonly TextBox inputBox;
        private readonly string promptText;

        private string result;

        private ThemeDialog(string title, string message, string initial, bool input, bool cancel, string acceptText)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;

            Text = title;
            promptText = message;
            hasInput = input;
            hasCancel = cancel;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 9F);

            int width = Theme.S(430);
            int measured = TextRenderer.MeasureText(message ?? "", Font, new Size(width - Theme.S(48), 0), TextFormatFlags.WordBreak).Height;
            int height = input ? Theme.S(212) : Math.Min(Theme.S(540), Math.Max(Theme.S(176), measured + Theme.S(120)));
            ClientSize = new Size(width, height);
            Region = new Region(Draw.RoundRect(new RectangleF(0, 0, width, height), Theme.S(12)));

            var body = new Label();
            body.Text = message;
            body.AutoSize = false;
            body.SetBounds(Theme.S(24), Theme.S(52), width - Theme.S(48), input ? Theme.S(26) : height - Theme.S(116));
            body.ForeColor = Theme.Dim;
            body.BackColor = Color.White;
            Controls.Add(body);

            if (input)
            {
                var field = new SearchField();
                field.ShowIcon = false;
                field.SetBounds(Theme.S(24), Theme.S(80), width - Theme.S(48), Theme.S(40));
                field.Value = initial ?? "";
                Controls.Add(field);
                inputBox = field.InputBox;
                inputBox.Font = new Font("Microsoft YaHei UI", 10F);
            }

            int buttonY = height - Theme.S(58);
            if (cancel)
            {
                var cancelButton = new SoftButton();
                cancelButton.Text = "取消";
                cancelButton.SetBounds(width - Theme.S(24) - Theme.S(88), buttonY, Theme.S(88), Theme.S(34));
                cancelButton.Click += delegate { CloseWith(null); };
                Controls.Add(cancelButton);
            }

            var okButton = new SoftButton();
            okButton.Text = string.IsNullOrEmpty(acceptText) ? (cancel ? "确定" : "好的") : acceptText;
            okButton.Emphasized = true;
            okButton.Danger = okButton.Text.StartsWith("删除") || okButton.Text == "移到回收站";
            okButton.SetBounds(width - Theme.S(24) - Theme.S(88) - (cancel ? Theme.S(96) : 0), buttonY, Theme.S(88), Theme.S(34));
            okButton.Click += delegate { Accept(); };
            Controls.Add(okButton);

            AcceptButton = null;
            KeyDown += delegate (object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { e.Handled = true; CloseWith(null); }
                else if (e.KeyCode == Keys.Enter) { e.Handled = true; Accept(); }
            };
        }

        private void Accept()
        {
            if (hasInput)
            {
                string text = inputBox == null ? "" : inputBox.Text.Trim();
                if (text.Length == 0) return;
                CloseWith(text);
                return;
            }
            CloseWith("");
        }

        private void CloseWith(string value)
        {
            result = value;
            DialogResult = value == null && hasCancel ? DialogResult.Cancel : DialogResult.OK;
            Close();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int WM_NCLBUTTONDBLCLK = 0x00A3;
            const int HTCAPTION = 2;
            if (m.Msg == WM_NCLBUTTONDBLCLK) { m.Result = IntPtr.Zero; return; }
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                if (m.Result.ToInt32() == 1)
                {
                    Point screen = new Point((short)(m.LParam.ToInt32() & 0xFFFF), (short)((m.LParam.ToInt32() >> 16) & 0xFFFF));
                    Point client = PointToClient(screen);
                    bool onClose = client.X >= ClientSize.Width - Theme.S(54) && client.Y <= Theme.S(50);
                    if (client.Y < Theme.S(46) && !onClose)
                    {
                        m.Result = (IntPtr)HTCAPTION;
                        return;
                    }
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Draw.Setup(e.Graphics);
            var rect = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f);
            Draw.Fill(e.Graphics, rect, Theme.S(12), Color.White);
            Draw.Stroke(e.Graphics, rect, Theme.S(12), Theme.Border, 1f);

            var titleRect = new RectangleF(Theme.S(24), Theme.S(18), ClientSize.Width - Theme.S(80), Theme.S(28));
            using (var brush = new SolidBrush(Theme.Ink))
            using (var font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold))
                e.Graphics.DrawString(Text, font, brush, titleRect);

            var closeRect = new RectangleF(ClientSize.Width - Theme.S(48), Theme.S(16), Theme.S(28), Theme.S(28));
            using (var brush = new SolidBrush(Theme.Faint))
            using (var font = new Font("Microsoft YaHei UI", 11F))
            using (var format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                e.Graphics.DrawString("✕", font, brush, closeRect, format);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.X >= ClientSize.Width - Theme.S(48) && e.Y <= Theme.S(44)) CloseWith(null);
        }

        internal bool PreviewMode;

        public static ThemeDialog CreatePreview(string title, string message, string initial, bool input, bool cancel, string acceptText)
        {
            var dialog = new ThemeDialog(title, message, initial, input, cancel, acceptText);
            dialog.PreviewMode = true;
            return dialog;
        }

        protected override bool ShowWithoutActivation
        {
            get { return PreviewMode; }
        }

        // ------------------------------------------------------------- factories

        public static string Prompt(IWin32Window owner, string title, string label, string initial)
        {
            using (var dialog = new ThemeDialog(title, label, initial, true, true, "确定"))
            {
                dialog.ShowDialog(owner);
                return dialog.result;
            }
        }

        public static bool Confirm(IWin32Window owner, string title, string message, string accept)
        {
            using (var dialog = new ThemeDialog(title, message, null, false, true, accept))
            {
                dialog.ShowDialog(owner);
                return dialog.result != null;
            }
        }

        public static void Info(IWin32Window owner, string title, string message)
        {
            using (var dialog = new ThemeDialog(title, message, null, false, false, "好的"))
                dialog.ShowDialog(owner);
        }
    }
}
