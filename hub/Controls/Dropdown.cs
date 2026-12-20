// Dropdown bound to a setting. Copyright (C) Arikawashi. GPL-3.0.
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace WaggleHub.Controls {
    /// <summary>Choices="None|Blue|Red" or "Label=value|...". A saved value that is not in the list stays visible instead of being replaced.</summary>
    public class Dropdown : ComboBox {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(Dropdown),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((Dropdown)d).ShowValue()));
        public static readonly DependencyProperty ChoicesProperty = DependencyProperty.Register(nameof(Choices), typeof(string), typeof(Dropdown),
            new PropertyMetadata(null, (d, e) => ((Dropdown)d).Fill()));

        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public string Choices { get => (string)GetValue(ChoicesProperty); set => SetValue(ChoicesProperty, value); }

        bool _quiet;
        // the default width is metadata, not a value set here: a value set in the constructor would beat a Width
        // written in a list template (WPF ranks local values above template values), so those widths were ignored
        static Dropdown() { WidthProperty.OverrideMetadata(typeof(Dropdown), new FrameworkPropertyMetadata(190.0)); }
        public Dropdown() { SetResourceReference(StyleProperty, "Combo"); }

        void Fill() {
            _quiet = true;
            Items.Clear();
            foreach (var c in Choice.Parse(Choices)) Items.Add(new ComboBoxItem { Content = c.Label, Tag = c.Value });
            _quiet = false;
            ShowValue();
        }

        void ShowValue() {
            var v = Value ?? "";
            var hit = Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == v);
            if (hit == null && v != "") { hit = new ComboBoxItem { Content = v, Tag = v }; Items.Add(hit); }
            _quiet = true; SelectedItem = hit; _quiet = false;
        }

        protected override void OnSelectionChanged(SelectionChangedEventArgs e) {
            base.OnSelectionChanged(e);
            if (!_quiet && SelectedItem is ComboBoxItem i) Value = (string)i.Tag;
        }
    }
}
