// Tabs with a gold bar that slides under the chosen one. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WaggleHub.Controls {
    public class TabStrip : Border {
        public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(nameof(Selected), typeof(string), typeof(TabStrip),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((TabStrip)d).Show(true)));
        public string Selected { get => (string)GetValue(SelectedProperty); set => SetValue(SelectedProperty, value); }

        /// <summary>"Label=key|Label=key".</summary>
        public string Tabs { get => _tabs; set { _tabs = value; Build(); } }
        string _tabs = "";

        readonly StackPanel _panel = new StackPanel { Orientation = Orientation.Horizontal };
        readonly Border _bar = new Border { Height = 2, CornerRadius = new CornerRadius(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, -1), IsHitTestVisible = false, Visibility = Visibility.Hidden, RenderTransform = new TranslateTransform() };
        readonly List<RadioButton> _buttons = new List<RadioButton>();
        readonly string _group = "tabs" + Guid.NewGuid().ToString("N");

        public TabStrip() {
            SetResourceReference(BorderBrushProperty, "B.Border"); BorderThickness = new Thickness(0, 0, 0, 1); Margin = new Thickness(0, 0, 0, 16);
            _bar.SetResourceReference(BackgroundProperty, "B.Gold");
            var g = new Grid(); g.Children.Add(_panel); g.Children.Add(_bar); Child = g;
            _panel.SizeChanged += (s, e) => Show(false);
        }

        public IReadOnlyList<RadioButton> Buttons => _buttons;

        void Build() {
            _panel.Children.Clear(); _buttons.Clear();
            foreach (var c in Choice.Parse(_tabs)) {
                var rb = new RadioButton { Content = c.Label, Tag = c.Value, GroupName = _group, IsChecked = c.Value == Selected };
                rb.SetResourceReference(StyleProperty, "Tab");
                rb.Checked += (s, e) => Selected = (string)((RadioButton)s).Tag;
                _buttons.Add(rb); _panel.Children.Add(rb);
            }
        }

        void Show(bool animate) {
            RadioButton sel = null;
            foreach (var b in _buttons) { bool on = (string)b.Tag == Selected; if (b.IsChecked != on) b.IsChecked = on; if (on) sel = b; }
            if (sel == null || sel.ActualWidth <= 0) return;
            var x = sel.TranslatePoint(new Point(0, 0), _panel).X;
            var t = (TranslateTransform)_bar.RenderTransform;
            if (!animate || !Services.Motion.Move || _bar.Visibility != Visibility.Visible) { t.BeginAnimation(TranslateTransform.XProperty, null); t.X = x; _bar.Width = sel.ActualWidth; _bar.Visibility = Visibility.Visible; return; }
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
            _bar.BeginAnimation(WidthProperty, new DoubleAnimation(sel.ActualWidth, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });
        }
    }
}
