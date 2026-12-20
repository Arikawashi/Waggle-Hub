// true -> Collapsed, false -> Visible. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WaggleHub.Controls {
    public sealed class NotVisConverter : IValueConverter {
        public object Convert(object v, Type t, object p, CultureInfo c) => v is bool b && b ? Visibility.Collapsed : Visibility.Visible;
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
