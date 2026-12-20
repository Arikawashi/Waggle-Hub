// Window behaviour that is purely visual: title bar, sliding nav bar, page entrance, kept pages, window position. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WaggleHub.Services;
using WaggleHub.ViewModels;

namespace WaggleHub.Views {
    public partial class MainWindow : Window {
        // each page's view is built on its first visit and kept (switching back is instant and keeps scroll-free state)
        readonly Dictionary<object, FrameworkElement> _views = new Dictionary<object, FrameworkElement>();
        MainViewModel _vm;

        public MainWindow() {
            InitializeComponent();
            DataContextChanged += (s, e) => {
                _vm = e.NewValue as MainViewModel;
                if (_vm == null) return;
                _vm.PropertyChanged += OnVmChanged;
                ShowPage(_vm.CurrentPage, false);
                if (Palette == null) { Palette = new Palette(this, _vm); RootGrid.Children.Add(Palette); }
            };
            Loaded += (s, e) => {
                MoveIndicator(false);
                // start-up: the window's content fades in (240 ms; at once with Motion Off). Nothing waits for it.
                if (Services.Motion.Animate)
                    RootGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            };
            // a sidebar entry chosen by the keyboard (arrow keys in the group) or by accessibility tools is checked without
            // a click, so its command never ran: the entry lit up and the old page stayed. Every check now opens the page.
            NavList.AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, new RoutedEventHandler(OnNavChecked));
            // Ctrl+K: search pages, settings, presets and documents
            PreviewKeyDown += (s, e) => {
                if (e.Key == System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control && Palette != null) {
                    if (Palette.IsOpen) Palette.Close(); else Palette.Open();
                    e.Handled = true;
                }
            };
        }

        public Palette Palette { get; private set; }

        bool _navSync;
        void OnNavChecked(object sender, RoutedEventArgs e) {
            if (_navSync || _vm == null || !(e.OriginalSource is RadioButton rb) || !(rb.DataContext is NavItem n)) return;
            if (!n.IsSelected) _vm.NavigateTo(n.Name);
            // show the page that is really open (a locked page says "coming soon" and stays on the current one)
            Dispatcher.BeginInvoke(new Action(SyncNav), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        /// <summary>Each sidebar entry checked exactly when its page is open, keeping the bindings.</summary>
        public void SyncNav() {
            _navSync = true;
            try { foreach (var rb in FindDescendants<RadioButton>(NavList)) if (rb.DataContext is NavItem n) rb.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, n.IsSelected); }
            finally { _navSync = false; }
        }
        static IEnumerable<T> FindDescendants<T>(DependencyObject d) where T : DependencyObject {
            int c = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < c; i++) { var ch = VisualTreeHelper.GetChild(d, i); if (ch is T t) yield return t; foreach (var x in FindDescendants<T>(ch)) yield return x; }
        }
        void OnSearch(object sender, RoutedEventArgs e) => Palette?.Open();

        /// <summary>The view for a page view model: built once from its DataTemplate (Views\Templates.xaml), then reused.</summary>
        public FrameworkElement ViewFor(object vm) {
            if (vm == null) return null;
            if (!_views.TryGetValue(vm, out var view)) {
                var dt = (DataTemplate)FindResource(new DataTemplateKey(vm.GetType()));
                view = (FrameworkElement)dt.LoadContent();
                view.DataContext = vm;
                _views[vm] = view;
            }
            return view;
        }

        void ShowPage(object vm, bool animate) {
            PageHost.Content = ViewFor(vm);
            if (!animate) return;
            MoveIndicator(true);
            PageScroll.ScrollToTop();
            // the page fades in from 0.65 and rises 6 px (150 ms). Reduced: the fade only. Off: at once. A new page
            // change replaces a running animation (BeginAnimation hands off from the current value), so quick clicks never queue.
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (!Services.Motion.Animate) { PageHost.BeginAnimation(OpacityProperty, null); PageShift.BeginAnimation(TranslateTransform.YProperty, null); return; }
            PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.65, 1, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
            PageShift.BeginAnimation(TranslateTransform.YProperty, Services.Motion.Move ? new DoubleAnimation(6, 0, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease } : null);
        }

