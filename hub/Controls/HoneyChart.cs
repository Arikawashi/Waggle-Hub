// Draws Home's honey chart. One series, so one colour and
// no legend: gold bars with 4 px rounded tops, a gap between bars, three faint gridlines; the line views get a crosshair
// readout and the bars a tooltip for their whole column. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WaggleHub.Services;
using WaggleHub.ViewModels;

namespace WaggleHub.Controls {
    public class HoneyChart : FrameworkElement {
        const double Left = 52, Bottom = 22, Top = 8;
        public static readonly DependencyProperty ChartProperty = DependencyProperty.Register(nameof(Chart), typeof(HoneyChartViewModel), typeof(HoneyChart),
            new PropertyMetadata(null, (d, e) => ((HoneyChart)d).Attach((HoneyChartViewModel)e.OldValue, (HoneyChartViewModel)e.NewValue)));
        public HoneyChartViewModel Chart { get => (HoneyChartViewModel)GetValue(ChartProperty); set => SetValue(ChartProperty, value); }

        readonly ToolTip _tip = new ToolTip { Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse };
        Point? _mouse;
        List<(double x, double y, HoneyPoint p)> _xy = new List<(double, double, HoneyPoint)>();
        double _slot;
        string _seen;

        public HoneyChart() {
            Height = 190; ClipToBounds = true; ToolTip = _tip; ToolTipService.SetInitialShowDelay(this, 0);
            _tip.Opened += (s, e) => { if (Chart == null || Chart.IsLine || Chart.Bars.Count == 0) _tip.IsOpen = false; };
        }

        void Attach(HoneyChartViewModel old, HoneyChartViewModel now) {
            if (old != null) old.Redraw -= OnNewData;
            if (now != null) now.Redraw += OnNewData;
            InvalidateVisual();
        }

