// Segmented choice with one sliding pill. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WaggleHub.Controls {
    public class Segmented : Border {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(Segmented),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((Segmented)d).ShowValue()));
        public static readonly DependencyProperty ChoicesProperty = DependencyProperty.Register(nameof(Choices), typeof(string), typeof(Segmented),
            new PropertyMetadata(null, (d, e) => ((Segmented)d).Fill()));

        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public string Choices { get => (string)GetValue(ChoicesProperty); set => SetValue(ChoicesProperty, value); }

        readonly StackPanel _panel = new StackPanel { Orientation = Orientation.Horizontal };
        readonly Border _pill = new Border { Visibility = Visibility.Hidden };
        readonly TranslateTransform _shift = new TranslateTransform();
        readonly List<RadioButton> _buttons = new List<RadioButton>();
        readonly string _group = Guid.NewGuid().ToString("N");
        bool _quiet, _placed;

        public Segmented() {
            SetResourceReference(StyleProperty, "SegHost");
            _pill.SetResourceReference(StyleProperty, "SegPill");
            _pill.RenderTransform = _shift;
            var g = new Grid(); g.Children.Add(_pill); g.Children.Add(_panel);
            Child = g;
            _panel.SizeChanged += (s, e) => MovePill(false);
        }

        void Fill() {
            _panel.Children.Clear(); _buttons.Clear();
            foreach (var c in Choice.Parse(Choices)) {
                var rb = new RadioButton { Content = c.Label, Tag = c.Value, GroupName = _group };
                rb.SetResourceReference(StyleProperty, "Seg.Pill");
                rb.Checked += (s, e) => { if (!_quiet) Value = (string)((RadioButton)s).Tag; MovePill(true); };
                _buttons.Add(rb); _panel.Children.Add(rb);
            }
            ShowValue();
        }

        void ShowValue() {
            _quiet = true;
            foreach (var b in _buttons) b.IsChecked = (string)b.Tag == (Value ?? "");
            _quiet = false;
            MovePill(true);
        }

        void MovePill(bool animate) {
            RadioButton sel = _buttons.Find(b => b.IsChecked == true);
            if (sel == null) { _pill.Visibility = Visibility.Hidden; return; }
            if (sel.ActualWidth <= 0) return;   // not laid out yet: SizeChanged places it
            double x = sel.TranslatePoint(new Point(0, 0), _panel).X;
            var d = TimeSpan.FromMilliseconds(animate && Services.Motion.Move && _placed && _pill.Visibility == Visibility.Visible ? 160 : 0);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            _pill.Visibility = Visibility.Visible; _pill.Height = sel.ActualHeight;
            if (double.IsNaN(_pill.Width)) _pill.Width = sel.ActualWidth;   // a width animation needs a starting width
            _shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, d) { EasingFunction = ease });
            _pill.BeginAnimation(WidthProperty, new DoubleAnimation(sel.ActualWidth, d) { EasingFunction = ease });
            _placed = true;
        }
    }
}
