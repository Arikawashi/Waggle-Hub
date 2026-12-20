// true -> false. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Globalization;
using System.Windows.Data;

namespace WaggleHub.Controls {
    public sealed class NotConverter : IValueConverter {
        public object Convert(object v, Type t, object p, CultureInfo c) => !(v is bool b && b);
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => !(v is bool b && b);
    }

    /// <summary>Locked (true) -> half see-through, as Home's quick settings are while the macro runs.</summary>
    public sealed class LockDimConverter : IValueConverter {
        public object Convert(object v, Type t, object p, CultureInfo c) => v is bool b && b ? 0.5 : 1.0;
        public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
