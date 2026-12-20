// Small converters for the preset cards. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WaggleHub.Controls {
    public static class PresetPanelHelp {
        sealed class Fn : IValueConverter {
            readonly Func<object, object> _f; public Fn(Func<object, object> f) { _f = f; }
            public object Convert(object v, Type t, object p, CultureInfo c) => _f(v);
            public object ConvertBack(object v, Type t, object p, CultureInfo c) => Binding.DoNothing;
        }
        sealed class Multi : IMultiValueConverter {
            readonly Func<object[], object> _f; public Multi(Func<object[], object> f) { _f = f; }
            public object Convert(object[] v, Type t, object p, CultureInfo c) => _f(v);
            public object[] ConvertBack(object v, Type[] t, object p, CultureInfo c) => null;
        }
        /// <summary>A group heading shows when there is one and the panel is not compact.</summary>
        public static readonly IMultiValueConverter HeaderVis = new Multi(v => v.Length == 2 && v[0] is string s && s != "" && !(v[1] is bool b && b) ? Visibility.Visible : Visibility.Collapsed);
        public static readonly IValueConverter TextVis = new Fn(v => v is string s && s != "" ? Visibility.Visible : Visibility.Collapsed);
        public static readonly IValueConverter Italic = new Fn(v => v is bool b && b ? FontStyles.Italic : FontStyles.Normal);
        public static readonly IValueConverter Chevron = new Fn(v => v is bool b && b ? 180.0 : 0.0);
    }
}
