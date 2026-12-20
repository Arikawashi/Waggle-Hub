// Small, interruptible animations that follow the motion preference (Settings > Motion: Full, Reduced or Off).
// Full: fades, movement and size changes. Reduced: fades only. Off: changes happen at once.
// Every animation starts from the value on screen, so a new one simply takes over from the last. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WaggleHub.Services;

namespace WaggleHub.Controls {
    public static class Anim {
        static readonly IEasingFunction Ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        static Duration D(int ms) => new Duration(TimeSpan.FromMilliseconds(Motion.Animate ? ms : 0));

        public static void To(IAnimatable target, DependencyProperty p, double to, int ms, double? from = null, Action done = null) {
            var a = new DoubleAnimation { To = to, Duration = D(ms), EasingFunction = Ease };
            if (from.HasValue) a.From = from;
            if (done != null) a.Completed += (s, e) => done();
            target.BeginAnimation(p, a);
        }

        public static void Color(SolidColorBrush brush, Color to, int ms) =>
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation { To = to, Duration = D(ms), EasingFunction = Ease });

        /// <summary>Fades an element in, and with Full motion lets it rise a few pixels (toasts, a slot that was just saved).</summary>
        public static void Enter(FrameworkElement el, int ms, double rise = 6, double fromOpacity = 0) {
            if (!Motion.Animate) { el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1; return; }
            To(el, UIElement.OpacityProperty, 1, ms, fromOpacity);
            if (Motion.Move && rise != 0) {
                if (!(el.RenderTransform is TranslateTransform t) || t.IsFrozen) el.RenderTransform = t = new TranslateTransform();
                To(t, TranslateTransform.YProperty, 0, ms, rise);
            }
        }

        // ---- Anim.Show="{Binding IsOpen}": shows or hides an element by fading (and with Full motion, growing) it. Anim.Ms sets the time.
        public static readonly DependencyProperty ShowProperty = DependencyProperty.RegisterAttached("Show", typeof(bool), typeof(Anim), new PropertyMetadata(false, OnShow));
        public static readonly DependencyProperty MsProperty = DependencyProperty.RegisterAttached("Ms", typeof(int), typeof(Anim), new PropertyMetadata(180));
        public static bool GetShow(DependencyObject d) => (bool)d.GetValue(ShowProperty);
        public static void SetShow(DependencyObject d, bool v) => d.SetValue(ShowProperty, v);
        public static int GetMs(DependencyObject d) => (int)d.GetValue(MsProperty);
        public static void SetMs(DependencyObject d, int v) => d.SetValue(MsProperty, v);

        static void OnShow(DependencyObject d, DependencyPropertyChangedEventArgs e) {
            var el = (FrameworkElement)d; bool show = (bool)e.NewValue; int ms = GetMs(el);
            void Settle() {   // the resting state: no running animation, natural height
                el.BeginAnimation(FrameworkElement.MaxHeightProperty, null); el.MaxHeight = double.PositiveInfinity;
                el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1;
                el.Visibility = GetShow(el) ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!el.IsLoaded || !Motion.Animate) { Settle(); return; }
            bool wasHidden = el.Visibility != Visibility.Visible;
            if (show) {
                el.Visibility = Visibility.Visible;
                if (Motion.Move) {
                    double from = wasHidden ? 0 : el.ActualHeight;
                    el.BeginAnimation(FrameworkElement.MaxHeightProperty, null); el.MaxHeight = double.PositiveInfinity;
                    var parent = VisualTreeHelper.GetParent(el) as FrameworkElement;
                    double w = el.ActualWidth > 0 ? el.ActualWidth : parent?.ActualWidth ?? double.PositiveInfinity;
                    el.Measure(new Size(w > 0 ? w : double.PositiveInfinity, double.PositiveInfinity));
                    To(el, FrameworkElement.MaxHeightProperty, el.DesiredSize.Height, ms, from, () => { if (GetShow(el)) Settle(); });
                }
                To(el, UIElement.OpacityProperty, 1, ms, wasHidden ? 0 : (double?)null, () => { if (GetShow(el)) Settle(); });
            } else {
                if (wasHidden) return;
                if (Motion.Move) To(el, FrameworkElement.MaxHeightProperty, 0, ms, el.ActualHeight);
                To(el, UIElement.OpacityProperty, 0, ms, null, () => { if (!GetShow(el)) Settle(); });
            }
        }
    }

    /// <summary>A preset card: lights up under the mouse (100 ms), shows the selected state in muted purple (150 ms) and fades
    /// in again when its content changes, like an empty slot becoming a saved preset (150 ms).</summary>
    public class PresetCard : Border {
        public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(PresetCard), new PropertyMetadata(false, (d, e) => ((PresetCard)d).Paint(150)));
        public static readonly DependencyProperty IsEmptyProperty = DependencyProperty.Register(nameof(IsEmpty), typeof(bool), typeof(PresetCard), new PropertyMetadata(false, (d, e) => ((PresetCard)d).Paint(0)));
        public static readonly DependencyProperty StateKeyProperty = DependencyProperty.Register(nameof(StateKey), typeof(object), typeof(PresetCard), new PropertyMetadata(null, (d, e) => ((PresetCard)d).OnStateKey(e)));
        public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
        public bool IsEmpty { get => (bool)GetValue(IsEmptyProperty); set => SetValue(IsEmptyProperty, value); }
        /// <summary>Changes when the card's content changes (for a custom slot: empty or the time it was saved).</summary>
        public object StateKey { get => GetValue(StateKeyProperty); set => SetValue(StateKeyProperty, value); }

        readonly SolidColorBrush _bg = new SolidColorBrush(), _bd = new SolidColorBrush();
        public PresetCard() {
            Background = _bg; BorderBrush = _bd; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(8);
            Paint(0);
            MouseEnter += (s, e) => Paint(100); MouseLeave += (s, e) => Paint(100);
        }

        static Color C(string key, string fallback) => Application.Current?.TryFindResource(key) is Color c ? c : (Color)ColorConverter.ConvertFromString(fallback);

        void Paint(int ms) {
            Color bg, bd;
            if (IsSelected) { bg = C("C.Selected", "#352849"); bd = C("C.SelBorder", "#8154C8"); }
            else if (IsEmpty) { bg = C("C.Input", "#18151F"); bd = C("C.Border", "#40374D"); }
            else { bg = C("C.Elevated", "#2E283B"); bd = C("C.Border", "#40374D"); }
            if (IsMouseOver && !IsSelected) { bg = C("C.Hover", "#332B40"); bd = C("C.ControlBorder", "#81728F"); }
            Anim.Color(_bg, bg, ms); Anim.Color(_bd, bd, ms);
        }

        void OnStateKey(DependencyPropertyChangedEventArgs e) {
            if (!IsLoaded || e.OldValue == null || Equals(e.OldValue, e.NewValue)) return;
            Anim.Enter(this, 150, rise: 4, fromOpacity: 0.35);
        }
    }
}
