// A slider with its value written beside it. Value is the setting text, whole numbers. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace WaggleHub.Controls {
    public class SliderBox : StackPanel {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(SliderBox),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((SliderBox)d).Show()));
        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public double Minimum { get => _sl.Minimum; set => _sl.Minimum = value; }
        public double Maximum { get => _sl.Maximum; set => _sl.Maximum = value; }
        public double Step { get => _sl.TickFrequency; set { _sl.TickFrequency = value; _sl.SmallChange = value; _sl.LargeChange = value; } }
        public double SliderWidth { get => _sl.Width; set => _sl.Width = value; }
        public string Suffix { get => _suffix; set { _suffix = value ?? ""; _lbl.Text = (int)_sl.Value + _suffix; } }   // in a list template it is set after Value
        string _suffix = "";

        readonly Slider _sl = new Slider { Width = 220, IsSnapToTickEnabled = true, Maximum = 100, TickFrequency = 1 };
        readonly TextBlock _lbl = new TextBlock { Width = 48, TextAlignment = TextAlignment.Right, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        bool _quiet;

        public SliderBox() {
            Orientation = Orientation.Horizontal;
            _sl.SetResourceReference(StyleProperty, "Slider"); _lbl.SetResourceReference(StyleProperty, "T.Body");
            Children.Add(_sl); Children.Add(_lbl);
            _sl.ValueChanged += (s, e) => {
                _lbl.Text = (int)_sl.Value + _suffix;
                if (!_quiet) Value = ((int)_sl.Value).ToString(CultureInfo.InvariantCulture);
            };
        }

        public Slider Slider => _sl;

        void Show() {
            double.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v);
            _quiet = true; _sl.Value = v; _quiet = false;
            _lbl.Text = (int)_sl.Value + Suffix;
        }
    }
}
