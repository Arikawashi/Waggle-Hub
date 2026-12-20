// XAML shortcut that binds a control to one engine setting. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using WaggleHub.Services;

namespace WaggleHub.Controls {
    /// <summary>
    /// Binds a property to a setting in the current SettingsStore, two-way:
    ///   Value="{c:Setting Boost, StickerStackTimer}"                     text value
    ///   IsChecked="{c:Setting Boost, StickerStackCheck, Toggle=True}"   "1" / "0" (or On / Off) as a tick
    /// Every control bound to the same setting shows the same value, and a change is an unsaved change until Save.
    /// </summary>
    [MarkupExtensionReturnType(typeof(object))]
    public sealed class SettingExtension : MarkupExtension {
        public SettingExtension() { }
        public SettingExtension(string section, string key) { Section = section; Key = key; }

        [ConstructorArgument("section")] public string Section { get; set; }
        [ConstructorArgument("key")] public string Key { get; set; }
        public string File { get; set; } = "Main";
        public bool Toggle { get; set; }
        public string On { get; set; } = "1";
        public string Off { get; set; } = "0";

        public override object ProvideValue(IServiceProvider sp) {
            var store = SettingsStore.Current;
            if (store == null) return null;   // designer
            var b = new Binding(nameof(Setting.Value)) {
                Source = store.For(Section, Key, File), Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            };
            if (Toggle) b.Converter = new OnOffConverter(On, Off);
            return b.ProvideValue(sp);
        }
    }

    /// <summary>"1" -> ticked, anything else -> not ticked; back to On / Off.</summary>
    public sealed class OnOffConverter : IValueConverter {
        readonly string _on, _off;
        public OnOffConverter() : this("1", "0") { }
        public OnOffConverter(string on, string off) { _on = on; _off = off; }
        public object Convert(object v, Type t, object p, CultureInfo c) => (v as string) == _on;
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => v is bool b && b ? _on : _off;
    }

    /// <summary>A choice for Dropdown and Segmented.</summary>
    public sealed class Choice {
        public string Label { get; set; }
        public string Value { get; set; }
        public override string ToString() => Label;

        /// <summary>"A|B|C" or "Detect=0|Timer=1" (label=value).</summary>
        public static Choice[] Parse(string text) {
            if (string.IsNullOrEmpty(text)) return new Choice[0];
            var parts = text.Split('|');
            var res = new Choice[parts.Length];
            for (int i = 0; i < parts.Length; i++) {
                int eq = parts[i].IndexOf('=');
                res[i] = eq > 0 ? new Choice { Label = parts[i].Substring(0, eq), Value = parts[i].Substring(eq + 1) }
                                : new Choice { Label = parts[i], Value = parts[i] };
            }
            return res;
        }
    }
}
