// Two columns that stack when the page is narrow. Copyright (C) Arikawashi. GPL-3.0.
using System.Windows;
using System.Windows.Controls;

namespace WaggleHub.Controls {
    /// <summary>The first child is the left column, the second the right one. Below Breakpoint (page width) the right one moves under the left.</summary>
    public class TwoColumn : Grid {
        public double Breakpoint { get; set; } = 760;
        public double LeftStar { get; set; } = 1;
        public double RightStar { get; set; } = 1;
        bool? _narrow;

        public TwoColumn() {
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SizeChanged += (s, e) => Arrange(e.NewSize.Width);
            Loaded += (s, e) => Arrange(ActualWidth);
        }

        /// <summary>True while the columns are stacked.</summary>
        public bool IsNarrow => _narrow == true;

        void Arrange(double width) {
            if (Children.Count < 2 || width <= 0) return;
            bool narrow = width < Breakpoint;
            if (_narrow == narrow) return;
            _narrow = narrow;
            var l = (FrameworkElement)Children[0]; var r = (FrameworkElement)Children[1];
            ColumnDefinitions[0].Width = new GridLength(LeftStar, GridUnitType.Star);
            ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(RightStar, GridUnitType.Star);
            SetColumn(l, 0); SetRow(l, 0);
            SetColumn(r, narrow ? 0 : 1); SetRow(r, narrow ? 1 : 0);
            l.Margin = narrow ? new Thickness(0) : new Thickness(0, 0, 8, 0);
            r.Margin = narrow ? new Thickness(0) : new Thickness(8, 0, 0, 0);
        }
    }
}
