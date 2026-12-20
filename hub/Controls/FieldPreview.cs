// Sketch of a field's pattern and sprinkler spot, not to scale. Copyright (C) Arikawashi. GPL-3.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using WaggleHub.Services;
using WaggleHub.ViewModels;

namespace WaggleHub.Controls {
    public class FieldPreview : FrameworkElement {
        const double W = 280, H = 200;
        public static readonly DependencyProperty PanelProperty = DependencyProperty.Register(nameof(Panel), typeof(FieldPanel), typeof(FieldPreview),
            new PropertyMetadata(null, (d, e) => ((FieldPreview)d).Attach((FieldPanel)e.OldValue, (FieldPanel)e.NewValue)));
        public FieldPanel Panel { get => (FieldPanel)GetValue(PanelProperty); set => SetValue(PanelProperty, value); }

        public FieldPreview() { Width = W; Height = H; }

        void Attach(FieldPanel old, FieldPanel now) {
            if (old != null) old.PreviewChanged -= InvalidateVisual;
            if (now != null) now.PreviewChanged += InvalidateVisual;
            InvalidateVisual();
        }

        Brush Res(string key) => (Brush)TryFindResource(key) ?? Brushes.Gray;

        /// <summary>The pattern's points (also used by the self-test).</summary>
        public static List<Point> PatternPoints(string pattern, string sizeName, int reps) {
            var sizes = new Dictionary<string, double> { ["XS"] = 0.35, ["S"] = 0.5, ["M"] = 0.65, ["L"] = 0.8, ["XL"] = 0.95 };
            double size = sizes.TryGetValue(sizeName ?? "", out var s) ? s : 0.65;
            if (reps < 1) reps = 1;
            double pw = W * size, ph = H * size, ox = (W - pw) / 2, oy = (H - ph) / 2;
            var pts = new List<Point>();
            switch (pattern) {
                case "Squares":
                    for (int k = 0; k < reps; k++) {
                        double i = k * (pw / (2 * reps + 1)) * 0.9;
                        pts.Add(new Point(ox + i, oy + i)); pts.Add(new Point(ox + pw - i, oy + i)); pts.Add(new Point(ox + pw - i, oy + ph - i));
                        pts.Add(new Point(ox + i, oy + ph - i)); pts.Add(new Point(ox + i, oy + i + (pw / (2 * reps + 1)) * 0.9));
                    }
                    break;
                case "Diamonds": {
                    double cx = ox + pw / 2, cy = oy + ph / 2;
                    for (int k = 1; k <= reps; k++) {
                        double r = (double)k / reps;
                        pts.Add(new Point(cx, cy - ph / 2 * r)); pts.Add(new Point(cx + pw / 2 * r, cy)); pts.Add(new Point(cx, cy + ph / 2 * r));
                        pts.Add(new Point(cx - pw / 2 * r, cy)); pts.Add(new Point(cx, cy - ph / 2 * r));
                    }
                    break;
                }
                case "Stationary": break;
                case "Lines":
                    for (int k = 0; k <= reps * 2; k++) {
                        double x = ox + pw * k / (reps * 2);
                        if (k % 2 == 1) { pts.Add(new Point(x, oy + ph)); pts.Add(new Point(x, oy)); } else { pts.Add(new Point(x, oy)); pts.Add(new Point(x, oy + ph)); }
                    }
                    break;
                default: {
                    int steps = Math.Max(2, reps * 2);
                    for (int k = 0; k <= steps; k++) {
                        double y = oy + ph * k / steps;
                        if (k % 2 == 1) { pts.Add(new Point(ox + pw, y)); pts.Add(new Point(ox, y)); } else { pts.Add(new Point(ox, y)); pts.Add(new Point(ox + pw, y)); }
                    }
                    if ((pattern ?? "").IndexOf('X') >= 0) { pts.Add(new Point(ox + pw, oy)); pts.Add(new Point(ox, oy + ph)); }
                    break;
                }
            }
            return pts;
        }

        protected override void OnRender(DrawingContext dc) {
            var p = Panel; if (p == null) return;
            dc.DrawRoundedRectangle(Res("B.Input"), new Pen(Res("B.Border"), 1), new Rect(0, 0, W, H), 8, 8);
            var dot = new SolidColorBrush(Color.FromRgb(0x3B, 0x2F, 0x4E)); dot.Freeze();
            for (double x = 14; x < W; x += 22) for (double y = 14; y < H; y += 22) dc.DrawEllipse(dot, null, new Point(x + 1.5, y + 1.5), 1.5, 1.5);
            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            Typeface face = new Typeface(((FontFamily)TryFindResource("F.Ui")) ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var name = p.Name.Value;
            if (name == "None") {
                dc.DrawText(new FormattedText("No field selected", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 12, Res("B.Muted"), dpi), new Point(90, 90));
                return;
            }
            int.TryParse(p.Reps.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var reps); if (string.IsNullOrEmpty(p.Reps.Value)) reps = 3;
            var pts = PatternPoints(p.Pattern.Value, p.Size.Value, reps);
            if (pts.Count > 1) {
                var g = new StreamGeometry();
                using (var ctx = g.Open()) { ctx.BeginFigure(pts[0], false, false); for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, false); }
                g.Freeze();
                dc.PushOpacity(0.9);
                dc.DrawGeometry(null, new Pen(Res("B.Purple2"), 2) { LineJoin = PenLineJoin.Round }, g);
                dc.Pop();
            }
            int idx = Array.IndexOf(FieldData.SprinklerSpots, p.SprLoc.Value); if (idx < 0) idx = 4;
            int col = idx % 3, row = idx / 3;
            double sx = 26 + col * (W - 52) / 2, sy = 26 + row * (H - 52) / 2;
            dc.PushOpacity(0.18); dc.DrawEllipse(Res("B.Gold"), null, new Point(sx, sy), 17, 17); dc.Pop();
            dc.DrawEllipse(Res("B.Gold"), new Pen(Res("B.OnGold"), 2), new Point(sx, sy), 7, 7);
            dc.DrawText(new FormattedText($"{name}  ·  {p.Pattern.Value} {p.Size.Value}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 12, Res("B.Text"), dpi), new Point(12, H - 24));
        }
    }
}
