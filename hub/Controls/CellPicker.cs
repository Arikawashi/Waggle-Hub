// A grid of choices, one selected (the sprinkler spot: 3 x 3 seen from above). Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace WaggleHub.Controls {
    public class CellPicker : UniformGrid {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(CellPicker),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((CellPicker)d).Show()));
        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public string Choices { get => _choices; set { _choices = value; Build(); } }
        public double CellHeight { get; set; } = 36;
        string _choices = "";
        readonly string _group = "cells" + Guid.NewGuid().ToString("N");

        void Build() {
            Children.Clear();
            foreach (var c in Choice.Parse(_choices)) {
                var rb = new RadioButton { Content = c.Label, Tag = c.Value, GroupName = _group, Height = CellHeight };
                rb.SetResourceReference(StyleProperty, "Cell");
                rb.Checked += (s, e) => Value = (string)((RadioButton)s).Tag;
                Children.Add(rb);
            }
            Show();
        }
        void Show() { foreach (RadioButton rb in Children) { bool on = (string)rb.Tag == Value; if (rb.IsChecked != on) rb.IsChecked = on; } }
    }
}
