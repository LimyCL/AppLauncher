using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace AppLibrary
{
    /// <summary>Off-screen renderer used to check the look of dialogs and menus.</summary>
    internal static class Preview
    {
        public static void Render(string directory)
        {
            Directory.CreateDirectory(directory);

            RenderDialog(Path.Combine(directory, "dialog-prompt.png"), "新建分类", "分类名称", "学习资料", true, "确定");
            RenderDialog(Path.Combine(directory, "dialog-confirm.png"), "删除分类", "删除「游戏」？\n里面的快捷方式会移动到其他分类，不会丢。", null, false, "删除");
            RenderMenu(Path.Combine(directory, "menu.png"));
            RenderSettings(Path.Combine(directory, "settings.png"));
        }

        private static void RenderDialog(string path, string title, string message, string initial, bool input, string acceptText)
        {
            using (var dialog = ThemeDialog.CreatePreview(title, message, initial, input, true, acceptText))
            {
                dialog.Show();
                dialog.Location = new Point(-20000, -20000);
                Application.DoEvents();
                Application.DoEvents();
                using (var bitmap = new Bitmap(dialog.Width, dialog.Height))
                {
                    dialog.DrawToBitmap(bitmap, new Rectangle(0, 0, dialog.Width, dialog.Height));
                    bitmap.Save(path, ImageFormat.Png);
                }
                dialog.Close();
            }
        }

        private static void RenderSettings(string path)
        {
            Image logo = null;
            try { logo = Image.FromFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.png")); } catch { }
            using (var form = new SettingsForm(logo, true, delegate { }, delegate { }, delegate { }, delegate { }, delegate { }))
            {
                form.PreviewMode = true;
                form.Show();
                form.Location = new Point(-20000, -20000);
                Application.DoEvents();
                Application.DoEvents();
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height));
                    bitmap.Save(path, ImageFormat.Png);
                }
                form.Close();
            }
        }

        private static void RenderMenu(string path)
        {
            var menu = Menus.New();
            Menus.Item(menu, "打开", null);
            Menus.Item(menu, "打开所在位置", null);
            menu.Items.Add(new ToolStripSeparator());
            var move = Menus.Sub(menu, "移动到分类");
            Menus.Child(move, "常用", null);
            Menus.Item(menu, "重命名", null);
            Menus.Item(menu, "移回桌面", null);
            menu.Items.Add(new ToolStripSeparator());
            Menus.Danger(menu, "移到回收站", null);

            menu.Show(new Point(-20000, -20000));
            Application.DoEvents();
            Application.DoEvents();
            using (var bitmap = new Bitmap(menu.Width, menu.Height))
            {
                menu.DrawToBitmap(bitmap, new Rectangle(0, 0, menu.Width, menu.Height));
                bitmap.Save(path, ImageFormat.Png);
            }
            menu.Close();
        }
    }
}
