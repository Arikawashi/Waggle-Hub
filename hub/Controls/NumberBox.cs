// Number with - and + buttons. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace WaggleHub.Controls {
    public class NumberBox : Control {

        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(NumberBox),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((NumberBox)d).ShowValue()));
        public static readonly DependencyProperty MinProperty = DependencyProperty.Register(nameof(Min), typeof(double), typeof(NumberBox), new PropertyMetadata(0.0));
        public static readonly DependencyProperty MaxProperty = DependencyProperty.Register(nameof(Max), typeof(double), typeof(NumberBox), new PropertyMetadata(999.0));
        public static readonly DependencyProperty StepProperty = DependencyProperty.Register(nameof(Step), typeof(double), typeof(NumberBox), new PropertyMetadata(1.0));
        public static readonly DependencyProperty AllowEmptyProperty = DependencyProperty.Register(nameof(AllowEmpty), typeof(bool), typeof(NumberBox));
        public static readonly DependencyProperty BoxWidthProperty = DependencyProperty.Register(nameof(BoxWidth), typeof(double), typeof(NumberBox), new PropertyMetadata(64.0));

        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public double Min { get => (double)GetValue(MinProperty); set => SetValue(MinProperty, value); }
        public double Max { get => (double)GetValue(MaxProperty); set => SetValue(MaxProperty, value); }
        public double Step { get => (double)GetValue(StepProperty); set => SetValue(StepProperty, value); }
        public bool AllowEmpty { get => (bool)GetValue(AllowEmptyProperty); set => SetValue(AllowEmptyProperty, value); }
        public double BoxWidth { get => (double)GetValue(BoxWidthProperty); set => SetValue(BoxWidthProperty, value); }

        TextBox _box;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public override void OnApplyTemplate() {
            base.OnApplyTemplate();
            _box = GetTemplateChild("PART_Box") as TextBox;
            if (GetTemplateChild("PART_Minus") is Button minus) minus.Click += (s, e) => StepBy(-1);
            if (GetTemplateChild("PART_Plus") is Button plus) plus.Click += (s, e) => StepBy(1);
            if (_box != null) {
                _box.LostFocus += (s, e) => Commit();
                _box.KeyDown += (s, e) => { if (e.Key == Key.Return) Commit(); };
                ShowValue();
            }
        }

        void ShowValue() { if (_box != null && !_box.IsKeyboardFocused) _box.Text = Value ?? ""; }

        void StepBy(int dir) {
            double.TryParse(_box?.Text ?? Value, NumberStyles.Float, Inv, out var n);
            n = Math.Round(Math.Min(Max, Math.Max(Min, n + dir * Step)), 2);
            if (_box != null) _box.Text = n.ToString(Inv);
            Commit();
        }

        /// <summary>The text is checked, kept between Min and Max, and written back (whole numbers unless Step is below 1).</summary>
        public void Commit() {
            var txt = (_box?.Text ?? "").Trim();
            if (txt == "" && AllowEmpty) { Value = ""; return; }
            if (!double.TryParse(txt, NumberStyles.Float, Inv, out var n)) { if (_box != null) _box.Text = Value ?? ""; return; }
            n = Math.Min(Max, Math.Max(Min, n));
            var v = Step < 1 ? n.ToString(Inv) : ((int)Math.Round(n)).ToString(Inv);
            if (_box != null) _box.Text = v;
            Value = v;
        }

        /// <summary>For tests: type text and confirm it, as a user would.</summary>
        public void Type(string text) { if (_box != null) _box.Text = text; Commit(); }
    }
}
