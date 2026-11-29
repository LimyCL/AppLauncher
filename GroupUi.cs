using System;
using System.Drawing;
using System.Windows.Forms;

namespace AppLibrary
{
    internal sealed partial class MainForm
    {
        private void RefreshGroups(string scrollTo)
        {
            foreach (Item item in allItems) item.Group = store.Groups.Get(item.Path);
            ReloadItems(false);
            if (scrollTo != null) grid.ScrollToGroup(scrollTo);
        }
        private void CreateGroup(bool moveSelection)
        {
            if (transferring || currentCategory == null) return;
            string category = currentCategory;
            string[] paths = moveSelection ? grid.SelectedPaths() : new string[0];
            string typed = ThemeDialog.Prompt(this, "新建分组", "为「" + category + "」里的软件分区命名，例如：西门子、三菱", "");
            if (typed == null) return;
            try
            {
                string group = store.Groups.Add(category, typed);
                if (paths.Length > 0) store.Groups.Assign(paths, category, group);
                RefreshGroups(group);
            }
            catch (Exception ex) { Store.Log("新建分组", ex); ThemeDialog.Info(this, "新建分组失败", ex.Message); }
        }
        private void AssignGroup(string group)
        {
            if (transferring || currentCategory == null) return;
            try { store.Groups.Assign(grid.SelectedPaths(), currentCategory, group); RefreshGroups(group); }
            catch (Exception ex) { Store.Log("移入分组", ex); ThemeDialog.Info(this, "移入分组失败", ex.Message); }
        }
        private void ShowGridMenu(Point location)
        {
            if (transferring) return;
            if (grid.ItemIndexAt(location) >= 0) { ShowItemMenu(location); return; }
            if (currentCategory != null) ShowGroupMenu(grid.GroupAt(location), location);
        }
        private void ShowGroupMenu(string group, Point location)
        {
            if (transferring || currentCategory == null) return;
            var menu = Menus.New();
            Menus.Item(menu, "新建分组", delegate { CreateGroup(false); });
            if (!string.IsNullOrEmpty(group))
            {
                Menus.Item(menu, "重命名分组", delegate
                {
                    string name = ThemeDialog.Prompt(this, "重命名分组", "分组名称", group);
                    if (name == null) return;
                    try { store.Groups.Rename(currentCategory, group, name); RefreshGroups(name.Trim()); }
                    catch (Exception ex) { ThemeDialog.Info(this, "重命名失败", ex.Message); }
                });
                menu.Items.Add(new ToolStripSeparator());
                var list = store.Groups.Names(currentCategory);
                var up = Menus.Item(menu, "上移", delegate { MoveGroup(group, -1); });
                var down = Menus.Item(menu, "下移", delegate { MoveGroup(group, 1); });
                up.Enabled = list.IndexOf(group) > 0; down.Enabled = list.IndexOf(group) < list.Count - 1;
                menu.Items.Add(new ToolStripSeparator());
                Menus.Danger(menu, "删除分组", delegate
                {
                    if (!ThemeDialog.Confirm(this, "删除分组", "删除「" + group + "」分组？里面的项目会回到“未分组”，文件不会被删除。", "删除分组")) return;
                    try { store.Groups.Delete(currentCategory, group); RefreshGroups(null); }
                    catch (Exception ex) { ThemeDialog.Info(this, "删除分组失败", ex.Message); }
                });
            }
            menu.Show(grid, location);
        }
        private void MoveGroup(string group, int delta)
        {
            try { store.Groups.Move(currentCategory, group, delta); RefreshGroups(group); }
            catch (Exception ex) { ThemeDialog.Info(this, "调整分组失败", ex.Message); }
        }
    }
}
