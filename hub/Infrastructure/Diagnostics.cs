using System.Linq;
// Test helpers: pictures, frame rate and memory. Never used in normal runs. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WaggleHub.ViewModels;

namespace WaggleHub {
    public static class Diagnostics {
        static void After(double seconds, Action a) {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            t.Tick += (s, e) => { t.Stop(); a(); };
            t.Start();
        }

        /// <summary>--snap folder: after 4 s (pre-flight and log loaded) saves Home and the Gather placeholder, then exits.</summary>
        public static void Snap(Window w, MainViewModel vm, string folder) {
            Directory.CreateDirectory(folder);
            After(4, () => {
                Save(w, Path.Combine(folder, "proto-home.png"));
                foreach (var img in FindAll<System.Windows.Controls.Image>(w))
                    if (img.Source != null && img.ActualWidth > 100) App.Log($"snap: live picture opacity {img.Opacity}, unverified {vm.Home.LiveUnverified}, badge {vm.Home.LiveBadge.Text}");
                var sv = FindScroll(w);
                if (sv != null) { sv.ScrollToEnd(); w.UpdateLayout(); }
                After(0.5, () => {
                    Save(w, Path.Combine(folder, "proto-home-bottom.png"));
                    vm.NavigateCommand.Execute(vm.Nav[2]);
                    After(0.6, () => { Save(w, Path.Combine(folder, "proto-gather.png")); w.Close(); });
                });
            });
        }

        /// <summary>--snap folder --pages "About,Settings": saves the top and the bottom of each page, then exits.</summary>
        /// <summary>--expand: open every section before the pictures.</summary>
        public static bool Expand;
        public static void SnapPages(Window w, MainViewModel vm, string folder, string[] pages) {
            Directory.CreateDirectory(folder);
            int i = 0;
            void Next() {
                if (i >= pages.Length) {
                    GC.Collect(); GC.WaitForPendingFinalizers();
                    using (var me = System.Diagnostics.Process.GetCurrentProcess()) App.Log($"snap: memory with {pages.Length} pages built: working set {me.WorkingSet64 / 1048576} MB, private {me.PrivateMemorySize64 / 1048576} MB");
                    w.Close(); return;
                }
                var name = pages[i++].Trim();
                if (name.StartsWith("Search:")) {   // --pages "Search:hive": the Ctrl+K overlay with that text typed
                    var mw = (WaggleHub.Views.MainWindow)w; mw.Palette.Open(); mw.Palette.Query = name.Substring(7);
                    After(0.6, () => { Save(w, Path.Combine(folder, "proto-search.png")); mw.Palette.Close(); After(0.3, Next); });
                    return;
                }
                bool planters = name == "Planters";   // the Planters tab of Tasks
                var item = vm.Nav.FirstOrDefault(n => n.Name == (planters ? "Tasks" : name));
                if (item == null) { App.Log("snap: no page " + name); Next(); return; }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                vm.NavigateCommand.Execute(item);
                if (vm.CurrentPage is TasksViewModel tvm) tvm.Tab = planters ? "Planters" : "Tasks";
                w.UpdateLayout();
                App.Log($"snap: {name} built and laid out in {sw.ElapsedMilliseconds} ms");
                if (Expand) foreach (var ex in FindAll<System.Windows.Controls.Expander>((DependencyObject)w.FindName("PageHost"))) ex.IsExpanded = true;
                After(Expand ? 1.5 : 0.8, () => {
                    Save(w, Path.Combine(folder, $"proto-{name}.png"));
                    SaveFull(w, Path.Combine(folder, $"proto-{name}-full.png"));
                    var sv = FindScroll(w);
                    if (sv != null) { sv.ScrollToEnd(); w.UpdateLayout(); }
                    After(0.4, () => { Save(w, Path.Combine(folder, $"proto-{name}-bottom.png")); Next(); });
                });
            }
            After(1.5, Next);
        }

        static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++) {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is T t) yield return t;
                foreach (var d in FindAll<T>(c)) yield return d;
            }
        }

        static System.Windows.Controls.ScrollViewer FindScroll(Window w) { return w.FindName("PageScroll") as System.Windows.Controls.ScrollViewer; }

        /// <summary>The whole page, top to bottom, at the page's width.</summary>
        static void SaveFull(Window w, string file) {
            var host = w.FindName("PageHost") as FrameworkElement;
            if (host == null || host.ActualWidth < 1) return;
            var dpi = VisualTreeHelper.GetDpi(w);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) {
                dc.DrawRectangle((Brush)w.FindResource("B.Bg"), null, new Rect(0, 0, host.ActualWidth, host.ActualHeight));
                dc.DrawRectangle(new VisualBrush(host), null, new Rect(0, 0, host.ActualWidth, host.ActualHeight));
            }
            var rtb = new RenderTargetBitmap((int)(host.ActualWidth * dpi.DpiScaleX), (int)(host.ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(file)) enc.Save(fs);
        }

        static void Save(Window w, string file) {
            var root = (FrameworkElement)w.Content;
            var dpi = VisualTreeHelper.GetDpi(w);
            var rtb = new RenderTargetBitmap((int)(root.ActualWidth * dpi.DpiScaleX), (int)(root.ActualHeight * dpi.DpiScaleY), 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            rtb.Render(root);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(file)) enc.Save(fs);
        }

        /// <summary>--fps: switches page 20 times (one every 400 ms) and logs the frames WPF drew during the 160 ms page entrance.</summary>
        public static void MeasureFps(Window w, MainViewModel vm) {
            var gaps = new List<double>();
            var sw = new Stopwatch();
            TimeSpan last = TimeSpan.Zero; bool counting = false;
            EventHandler onFrame = (s, e) => {
                var rt = ((RenderingEventArgs)e).RenderingTime;
                if (counting && last != TimeSpan.Zero && rt != last) gaps.Add((rt - last).TotalMilliseconds);
                last = rt;
            };
            CompositionTarget.Rendering += onFrame;
            int n = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            t.Tick += (s, e) => {
                if (n == 20) {
                    t.Stop(); CompositionTarget.Rendering -= onFrame;
                    gaps.Sort();
                    double sum = 0; foreach (var g in gaps) sum += g;
                    double avg = gaps.Count > 0 ? sum / gaps.Count : 0;
                    double p95 = gaps.Count > 0 ? gaps[(int)(gaps.Count * 0.95)] : 0;
                    App.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "fps: {0} frames during 20 page entrances, average frame {1:0.0} ms ({2:0} fps), 95th percentile {3:0.0} ms, slowest {4:0.0} ms",
                        gaps.Count, avg, avg > 0 ? 1000 / avg : 0, p95, gaps.Count > 0 ? gaps[gaps.Count - 1] : 0));
                    return;
                }
                counting = false; last = TimeSpan.Zero;
                vm.NavigateCommand.Execute(vm.Nav[n % 2 == 0 ? 2 : 0]);   // Home <-> Gather
                counting = true;
                var stop = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(170) };
                stop.Tick += (a, b) => { stop.Stop(); counting = false; };
                stop.Start();
                n++;
            };
            t.Start();
        }

        /// <summary>--exit-after seconds: logs memory (same counters as the benchmark) and closes.</summary>
        public static void ExitAfter(Window w, double seconds) {
            After(seconds, () => {
                using (var p = Process.GetCurrentProcess()) {
                    p.Refresh();
                    App.Log(string.Format("memory after {0:0} s: working set {1:0} MB, private {2:0} MB, threads {3}", seconds, p.WorkingSet64 / 1048576.0, p.PrivateMemorySize64 / 1048576.0, p.Threads.Count));
                }
                w.Close();
            });
        }
    }
}
