using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GuitarDsp.App.Controls;

public sealed class TunerMeter : FrameworkElement
{
    public static readonly DependencyProperty CentsProperty = DependencyProperty.Register(nameof(Cents), typeof(double), typeof(TunerMeter),
        new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Cents { get => (double)GetValue(CentsProperty); set => SetValue(CentsProperty, value); }
    public TunerMeter() { Height = 70; MinWidth = 240; }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double left = 18, right = Math.Max(19, ActualWidth - 18), center = (left + right) / 2, width = right-left;
        var dim = new SolidColorBrush(Color.FromRgb(139,151,164)); var green = new SolidColorBrush(Color.FromRgb(118,208,164));
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(19,24,27)), null, new Rect(left, 22, width, 17), 5, 5);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(36,74,58)), null, new Rect(center-width*.03, 20, width*.06, 21));
        for (int n = -50; n <= 50; n += 5) {
            double x = center + n / 100.0 * width;
            dc.DrawLine(new Pen(n == 0 ? green : dim, n == 0 ? 2 : 1), new(x, n % 25 == 0 ? 17 : 24), new(x, 41));
            if (n % 25 == 0) {
                string label = n == 0 ? "0" : n.ToString("+0;-0", CultureInfo.InvariantCulture);
                var text = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, dim, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(text, new(x-text.Width/2, 46));
            }
        }
        if (!double.IsFinite(Cents)) return;
        double at = center + Math.Clamp(Cents, -50, 50) / 100 * width;
        Brush brush = Math.Abs(Cents) <= 3 ? green : new SolidColorBrush(Color.FromRgb(239,179,91));
        var path = new StreamGeometry();
        using (var g = path.Open()) { g.BeginFigure(new(at-6, 4), true, true); g.LineTo(new(at+6,4), true, false); g.LineTo(new(at,16), true, false); }
        dc.DrawGeometry(brush, null, path); dc.DrawLine(new Pen(brush, 2), new(at,16), new(at,42));
    }
}
