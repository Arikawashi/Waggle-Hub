// A setting that is a secret (webhook, bot token): hidden, with an eye to show it. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Controls;

namespace WaggleHub.Controls {
    /// <summary>The value is never logged; it is only shown while the eye is pressed on.</summary>
    public class SecretBox : Grid {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(string), typeof(SecretBox),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, (d, e) => ((SecretBox)d).Show()));
        public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

        readonly PasswordBox _pb = new PasswordBox { Padding = new Thickness(0, 0, 34, 0) };
        readonly TextBox _tb = new TextBox { Visibility = Visibility.Collapsed };
        readonly Button _eye = new Button { Content = "\uE7B3", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 3, 0), ToolTip = "Show / hide", BorderThickness = new Thickness(0) };
        bool _quiet;

        public SecretBox() {
            _pb.SetResourceReference(StyleProperty, "Password");
            _tb.SetResourceReference(StyleProperty, "Input");
            _eye.SetResourceReference(StyleProperty, "Btn.Icon");
            Children.Add(_pb); Children.Add(_tb); Children.Add(_eye);
            _pb.PasswordChanged += (s, e) => { if (_quiet) return; _quiet = true; _tb.Text = _pb.Password; _quiet = false; Value = _pb.Password; };
            _tb.TextChanged += (s, e) => { if (_quiet) return; _quiet = true; _pb.Password = _tb.Text; _quiet = false; Value = _tb.Text; };
            _eye.Click += (s, e) => Reveal(_tb.Visibility != Visibility.Visible);
        }

        public bool Revealed => _tb.Visibility == Visibility.Visible;
        public void Reveal(bool on) {
            _tb.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _pb.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            _eye.Content = on ? "\uED1A" : "\uE7B3";
        }

        void Show() {
            if (_quiet) return;
            _quiet = true;
            var v = Value ?? "";
            if (_pb.Password != v) _pb.Password = v;
            if (_tb.Text != v) _tb.Text = v;
            _quiet = false;
        }
    }
}
