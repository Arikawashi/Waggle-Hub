// A row: name and help on the left, the control on the right (or under it when Stacked). Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace WaggleHub.Controls {
    /// <summary>
    /// The look is in Views\Templates.xaml.
    /// The label and help are text inside the template, which WPF hides from screen readers and UI Automation, so the row
    /// carries them as its accessible name and help text, and a switch in the row without a name of its own is named by
    /// the label (a screen reader then says "Wait until fully grown, switch, on" instead of just "switch").
    /// </summary>
    public class SettingRow : ContentControl {

        public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(SettingRow),
            new PropertyMetadata(null, (d, e) => ((SettingRow)d).Describe()));
        public static readonly DependencyProperty HelpProperty = DependencyProperty.Register(nameof(Help), typeof(string), typeof(SettingRow),
            new PropertyMetadata(null, (d, e) => ((SettingRow)d).Describe()));
        public static readonly DependencyProperty StackedProperty = DependencyProperty.Register(nameof(Stacked), typeof(bool), typeof(SettingRow));

        public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
        public string Help { get => (string)GetValue(HelpProperty); set => SetValue(HelpProperty, value); }
        public bool Stacked { get => (bool)GetValue(StackedProperty); set => SetValue(StackedProperty, value); }

        /// <summary>WPF gives a plain ContentControl no automation peer, so the row would be invisible: it is a named group.</summary>
        protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);
        sealed class RowPeer : FrameworkElementAutomationPeer {
            public RowPeer(SettingRow owner) : base(owner) { }
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
            protected override string GetClassNameCore() => nameof(SettingRow);
        }

        protected override void OnContentChanged(object oldContent, object newContent) { base.OnContentChanged(oldContent, newContent); Describe(); }

        void Describe() {
            AutomationProperties.SetName(this, Label ?? "");
            AutomationProperties.SetHelpText(this, Help ?? "");
            if (Content is ToggleButton t && !(t is RadioButton) && string.IsNullOrEmpty(AutomationProperties.GetName(t)) && t.Content == null)
                AutomationProperties.SetName(t, Label ?? "");
        }
    }
}
