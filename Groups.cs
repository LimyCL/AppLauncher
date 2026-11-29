using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace AppLibrary
{
    internal sealed class GroupData
    {
        public Dictionary<string, List<string>> Categories = new Dictionary<string, List<string>>();
        public Dictionary<string, string> Assignments = new Dictionary<string, string>();
    }

    // Groups are metadata: creating, naming or deleting a group never moves user files.
    internal sealed class GroupStore
    {
        private readonly string file;
        private readonly object gate = new object();
        private readonly Dictionary<string, List<string>> names = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> assignments = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public GroupStore(string root) { file = Path.Combine(root, "groups.json"); }
        public void Load()
        {
            lock (gate)
            {
                names.Clear(); assignments.Clear();
                if (!File.Exists(file)) return;
                try
                {
                    var data = new JavaScriptSerializer().Deserialize<GroupData>(File.ReadAllText(file, Encoding.UTF8));
                    if (data == null) return;
                    if (data.Categories != null) foreach (var pair in data.Categories)
                    {
                        var clean = new List<string>();
                        if (pair.Value != null) foreach (string name in pair.Value)
                            if (!string.IsNullOrWhiteSpace(name) && !clean.Exists(delegate(string n) { return string.Equals(n, name, StringComparison.OrdinalIgnoreCase); })) clean.Add(name);
                        names[pair.Key] = clean;
                    }
                    if (data.Assignments != null) foreach (var pair in data.Assignments)
                    {
                        string category = Path.GetFileName(Path.GetDirectoryName(pair.Key));
                        List<string> list;
                        if (names.TryGetValue(category, out list) && list.Contains(pair.Value)) assignments[pair.Key] = pair.Value;
                    }
                }
                catch (Exception ex)
                {
                    Store.Log("读取分组失败", ex);
                    try { File.Copy(file, file + ".damaged-" + DateTime.Now.ToString("yyyyMMddHHmmss"), false); } catch { }
                    names.Clear(); assignments.Clear();
                }
            }
        }
        private void Save()
        {
            var data = new GroupData { Categories = names, Assignments = assignments };
            string temporary = file + ".tmp";
            File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(data), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temporary, file, file + ".bak"); else File.Move(temporary, file);
        }
        // Roll back the metadata in memory too if persistence fails.
        private void Change(Action action)
        {
            lock (gate)
            {
                var oldNames = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in names) oldNames[pair.Key] = new List<string>(pair.Value);
                var oldAssignments = new Dictionary<string, string>(assignments, StringComparer.OrdinalIgnoreCase);
                try { action(); Save(); }
                catch
                {
                    names.Clear(); assignments.Clear();
                    foreach (var pair in oldNames) names[pair.Key] = pair.Value;
                    foreach (var pair in oldAssignments) assignments[pair.Key] = pair.Value;
                    throw;
                }
            }
        }
        public List<string> Names(string category)
        {
            lock (gate) { List<string> list; return category != null && names.TryGetValue(category, out list) ? new List<string>(list) : new List<string>(); }
        }
        public string Get(string path)
        {
            lock (gate) { string group; return assignments.TryGetValue(path, out group) ? group : ""; }
        }
        private string ValidName(string category, string raw, string except)
        {
            string name = (raw ?? "").Trim();
            if (name.Length == 0 || name.Length > 60 || name == "未分组" || name.IndexOfAny(new char[] { '\r', '\n', '\t' }) >= 0)
                throw new ArgumentException("分组名称需为 1–60 个字，且不能使用“未分组”。");
            List<string> list;
            if (names.TryGetValue(category, out list)) foreach (string existing in list)
                if (!string.Equals(existing, except, StringComparison.Ordinal) && string.Equals(existing, name, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("当前分类中已有同名分组。");
            return name;
        }
        public string Add(string category, string raw)
        {
            string result = null;
            Change(delegate { result = ValidName(category, raw, null); List<string> list; if (!names.TryGetValue(category, out list)) names[category] = list = new List<string>(); list.Add(result); });
            return result;
        }
        public void Assign(string[] paths, string category, string group)
        {
            group = group ?? "";
            lock (gate)
            {
                List<string> list;
                if (group.Length > 0 && (!names.TryGetValue(category, out list) || !list.Contains(group))) throw new ArgumentException("目标分组已不存在。");
                bool changed = false;
                foreach (string path in paths)
                {
                    if (!Store.Exists(path) || !string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), category, StringComparison.OrdinalIgnoreCase)) throw new IOException("文件已移动，请刷新后重试。");
                    if (Get(path) != group) changed = true;
                }
                if (!changed) return;
                Change(delegate { foreach (string path in paths) { if (group.Length == 0) assignments.Remove(path); else assignments[path] = group; } });
            }
        }
        public void Rename(string category, string oldName, string raw)
        {
            Change(delegate
            {
                string name = ValidName(category, raw, oldName); List<string> list;
                if (!names.TryGetValue(category, out list) || !list.Contains(oldName)) throw new ArgumentException("分组已不存在。");
                list[list.IndexOf(oldName)] = name;
                foreach (string path in new List<string>(assignments.Keys))
                    if (assignments[path] == oldName && string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), category, StringComparison.OrdinalIgnoreCase)) assignments[path] = name;
            });
        }
        public void Delete(string category, string group)
        {
            Change(delegate
            {
                List<string> list; if (names.TryGetValue(category, out list)) list.Remove(group);
                foreach (string path in new List<string>(assignments.Keys))
                    if (assignments[path] == group && string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), category, StringComparison.OrdinalIgnoreCase)) assignments.Remove(path);
            });
        }
        public void Move(string category, string group, int delta)
        {
            Change(delegate { List<string> list; if (!names.TryGetValue(category, out list)) return; int index = list.IndexOf(group), target = index + delta; if (index < 0 || target < 0 || target >= list.Count) return; list.RemoveAt(index); list.Insert(target, group); });
        }
        public void FileMoved(string source, string destination)
        {
            lock (gate)
            {
                string group;
                if (!assignments.TryGetValue(source, out group)) return;
                Change(delegate
                {
                    assignments.Remove(source);
                    if (string.Equals(Path.GetDirectoryName(source), Path.GetDirectoryName(destination), StringComparison.OrdinalIgnoreCase)) assignments[destination] = group;
                });
            }
        }
        public void RenameCategory(string oldName, string newName, string oldDir, string newDir)
        {
            Change(delegate
            {
                List<string> list; if (names.TryGetValue(oldName, out list)) { names.Remove(oldName); names[newName] = list; }
                string prefix = oldDir + Path.DirectorySeparatorChar;
                foreach (string path in new List<string>(assignments.Keys)) if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                { string group = assignments[path]; assignments.Remove(path); assignments[Path.Combine(newDir, path.Substring(prefix.Length))] = group; }
            });
        }
        public void RemoveMissing()
        {
            lock (gate)
            {
                var missing = new List<string>(); foreach (string path in assignments.Keys) if (!Store.Exists(path)) missing.Add(path);
                if (missing.Count > 0) Change(delegate { foreach (string path in missing) assignments.Remove(path); });
            }
        }
        public void DeleteCategory(string category)
        {
            Change(delegate
            {
                names.Remove(category);
                foreach (string path in new List<string>(assignments.Keys)) if (string.Equals(Path.GetFileName(Path.GetDirectoryName(path)), category, StringComparison.OrdinalIgnoreCase)) assignments.Remove(path);
            });
        }
    }
}