        void OnVmChanged(object sender, PropertyChangedEventArgs e) {
            if (e.PropertyName == nameof(MainViewModel.CurrentPage)) ShowPage(_vm.CurrentPage, true);
            // a new toast fades in and rises 8 px (200 ms; fade only with Reduced motion, at once with Off)
            if ((e.PropertyName == nameof(MainViewModel.ToastText) || e.PropertyName == nameof(MainViewModel.ToastVisible)) && _vm.ToastVisible)
                WaggleHub.Controls.Anim.Enter(ToastBox, 200, rise: 8);
        }

        // gold bar slides to the selected row (180 ms, cubic in-out)
        void MoveIndicator(bool animate) {
            Dispatcher.BeginInvoke(new Action(() => {
                ToggleButton sel = null;
                foreach (var rb in FindAll<RadioButton>(NavList)) if (rb.IsChecked == true) { sel = rb; break; }
                if (sel == null) return;
                double y = sel.TranslatePoint(new Point(0, 0), NavList).Y + (sel.ActualHeight - NavIndicator.Height) / 2;
                bool first = NavIndicator.Opacity < 1;
                NavIndicator.Opacity = 1;
                var a = new DoubleAnimation(y, TimeSpan.FromMilliseconds(animate && !first && Services.Motion.Move ? 180 : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
                NavIndY.BeginAnimation(TranslateTransform.YProperty, a);
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++) {
                var c = VisualTreeHelper.GetChild(root, i);
                if (c is T t) yield return t;
                foreach (var d in FindAll<T>(c)) yield return d;
            }
        }

        // ------------------------------------------------------------ window position (launcher.ini)
        // Saved in launcher.ini, so the window opens where it was last.
        const string Section = "Window";

        public void RestorePlacement(IniFile launcher) {
            var c = CultureInfo.InvariantCulture;
            if (!double.TryParse(launcher.Get(Section, "X"), NumberStyles.Float, c, out var x) ||
                !double.TryParse(launcher.Get(Section, "Y"), NumberStyles.Float, c, out var y) ||
                !double.TryParse(launcher.Get(Section, "W"), NumberStyles.Float, c, out var w) ||
                !double.TryParse(launcher.Get(Section, "H"), NumberStyles.Float, c, out var h)) return;
            // only if the window would still be on a screen (a monitor may have been unplugged)
            var vx = SystemParameters.VirtualScreenLeft; var vy = SystemParameters.VirtualScreenTop;
            var vw = SystemParameters.VirtualScreenWidth; var vh = SystemParameters.VirtualScreenHeight;
            if (x + 100 < vx || y < vy || x + 100 > vx + vw || y + 50 > vy + vh) return;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = x; Top = y; Width = Math.Max(MinWidth, w); Height = Math.Max(MinHeight, h);
            if (launcher.Get(Section, "Max") == "1") WindowState = WindowState.Maximized;
        }

        public void SavePlacement(IniFile launcher) {
            var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (r.IsEmpty || r.Width <= 0) return;
            var c = CultureInfo.InvariantCulture;
            launcher.Write(Section, "X", ((int)r.Left).ToString(c));
            launcher.Write(Section, "Y", ((int)r.Top).ToString(c));
            launcher.Write(Section, "W", ((int)r.Width).ToString(c));
            launcher.Write(Section, "H", ((int)r.Height).ToString(c));
            launcher.Write(Section, "Max", WindowState == WindowState.Maximized ? "1" : "0");
        }

        void OnMinimise(object s, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        void OnMaximise(object s, RoutedEventArgs e) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        void OnClose(object s, RoutedEventArgs e) { Close(); }
    }
}
