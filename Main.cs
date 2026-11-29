using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AppLibrary
{
    internal sealed class Item
    {
        public string Path;
        public string Name;
        public string Category;
        public bool IsDirectory;
        public string Group = "";
        public long Stamp;
    }

    internal sealed class CategoryRow
    {
        public string Name;
        public int Count;
        public bool IsAll;
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int x, int y) { cx = x; cy = y; }
        }

        [Flags]
        public enum SIIGBF : uint
        {
            RESIZETOFIT = 0x00,
            BIGGERSIZEOK = 0x01,
            MEMORYONLY = 0x02,
            ICONONLY = 0x04,
            THUMBNAILONLY = 0x08,
            INCACHEONLY = 0x10
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            void GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out object ppv);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP
        {
            public int bmType;
            public int bmWidth;
            public int bmHeight;
            public int bmWidthBytes;
            public ushort bmPlanes;
            public ushort bmBitsPixel;
            public IntPtr bmBits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public byte bmiColors;
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int GetObject(IntPtr hObject, int size, ref BITMAP bitmap);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, IntPtr bits, ref BITMAPINFO info, uint usage);

        private static Bitmap BitmapFromHBitmap(IntPtr hbm)
        {
            var bitmap = new BITMAP();
            if (GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), ref bitmap) == 0) return null;
            int width = bitmap.bmWidth;
            int height = bitmap.bmHeight;
            if (width <= 0 || height <= 0) return null;

            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            BitmapData data = result.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                var info = new BITMAPINFO();
                info.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                info.bmiHeader.biWidth = width;
                info.bmiHeader.biHeight = -height;
                info.bmiHeader.biPlanes = 1;
                info.bmiHeader.biBitCount = 32;
                info.bmiHeader.biCompression = 0;
                IntPtr hdc = CreateCompatibleDC(IntPtr.Zero);
                try
                {
                    GetDIBits(hdc, hbm, 0, (uint)height, data.Scan0, ref info, 0);
                }
                finally
                {
                    DeleteDC(hdc);
                }
            }
            finally
            {
                result.UnlockBits(data);
            }
            return result;
        }

        [DllImport("user32.dll")]
        public static extern uint GetDpiForSystem();

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static bool SaveIcon(string shellPath, int size, string destination)
        {
            Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
            object factory;
            SHCreateItemFromParsingName(shellPath, IntPtr.Zero, ref iid, out factory);
            IntPtr hbm = IntPtr.Zero;
            try
            {
                var imageFactory = (IShellItemImageFactory)factory;
                imageFactory.GetImage(new SIZE(size, size), SIIGBF.ICONONLY | SIIGBF.BIGGERSIZEOK, out hbm);
                if (hbm == IntPtr.Zero) return false;
                using (Image source = BitmapFromHBitmap(hbm))
                {
                    if (source == null) return false;
                    using (var square = new Bitmap(size, size))
                    {
                        using (Graphics g = Graphics.FromImage(square))
                        {
                            g.Clear(Color.Transparent);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(source, 0, 0, size, size);
                        }
                        square.Save(destination, ImageFormat.Png);
                    }
                }
                return true;
            }
            finally
            {
                if (hbm != IntPtr.Zero) DeleteObject(hbm);
                if (factory != null && Marshal.IsComObject(factory)) Marshal.ReleaseComObject(factory);
            }
        }
    }

    /// <summary>Tells the shell a file moved, so Explorer repaints at once instead of on its next poll.</summary>
    internal static class Shell
    {
        private const uint SHCNE_CREATE = 0x00000002;
        private const uint SHCNE_DELETE = 0x00000004;
        private const uint SHCNF_PATH = 0x0005; // SHCNF_PATHW: Unicode path
        private const uint SHCNF_FLUSHNOWAIT = 0x2000;
        private const uint SHCNF_FLUSH = 0x1000;
        private const uint SHCNE_RENAMEITEM = 1;
        private const uint SHCNE_UPDATEDIR = 0x1000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(uint eventId, uint flags, string item1, string item2);

        public static void Moved(string from, string to)
        {
            try
            {
                if (!string.IsNullOrEmpty(from) && !string.IsNullOrEmpty(to))
                    SHChangeNotify(Directory.Exists(to) ? 0x00020000u : SHCNE_RENAMEITEM, SHCNF_PATH | SHCNF_FLUSH, from, to);
                foreach (string path in new string[] { from, to })
                    if (!string.IsNullOrEmpty(path))
                        SHChangeNotify(SHCNE_UPDATEDIR, SHCNF_PATH | SHCNF_FLUSHNOWAIT, Path.GetDirectoryName(path), null);
            }
            catch
            {
            }
        }

        public static void Deleted(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path)) SHChangeNotify(SHCNE_DELETE, SHCNF_PATH | SHCNF_FLUSHNOWAIT, path, null);
            }
            catch
            {
            }
        }
    }

    internal sealed class Store
    {
        public readonly string Root;
        public readonly string ItemsDir;
        public readonly string IconDir;
        public readonly string ConfigFile;
        public readonly GroupStore Groups;

        public readonly List<string> Categories = new List<string>();
        public Rectangle LastBounds = Rectangle.Empty;
        public bool LastMaximized;

        private static readonly string[] DefaultCategories = { "常用", "游戏", "工作", "其他" };
        private static readonly char[] Invalid = new char[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' };

        public Store()
        {
            Root = Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR");
            if (string.IsNullOrEmpty(Root)) Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppLibrary");
            ItemsDir = Path.Combine(Root, "items");
            IconDir = Path.Combine(Root, "icons");
            ConfigFile = Path.Combine(Root, "config.json");
            Groups = new GroupStore(Root);
        }

        public void Load()
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(ItemsDir);
            Directory.CreateDirectory(IconDir);

            Groups.Load();
            Categories.Clear();
            try
            {
                if (File.Exists(ConfigFile))
                {
                    var serializer = new JavaScriptSerializer();
                    var root = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(ConfigFile, Encoding.UTF8));
                    if (root != null)
                    {
                        object value;
                        if (root.TryGetValue("categories", out value))
                        {
                            var list = AsArray(value);
                            if (list != null)
                                foreach (object entry in list)
                                    if (entry != null) { string name = Sanitize(Convert.ToString(entry)); if (name.Length > 0 && !Categories.Contains(name)) Categories.Add(name); }
                        }
                        object window;
                        if (root.TryGetValue("window", out window) && window is Dictionary<string, object>)
                        {
                            var map = (Dictionary<string, object>)window;
                            int x = ToInt(map, "x"), y = ToInt(map, "y"), w = ToInt(map, "w"), h = ToInt(map, "h");
                            if (w > 200 && h > 200) LastBounds = new Rectangle(x, y, w, h);
                            object max;
                            if (map.TryGetValue("max", out max)) LastMaximized = Convert.ToBoolean(max);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("读取配置失败", ex);
                try { File.Copy(ConfigFile, ConfigFile + ".damaged-" + DateTime.Now.ToString("yyyyMMddHHmmss"), false); } catch { }
            }

            if (Categories.Count == 0)
                foreach (string name in DefaultCategories) Categories.Add(name);

            // Folders are the source of truth; adopt any that exist on disk.
            foreach (string dir in Directory.GetDirectories(ItemsDir))
            {
                string name = Path.GetFileName(dir);
                if (!Categories.Contains(name)) Categories.Add(name);
            }
            foreach (string name in new List<string>(Categories))
                Directory.CreateDirectory(Path.Combine(ItemsDir, name));
            if (Categories.Count == 0)
            {
                Categories.Add("其他");
                Directory.CreateDirectory(Path.Combine(ItemsDir, "其他"));
            }
            Save();
        }

        public void Save()
        {
            try
            {
                var root = new Dictionary<string, object>();
                root["categories"] = Categories.ToArray();
                var window = new Dictionary<string, object>();
                Rectangle bounds = LastBounds;
                window["x"] = bounds.X;
                window["y"] = bounds.Y;
                window["w"] = bounds.Width;
                window["h"] = bounds.Height;
                window["max"] = LastMaximized;
                root["window"] = window;
                var serializer = new JavaScriptSerializer();
                string temporary = ConfigFile + ".tmp";
                File.WriteAllText(temporary, serializer.Serialize(root), new UTF8Encoding(false));
                if (File.Exists(ConfigFile)) File.Replace(temporary, ConfigFile, ConfigFile + ".bak");
                else File.Move(temporary, ConfigFile);
            }
            catch (Exception ex) { Log("保存配置失败", ex); }
        }

        public static void Log(string action, Exception ex)
        {
            try
            {
                string root = Environment.GetEnvironmentVariable("APP_LIBRARY_DATA_DIR");
                if (string.IsNullOrEmpty(root)) root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AppLibrary");
                Directory.CreateDirectory(root);
                lock (typeof(Store)) { File.AppendAllText(Path.Combine(root, "errors.log"), DateTime.Now.ToString("s") + " " + action + ": " + ex + Environment.NewLine); }
            }
            catch { }
        }

        private static int ToInt(Dictionary<string, object> map, string key)
        {
            object value;
            if (!map.TryGetValue(key, out value) || value == null) return 0;
            try { return Convert.ToInt32(value); }
            catch { return 0; }
        }

        private static List<object> AsArray(object value)
        {
            if (value == null) return null;
            var array = value as object[];
            if (array != null) return new List<object>(array);
            var list = value as ArrayList;
            if (list != null)
            {
                var copy = new List<object>();
                foreach (object entry in list) copy.Add(entry);
                return copy;
            }
            return null;
        }

        public string CategoryDir(string category)
        {
            return Path.Combine(ItemsDir, category);
        }

        public static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            var builder = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (Array.IndexOf(Invalid, c) >= 0 || c < 32) continue;
                builder.Append(c);
            }
            string result = builder.ToString().Trim().TrimEnd('.');
            result = result.Length > 60 ? result.Substring(0, 60).Trim().TrimEnd('.') : result;
            string stem = result.Split('.')[0].ToUpperInvariant();
            if (stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                System.Text.RegularExpressions.Regex.IsMatch(stem, @"^(COM|LPT)[1-9]$")) return "";
            return result;
        }

        public string AddCategory(string rawName)
        {
            string name = Sanitize(rawName);
            if (name.Length == 0) return null;
            foreach (string existing in Categories)
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) return null;
            try { Directory.CreateDirectory(CategoryDir(name)); }
            catch (Exception ex) { Log("创建分类失败", ex); return null; }
            Categories.Add(name);
            Save();
            return name;
        }

        public bool RenameCategory(string oldName, string rawName)
        {
            string name = Sanitize(rawName);
            if (name.Length == 0 || string.Equals(name, oldName, StringComparison.Ordinal)) return false;
            foreach (string existing in Categories)
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                Directory.Move(CategoryDir(oldName), CategoryDir(name));
                try { Groups.RenameCategory(oldName, name, CategoryDir(oldName), CategoryDir(name)); }
                catch { Directory.Move(CategoryDir(name), CategoryDir(oldName)); throw; }
            }
            catch
            {
                return false;
            }
            int index = Categories.IndexOf(oldName);
            if (index >= 0) Categories[index] = name;
            Save();
            return true;
        }

        public bool DeleteCategory(string name)
        {
            if (Categories.Count <= 1) return false;
            string fallback = "其他";
            if (string.Equals(name, fallback, StringComparison.OrdinalIgnoreCase))
            {
                foreach (string candidate in Categories)
                    if (!string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase)) { fallback = candidate; break; }
            }
            try
            {
                Directory.CreateDirectory(CategoryDir(fallback));
                foreach (string file in Directory.GetFileSystemEntries(CategoryDir(name)))
                    MovePath(file, UniquePath(CategoryDir(fallback), Path.GetFileName(file)));
                Directory.Delete(CategoryDir(name), false);
                if (!Categories.Contains(fallback)) Categories.Add(fallback);
            }
            catch
            {
                return false;
            }
            try { Groups.DeleteCategory(name); }
            catch (Exception ex) { Log("清理分类分组信息", ex); }
            Categories.Remove(name);
            Save();
            return true;
        }

        public void MoveCategory(string name, int delta)
        {
            int index = Categories.IndexOf(name);
            int target = index + delta;
            if (index < 0 || target < 0 || target >= Categories.Count) return;
            Categories.RemoveAt(index);
            Categories.Insert(target, name);
            Save();
        }

        public List<Item> ListItems(string category)
        {
            var items = new List<Item>();
            var dirs = new List<string>();
            if (category == null) dirs.AddRange(Directory.GetDirectories(ItemsDir));
            else dirs.Add(CategoryDir(category));

            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                string categoryName = Path.GetFileName(dir);
                foreach (string file in Directory.GetFileSystemEntries(dir))
                {
                    var info = (FileSystemInfo)(Directory.Exists(file) ? (FileSystemInfo)new DirectoryInfo(file) : new FileInfo(file));
                    if ((info.Attributes & FileAttributes.Hidden) != 0) continue;
                    var item = new Item();
                    item.Path = file;
                    item.IsDirectory = Directory.Exists(file);
                    item.Name = item.IsDirectory ? Path.GetFileName(file) : Path.GetFileNameWithoutExtension(file);
                    item.Stamp = info.LastWriteTimeUtc.Ticks;
                    item.Category = categoryName;
                    item.Group = Groups.Get(file);
                    items.Add(item);
                }
            }
            items.Sort(delegate (Item a, Item b)
            {
                int byName = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
                if (byName != 0) return byName;
                return string.Compare(a.Category, b.Category, StringComparison.CurrentCultureIgnoreCase);
            });
            return items;
        }

        public int CountItems(string category)
        {
            string dir = CategoryDir(category);
            if (!Directory.Exists(dir)) return 0;
            int count = 0; foreach (string path in Directory.GetFileSystemEntries(dir)) if ((File.GetAttributes(path) & FileAttributes.Hidden) == 0) count++; return count;
        }

        public static string UniquePath(string dir, string fileName)
        {
            string dest = Path.Combine(dir, fileName);
            if (!File.Exists(dest) && !Directory.Exists(dest)) return dest;
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            for (int index = 2; index < 1000; index++)
            {
                dest = Path.Combine(dir, stem + " (" + index + ")" + ext);
                if (!File.Exists(dest) && !Directory.Exists(dest)) return dest;
            }
            return Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
        }

        public bool IsManaged(string path)
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(ItemsDir) + Path.DirectorySeparatorChar;
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        public static bool Exists(string path) { return File.Exists(path) || Directory.Exists(path); }

        public static void MovePath(string source, string destination)
        {
            if (Directory.Exists(source))
            {
                // Refuse recursive moves into the source itself, including managed data.
                string prefix = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (Path.GetFullPath(destination).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("不能把文件夹移动到它自身里面。");
                Microsoft.VisualBasic.FileIO.FileSystem.MoveDirectory(source, destination);
            }
            else Microsoft.VisualBasic.FileIO.FileSystem.MoveFile(source, destination);
            Shell.Moved(source, destination);
        }

        public string Import(string source, string category, bool copy)
        {
            if (!Exists(source)) throw new FileNotFoundException("原文件已不存在", source);
            string dir = CategoryDir(category);
            Directory.CreateDirectory(dir);
            string dest = UniquePath(dir, Path.GetFileName(source));
            if (copy)
            {
                if (Directory.Exists(source)) Microsoft.VisualBasic.FileIO.FileSystem.CopyDirectory(source, dest);
                else File.Copy(source, dest, false);
            }
            else { MovePath(source, dest); Groups.FileMoved(source, dest); }
            return dest;
        }

        public string MoveItem(string source, string category)
        {
            if (!Exists(source)) throw new FileNotFoundException("原文件已不存在", source);
            string dir = CategoryDir(category);
            Directory.CreateDirectory(dir);
            if (string.Equals(Path.GetDirectoryName(source), Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) return source;
            string dest = UniquePath(dir, Path.GetFileName(source));
            MovePath(source, dest);
            Groups.FileMoved(source, dest);
            return dest;
        }

        public string IconFor(string path)
        {
            try
            {
                var info = new FileInfo(path);
                string key = "v3" + Hash(path) + "-" + info.LastWriteTimeUtc.Ticks.ToString("x");
                string cached = Path.Combine(IconDir, key + ".png");
                if (File.Exists(cached)) return cached;
                string temporary = cached + ".tmp";
                try
                {
                    if (Native.SaveIcon(path, 96, temporary))
                    {
                        if (!File.Exists(cached)) File.Move(temporary, cached);
                        else File.Delete(temporary);
                        return cached;
                    }
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            catch
            {
            }
            return null;
        }

        private static string Hash(string value)
        {
            using (var md5 = MD5.Create())
            {
                byte[] bytes = md5.ComputeHash(Encoding.UTF8.GetBytes(value.ToLowerInvariant()));
                var builder = new StringBuilder();
                for (int index = 0; index < 8; index++) builder.Append(bytes[index].ToString("x2"));
                return builder.ToString();
            }
        }
    }
}
