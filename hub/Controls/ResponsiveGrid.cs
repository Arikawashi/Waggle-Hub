// Equal columns that drop to fewer when narrow. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows.Controls.Primitives;

namespace WaggleHub.Controls {
    public class ResponsiveGrid : UniformGrid {
        public int Wide { get; set; } = 4;
        public int Narrow { get; set; } = 2;
        public double Breakpoint { get; set; } = 640;
        public ResponsiveGrid() { SizeChanged += (s, e) => { int c = e.NewSize.Width < Breakpoint ? Narrow : Wide; if (Columns != c) Columns = c; }; Columns = Wide; }
    }
}
