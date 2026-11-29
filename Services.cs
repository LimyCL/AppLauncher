using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace AppLibrary
{
    // Shell icon extraction runs on its own STA, never inside OnPaint.
    internal sealed class IconService : IDisposable
    {
        private sealed class Job { public string Path; public string Key; public Image Image; }
        private readonly BlockingCollection<Job> jobs = new BlockingCollection<Job>();
        private readonly ConcurrentQueue<Job> results = new ConcurrentQueue<Job>();
        private readonly Dictionary<string, Image> images = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> order = new Queue<string>();
        private readonly System.Windows.Forms.Timer timer;
        private readonly Store store;
        private readonly Action changed;
        private readonly object lifecycle = new object();
        private bool disposed;

        public IconService(Store store, Action changed)
        {
            this.store = store; this.changed = changed;
            var thread = new Thread(Work); thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA); thread.Start();
            timer = new System.Windows.Forms.Timer(); timer.Interval = 60;
            timer.Tick += delegate { Drain(); }; timer.Start();
        }
        public Image Get(Item item)
        {
            string key = item.Path + "|" + item.Stamp;
            Image image;
            if (images.TryGetValue(key, out image)) return image;
            if (pending.Add(key)) jobs.Add(new Job { Path = item.Path, Key = key });
            return null;
        }
        private void Work()
        {
            foreach (Job job in jobs.GetConsumingEnumerable())
            {
                lock (lifecycle) { if (disposed) break; }
                try
                {
                    string file = store.IconFor(job.Path);
                    if (file != null) using (var source = Image.FromFile(file)) job.Image = new Bitmap(source);
                    if (job.Image == null && File.Exists(job.Path))
                        using (Icon fallback = Icon.ExtractAssociatedIcon(job.Path))
                            if (fallback != null) job.Image = fallback.ToBitmap();
                }
                catch (Exception ex) { Store.Log("读取图标", ex); }
                lock (lifecycle)
                {
                    if (disposed) { if (job.Image != null) job.Image.Dispose(); break; }
                    results.Enqueue(job);
                }
            }
        }
        private void Drain()
        {
            bool dirty = false; Job job;
            while (results.TryDequeue(out job))
            {
                pending.Remove(job.Key);
                images[job.Key] = job.Image; order.Enqueue(job.Key); dirty = true;
            }
            while (order.Count > 512)
            {
                string key = order.Dequeue(); Image image;
                if (images.TryGetValue(key, out image) && image != null) image.Dispose();
                images.Remove(key);
            }
            if (dirty) changed();
        }
        public void Dispose()
        {
            timer.Stop(); timer.Dispose();
            lock (lifecycle) { disposed = true; jobs.CompleteAdding(); }
            Job job; while (results.TryDequeue(out job)) if (job.Image != null) job.Image.Dispose();
            foreach (Image image in images.Values) if (image != null) image.Dispose();
            images.Clear();
        }
    }
}