        /// <summary>New data (another range, or a new reading): redrawn, and faded in over 180 ms (at once with Motion Off).
        /// A new fade replaces a running one. Mouse moves redraw without a fade.</summary>
        void OnNewData() {
            InvalidateVisual();
            var c = Chart; string seen = c == null ? "" : c.Mode + "|" + c.Points.Count + "|" + c.Bars.Count + "|" + c.Summary + "|" + c.Empty;
            if (seen == _seen) return;   // the same picture again (a periodic update with nothing new): no fade
            _seen = seen;
            if (!Motion.Animate || !IsLoaded) return;
            BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo info) { base.OnRenderSizeChanged(info); InvalidateVisual(); }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e); _mouse = e.GetPosition(this);
            var c = Chart;
            if (c != null && !c.IsLine && c.Bars.Count > 0 && _slot > 0) {
                int i = (int)Math.Floor((_mouse.Value.X - Left) / _slot);
                _tip.Content = i >= 0 && i < c.Bars.Count ? c.Bars[i].Tip : null;
                if (_tip.Content == null) _tip.IsOpen = false;
            }
            if (c != null && c.IsLine) InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); _mouse = null; _tip.IsOpen = false; InvalidateVisual(); }

        Brush Res(string k) => (Brush)TryFindResource(k) ?? Brushes.Gray;
        FormattedText Text(string s, double size, Brush b) {
            var ff = (FontFamily)TryFindResource("F.Ui") ?? new FontFamily("Segoe UI");
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(ff, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
        void Label(DrawingContext dc, string s, double x, double y, double width, TextAlignment align, double opacity = 1) {
            var t = Text(s, 11, Res("B.Muted")); t.MaxTextWidth = Math.Max(1, width); t.TextAlignment = align;
            if (opacity < 1) dc.PushOpacity(opacity);
            dc.DrawText(t, new Point(x, y));
            if (opacity < 1) dc.Pop();
        }

        static double Nice(double max) {
            if (max <= 0) return 1;
            var pow = Math.Pow(10, Math.Floor(Math.Log10(max)));
            foreach (var f in new[] { 1, 2, 5, 10 }) if (f * pow >= max) return f * pow;
            return 10 * pow;
        }

        void Grid(DrawingContext dc, double w, double right, double plotH, double nice, bool labels, bool zeroOnly) {
            var dash = new Pen(Res("B.Border"), 1) { DashStyle = new DashStyle(new double[] { 2, 3 }, 0) };
            var solid = new Pen(Res("B.Border"), 1);
            foreach (var g in new[] { 0, 0.5, 1 }) {
                double y = Top + plotH * (1 - g);
                dc.DrawLine(g > 0 ? dash : solid, new Point(Left, y + 0.5), new Point(w - right, y + 0.5));
                string s = labels ? HoneyStats.Big(nice * g) : (g == 0 ? "0" : "");
                Label(dc, s, 0, y - 8, Left - 8, TextAlignment.Right);
            }
        }

        protected override void OnRender(DrawingContext dc) {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));   // so the mouse is seen everywhere
            var c = Chart; if (c == null) return;
            double W = ActualWidth < 50 ? 600 : ActualWidth, H = ActualHeight < 50 ? 190 : ActualHeight;
            var gold = Res("B.Gold");
            if (c.IsLine && c.Points.Count > 0) {
                const double right = 10;
                double plotW = W - Left - right, plotH = H - Bottom - Top;
                var pts = c.Points;
                DateTime t0 = pts[0].Time, t1 = pts[pts.Count - 1].Time;
                if (c.Mode == "15m") { t1 = DateTime.Now; t0 = t1.AddMinutes(-15); } else if (c.Mode == "1h") { t1 = DateTime.Now; t0 = t1.AddHours(-1); }
                double span = Math.Max(1, (t1 - t0).TotalSeconds);
                double max = pts.Max(p => p.Earned), nice = Nice(max);
                Grid(dc, W, right, plotH, nice, max > 0, true);
                _xy = pts.Select(p => (Left + plotW * ((p.Time - t0).TotalSeconds / span), Top + plotH * (1 - (max > 0 ? p.Earned / nice : 0)), p)).ToList();
                var area = new StreamGeometry();
                using (var g = area.Open()) {
                    g.BeginFigure(new Point(_xy[0].x, Top + plotH), true, true);
                    foreach (var q in _xy) g.LineTo(new Point(q.x, q.y), false, false);
                    g.LineTo(new Point(_xy[_xy.Count - 1].x, Top + plotH), false, false);
                }
                dc.PushOpacity(0.14); dc.DrawGeometry(gold, null, area); dc.Pop();
                var line = new StreamGeometry();
                using (var g = line.Open()) { g.BeginFigure(new Point(_xy[0].x, _xy[0].y), false, false); foreach (var q in _xy.Skip(1)) g.LineTo(new Point(q.x, q.y), true, false); }
                dc.DrawGeometry(null, new Pen(gold, 2) { LineJoin = PenLineJoin.Round }, line);
                if (_xy.Count <= 30) foreach (var q in _xy) dc.DrawEllipse(gold, null, new Point(q.x, q.y), 3, 3);
                foreach (var f in new[] { 0, 0.5, 1 }) {
                    var s = t0.AddSeconds(span * f).ToString("HH:mm");
                    double lx = Left + plotW * f - (f == 0 ? 0 : f == 1 ? 60 : 30);
                    Label(dc, s, lx, Top + plotH + 4, 60, f == 0 ? TextAlignment.Left : f == 1 ? TextAlignment.Right : TextAlignment.Center);
                }
                if (_mouse.HasValue) {
                    var best = _xy.OrderBy(q => Math.Abs(q.x - _mouse.Value.X)).First();
                    dc.DrawLine(new Pen(Res("B.ControlBorder"), 1), new Point(best.x, Top), new Point(best.x, Top + plotH));
                    dc.DrawEllipse(gold, new Pen(Res("B.Card"), 2), new Point(best.x, best.y), 6, 6);
                    var txt = Text($"{best.p.Time:HH:mm}   +{HoneyStats.Big(best.p.Earned)} honey\nIn game: {HoneyStats.Big(best.p.Total)}", 12, Res("B.Text"));
                    double tw = txt.Width + 16, th = txt.Height + 10;
                    double tx = best.x + 12 + tw > W ? best.x - 12 - tw : best.x + 12;
                    dc.DrawRoundedRectangle(Res("B.Elevated"), new Pen(Res("B.Border"), 1), new Rect(tx, 6, tw, th), 6, 6);
                    dc.DrawText(txt, new Point(tx + 8, 11));
                }
                return;
            }
            var bars = c.Bars;
            if (bars.Count == 0) return;
            {
                double plotW = W - Left, plotH = H - Bottom - Top;
                double nice = Nice(bars.Max(b => b.Value));
                Grid(dc, W, 0, plotH, nice, true, false);
                _slot = plotW / bars.Count;
                double bw = Math.Max(4, Math.Min(36, _slot - Math.Max(2, _slot * 0.3)));
                for (int i = 0; i < bars.Count; i++) {
                    var b = bars[i]; double x = Left + _slot * i + (_slot - bw) / 2;
                    if (b.Value > 0) {
                        double h = Math.Max(2, plotH * b.Value / nice), r = Math.Min(4, bw / 2);
                        var geo = new StreamGeometry();
                        using (var g = geo.Open()) {   // rounded top corners, square on the baseline
                            double y0 = Top + plotH - h, y1 = Top + plotH;
                            g.BeginFigure(new Point(x, y1), true, true);
                            g.LineTo(new Point(x, y0 + r), false, false);
                            g.ArcTo(new Point(x + r, y0), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                            g.LineTo(new Point(x + bw - r, y0), false, false);
                            g.ArcTo(new Point(x + bw, y0 + r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                            g.LineTo(new Point(x + bw, y1), false, false);
                        }
                        dc.DrawGeometry(gold, null, geo);
                    }
                    if (b.Label != "") Label(dc, b.Label, Left + _slot * i + _slot / 2 - 30, Top + plotH + 4, 60, TextAlignment.Center, b.Future ? 0.5 : 1);
                }
            }
        }
    }
}
