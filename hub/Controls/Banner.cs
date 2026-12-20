// A coloured notice with an icon. Kind: warn, err, ok, info, muted. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WaggleHub.Controls {
    public class Banner : Border {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(Banner), new PropertyMetadata("", (d, e) => ((Banner)d).Draw()));
        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(Banner), new PropertyMetadata("warn", (d, e) => ((Banner)d).Draw()));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }

        readonly TextBlock _icon = new TextBlock { FontSize = 14, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        readonly TextBlock _text = new TextBlock { TextWrapping = TextWrapping.Wrap };

        static Banner() {   // defaults as metadata, so a Margin written in a list template still counts
            CornerRadiusProperty.OverrideMetadata(typeof(Banner), new FrameworkPropertyMetadata(new CornerRadius(8)));
            PaddingProperty.OverrideMetadata(typeof(Banner), new FrameworkPropertyMetadata(new Thickness(12, 9, 12, 9)));
            MarginProperty.OverrideMetadata(typeof(Banner), new FrameworkPropertyMetadata(new Thickness(0, 0, 0, 12)));
            BorderThicknessProperty.OverrideMetadata(typeof(Banner), new FrameworkPropertyMetadata(new Thickness(1)));
        }
        public Banner() {
            _icon.SetResourceReference(StyleProperty, "T.Icon"); _text.SetResourceReference(StyleProperty, "T.Body");
            var d = new DockPanel(); DockPanel.SetDock(_icon, Dock.Left); d.Children.Add(_icon); d.Children.Add(_text);
            Child = d; Draw();
        }

        public static (string bg, string fg) Colors(string kind) {
            switch (kind) {
                case "ok": return ("#1C3328", "#60D394");
                case "err": return ("#3A1E27", "#F07885");
                case "info": return ("#2B2440", "#B49AEE");
                case "muted": return ("#2A2236", "#B9B0C7");
                default: return ("#3A2E1A", "#F5B93B");
            }
        }

        void Draw() {
            var (bg, fg) = Colors(Kind);
            var conv = new BrushConverter();
            Background = (Brush)conv.ConvertFromString(bg);
            BorderBrush = (Brush)conv.ConvertFromString(fg.Replace("#", "#55"));
            _icon.Foreground = (Brush)conv.ConvertFromString(fg);
            _icon.Text = Kind == "err" ? "\uEA39" : Kind == "ok" ? "\uE73E" : Kind == "info" ? "\uE946" : "\uE7BA";
            _text.Text = Text;
        }
    }
}
