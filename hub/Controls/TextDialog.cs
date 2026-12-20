// A small "type a name" dialog in the hub's style. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WaggleHub.Controls {
    public static class TextDialog {
        /// <summary>Returns the text, or null when cancelled.</summary>
        public static string Ask(string title, string prompt, string text = "") {
            var d = new Window { Title = title, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.None,
                AllowsTransparency = true, Background = Brushes.Transparent, ShowInTaskbar = false };
            var owner = Application.Current?.MainWindow;
            if (owner != null && owner.IsVisible) { d.Owner = owner; d.WindowStartupLocation = WindowStartupLocation.CenterOwner; } else d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            d.SetResourceReference(Control.FontFamilyProperty, "F.Ui");
            var b = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(20), MinWidth = 340 };
            b.SetResourceReference(Border.BackgroundProperty, "B.Elevated"); b.SetResourceReference(Border.BorderBrushProperty, "B.ControlBorder");
            var sp = new StackPanel();
            var t = new TextBlock { Text = title }; t.SetResourceReference(FrameworkElement.StyleProperty, "T.CardTitle"); sp.Children.Add(t);
            var pt = new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) }; pt.SetResourceReference(FrameworkElement.StyleProperty, "T.Muted"); sp.Children.Add(pt);
            var tb = new TextBox { Text = text, MaxLength = 60 }; tb.SetResourceReference(FrameworkElement.StyleProperty, "Input");
            System.Windows.Automation.AutomationProperties.SetName(tb, prompt);
            sp.Children.Add(tb);
            var bt = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            bool ok = false;
            var cancel = new Button { Content = "Cancel", IsCancel = true }; cancel.SetResourceReference(FrameworkElement.StyleProperty, "Btn.Ghost");
            var okb = new Button { Content = "OK", IsDefault = true, Margin = new Thickness(8, 0, 0, 0) }; okb.SetResourceReference(FrameworkElement.StyleProperty, "Btn.Primary");
            okb.Click += (s, e) => { ok = true; d.Close(); };
            bt.Children.Add(cancel); bt.Children.Add(okb); sp.Children.Add(bt);
            b.Child = sp; d.Content = b;
            d.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            d.ShowDialog();
            return ok ? tb.Text.Trim() : null;
        }
    }
}
