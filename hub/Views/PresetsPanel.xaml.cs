// Gathering preset cards (Home and Gather). Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Controls;

namespace WaggleHub.Views {
    public partial class PresetsPanel : UserControl {
        /// <summary>Home's version: no group headings, so the cards take less room.</summary>
        public static readonly DependencyProperty CompactProperty = DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(PresetsPanel));
        public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }
        public PresetsPanel() { InitializeComponent(); }
    }
}
