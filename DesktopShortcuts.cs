using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;

namespace AppLibrary
{
    internal sealed class DesktopPreferences
    {
        public bool Personal;
        public bool Shared;
        public Dictionary<string, string> Keep = new Dictionary<string, string>();
    }

    internal sealed class DesktopShortcuts : IDisposable
    {
        private readonly string items, archive, config, personal, shared;
        private DesktopPreferences options = new DesktopPreferences();
        private readonly object gate = new object();
        private volatile bool stopped;
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private Thread worker;
        private readonly Dictionary<string, string> observed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> failed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal DesktopShortcuts(string root, string personal, string shared)
        {
            items = Path.Combine(root, "items");
            archive = Path.Combine(root, "收回的桌面快捷方式");
            config = Path.Combine(root, "desktop-shortcuts.json");
            this.personal = personal; this.shared = shared;
            if (File.Exists(config))
            {
                try { options = new JavaScriptSerializer().Deserialize<DesktopPreferences>(File.ReadAllText(config)); if (options == null || options.Keep == null) throw new InvalidDataException(); }
                catch (Exception ex) { Store.Log("读取桌面收纳设置", ex); options = new DesktopPreferences { Personal = false }; }
            }
        }
        internal bool Enabled(bool common) { lock (gate) return common ? options.Shared : options.Personal; }
        internal void Enable(bool common, bool value)
        {
            lock (gate)
            {
                bool old = Enabled(common);
                if (common) options.Shared = value; else options.Personal = value;
                try { Save(); } catch { if (common) options.Shared = old; else options.Personal = old; throw; }
            }
            wake.Set();
        }
        private void Save()
        {
            File.WriteAllText(config + ".tmp", new JavaScriptSerializer().Serialize(options));
            if (File.Exists(config)) File.Replace(config + ".tmp", config, config + ".bak"); else File.Move(config + ".tmp", config);
        }
        internal void KeepCopies(string[] paths)
        {
            lock (gate)
            {
                bool dirty = false;
                foreach (string folder in new string[] { personal, shared })
                {
                    if (!Directory.Exists(folder)) continue;
                    foreach (string path in paths)
                    {
                        if (!IsLink(path)) continue;
                        string dest = Path.Combine(folder, Path.GetFileName(path));
                        if (!File.Exists(dest)) continue;
                        options.Keep[dest] = Stamp(dest); dirty = true;
                    }
                }
                if (dirty) Save();
            }
        }
        internal void Start()
        {
            worker = new Thread(delegate()
            {
                try
                {
                    do
                    {
                        try { if (!stopped) Scan(); } catch (Exception ex) { Store.Log("扫描桌面快捷方式", ex); }
                    } while (!stopped && !WaitForStop());
                }
                finally { wake.Dispose(); }
            });
            worker.IsBackground = true; worker.SetApartmentState(ApartmentState.STA); worker.Start();
        }
        private bool WaitForStop() { wake.WaitOne(5000); return stopped; }
        public void Dispose() { stopped = true; if (worker == null) wake.Dispose(); else try { wake.Set(); } catch (ObjectDisposedException) { } }
        private static bool IsLink(string path) { return string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase); }
        private static string Stamp(string path)
        {
            var f = new FileInfo(path);
            return f.CreationTimeUtc.Ticks + "/" + f.LastWriteTimeUtc.Ticks + "/" + f.Length;
        }
        internal void Scan()
        {
            if (!Enabled(false) && !Enabled(true)) return;
            var candidates = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (string category in Directory.GetDirectories(items))
            {
                foreach (string link in Directory.GetFiles(category, "*.lnk"))
                {
                    if (!IsLink(link)) continue;
                    string name = Path.GetFileName(link);
                    List<string> list;
                    if (!candidates.TryGetValue(name, out list)) candidates[name] = list = new List<string>();
                    list.Add(link);
                }
            }
            var next = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (bool common in new bool[] { false, true })
            {
                string folder = common ? shared : personal;
                if (!Enabled(common) || !Directory.Exists(folder)) continue;
                foreach (string path in Directory.GetFiles(folder, "*.lnk"))
                {
                    if (stopped) return;
                    List<string> list;
                    if (!candidates.TryGetValue(Path.GetFileName(path), out list)) continue;
                    try
                    {
                        string stamp = Stamp(path);
                        string previous;
                        next[path] = stamp;
                        if (!observed.TryGetValue(path, out previous) || previous != stamp) continue;
                        lock (gate) { if (options.Keep.TryGetValue(path, out previous) && previous == stamp) continue; }
                        foreach (string match in list)
                            if (Collect(path, match, stamp, common, list.Count == 1)) { failed.Remove(path); break; }
                    }
                    catch (Exception ex)
                    {
                        string previous;
                        if (!failed.TryGetValue(path, out previous) || previous != ex.Message) Store.Log("收回 " + path, ex);
                        failed[path] = ex.Message;
                    }
                }
            }
            observed.Clear(); foreach (var entry in next) observed.Add(entry.Key, entry.Value);
        }
        private bool Collect(string source, string library, string stamp, bool common, bool unique)
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0 || (File.GetAttributes(library) & FileAttributes.ReparsePoint) != 0) return false;
            using (var desktopFile = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var libraryFile = File.Open(library, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            {
                if (Stamp(source) != stamp || desktopFile.Length < 76 || libraryFile.Length < 76) return false;
                // A link requesting elevation is a different launch action.
                desktopFile.Position = libraryFile.Position = 21;
                if ((desktopFile.ReadByte() & 32) != (libraryFile.ReadByte() & 32)) return false;
                string[] a = ReadLink(source), b = ReadLink(library);
                if (a == null || b == null || !File.Exists(a[0])) return false;
                bool identical = string.Equals(a[0], b[0], StringComparison.OrdinalIgnoreCase)
                    && a[1] == b[1] && string.Equals(a[2], b[2], StringComparison.OrdinalIgnoreCase) && a[3] == b[3];
                if (!identical && !(unique && !File.Exists(b[0]) && SameProgramName(a[0], b[0]))) return false;
                lock (gate)
                {
                    string kept;
                    if (stopped || !Enabled(common) || (options.Keep.TryGetValue(source, out kept) && kept == stamp)) return false;
                    string folder = Path.Combine(archive, common ? "公共桌面" : "个人桌面");
                    Directory.CreateDirectory(folder);
                    if (!identical)
                    {
                        string temporary = Path.Combine(Path.GetDirectoryName(library), Guid.NewGuid().ToString("N") + ".tmp");
                        try
                        {
                            File.Copy(source, temporary);
                            File.Replace(temporary, library, Store.UniquePath(folder, "旧版-" + Path.GetFileName(library)));
                        }
                        finally { if (File.Exists(temporary)) File.Delete(temporary); }
                    }
                    string dest = Store.UniquePath(folder, Path.GetFileName(source));
                    File.Move(source, dest);
                }
                Shell.Deleted(source); return true;
            }
        }
        private static bool SameProgramName(string first, string second)
        {
            string a = Path.GetFileNameWithoutExtension(first).Replace("_", "").Replace("-", "");
            string b = Path.GetFileNameWithoutExtension(second).Replace("_", "").Replace("-", "");
            return a.Length > 0 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
        private static string[] ReadLink(string path)
        {
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                link = ((dynamic)shell).CreateShortcut(path);
                dynamic shortcut = link;
                string target = shortcut.TargetPath;
                if (string.IsNullOrEmpty(target) || !Path.IsPathRooted(target) || !string.Equals(Path.GetExtension(target), ".exe", StringComparison.OrdinalIgnoreCase)) return null;
                return new string[] { Path.GetFullPath(target), shortcut.Arguments, shortcut.WorkingDirectory, Convert.ToString(shortcut.WindowStyle) };
            }
            finally
            {
                if (link != null) Marshal.ReleaseComObject(link);
                if (shell != null) Marshal.ReleaseComObject(shell);
            }
        }
    }
}
