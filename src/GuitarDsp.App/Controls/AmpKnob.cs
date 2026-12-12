using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GuitarDsp.App.Controls;

public sealed class AmpKnob : RangeBase
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string), typeof(AmpKnob), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(nameof(Unit), typeof(string), typeof(AmpKnob), new FrameworkPropertyMetadata("dB", FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ResetValueProperty = DependencyProperty.Register(nameof(ResetValue), typeof(double), typeof(AmpKnob), new PropertyMetadata(0d));
    public static readonly DependencyProperty DisabledTextProperty = DependencyProperty.Register(nameof(DisabledText), typeof(string), typeof(AmpKnob), new FrameworkPropertyMetadata("—", FrameworkPropertyMetadataOptions.AffectsRender));
    public string Label { get => (string)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public double ResetValue { get => (double)GetValue(ResetValueProperty); set => SetValue(ResetValueProperty, value); }
    public string DisabledText { get => (string)GetValue(DisabledTextProperty); set => SetValue(DisabledTextProperty, value); }
    private Point _dragOrigin;
    private double _dragValue;
    private bool _dragging;
    private static readonly Brush Amber = FrozenBrush("#EFB35B"), Ivory = FrozenBrush("#EAE2CD"), Dim = FrozenBrush("#9B998F");

    public AmpKnob()
    {
        Height = 144; MinWidth = 80; Focusable = true; IsTabStop = true; Cursor = Cursors.Hand;
        SmallChange = .5; LargeChange = 3;
        ToolTipService.SetShowOnDisabled(this, true);
        IsEnabledChanged += (_, _) => { if (!IsEnabled) ReleaseMouseCapture(); InvalidateVisual(); };
        IsKeyboardFocusedChanged += (_, _) => InvalidateVisual();
    }
    private static Brush FrozenBrush(string hex) { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); brush.Freeze(); return brush; }
    protected override void OnValueChanged(double oldValue, double newValue) { base.OnValueChanged(oldValue, newValue); InvalidateVisual(); }
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo) { base.OnRenderSizeChanged(sizeInfo); InvalidateVisual(); }
    private static Point Polar(Point center, double radius, double degrees)
    {
        var angle = degrees * Math.PI / 180;
        return new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
    }
    private static Geometry Arc(Point center, double radius, double sweep)
    {
        var figure = new PathFigure { StartPoint = Polar(center, radius, -135), IsClosed = false };
        figure.Segments.Add(new ArcSegment(Polar(center, radius, -135 + sweep), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true));
        return new PathGeometry([figure]);
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc); dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        dc.PushOpacity(IsEnabled ? 1 : .36);
        var center = new Point(ActualWidth / 2, 63);
        Text(dc, Label, 11, Ivory, new(center.X, 1));
        for (int n = 0; n <= 10; n++) {
            double angle = -135 + n * 27;
            dc.DrawLine(new Pen(n == 5 ? Ivory : Dim, n == 5 ? 1.6 : 1), Polar(center, 38, angle), Polar(center, 42, angle));
        }
        Text(dc, "0", 9, Dim, Polar(center, 51, -135)); Text(dc, "10", 9, Dim, Polar(center, 51, 135));
        dc.DrawGeometry(null, new Pen(FrozenBrush("#111211"), 3.5), Arc(center, 34.5, 270));
        double portion = Maximum > Minimum ? (Value - Minimum) / (Maximum - Minimum) : 0;
        if (portion > .0001) dc.DrawGeometry(null, new Pen(Amber, 2.5), Arc(center, 34.5, Math.Clamp(portion, 0, 1) * 270));
        dc.DrawEllipse(FrozenBrush("#10110F"), new Pen(FrozenBrush("#77766B"), 1), center, 30, 30);
        var face = new RadialGradientBrush { Center = new(.34, .23), GradientOrigin = new(.27, .18), RadiusX = .85, RadiusY = .85 };
        face.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#77796D"), 0));
        face.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#35382F"), .4));
        face.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#151711"), 1));
        dc.DrawEllipse(face, new Pen(FrozenBrush("#25271F"), 1), center, 27.5, 27.5);
        var angleValue = -135 + portion * 270;
        dc.DrawLine(new Pen(FrozenBrush("#15160F"), 5), Polar(center, 8, angleValue), Polar(center, 24, angleValue));
        dc.DrawLine(new Pen(Ivory, 2.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Polar(center, 10, angleValue), Polar(center, 24, angleValue));
        dc.DrawEllipse(null, new Pen(FrozenBrush("#808274"), .6), center, 24.5, 24.5);
        var formatted = Unit == "dB" ? Value.ToString("+0.0;-0.0;0.0", CultureInfo.CurrentCulture) + " dB"
            : Value.ToString(Unit == "ms" ? "0" : "0.0", CultureInfo.CurrentCulture) + (string.IsNullOrEmpty(Unit) ? "" : " " + Unit);
        Text(dc, IsEnabled ? formatted : DisabledText, 12, IsEnabled ? Amber : Dim, new(center.X, 113));
        if (IsKeyboardFocused) dc.DrawRoundedRectangle(null, new Pen(Amber, 1), new Rect(2, 0, Math.Max(0, ActualWidth - 4), 138), 5, 5);
        dc.Pop();
    }
    private void Text(DrawingContext dc, string value, double size, Brush brush, Point centeredAt)
    {
        var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, new Point(centeredAt.X - text.Width / 2, centeredAt.Y));
    }
    public void ResetToDefault() { if (IsEnabled) Change(ResetValue); }
    private void Change(double value) => SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e); if (!IsEnabled) return;
        Focus(); e.Handled = true;
        if (e.ClickCount == 2) { ResetToDefault(); return; }
        _dragOrigin = e.GetPosition(this); _dragValue = Value; _dragging = CaptureMouse(); Cursor = Cursors.SizeNS;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging || !IsEnabled) return;
        double fine = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? .1 : 1;
        double step = SmallChange * fine;
        double next = _dragValue + (_dragOrigin.Y - e.GetPosition(this).Y) / 150 * (Maximum - Minimum) * fine;
        Change(step > 0 ? Math.Round(next / step) * step : next); e.Handled = true;
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); if (_dragging) { ReleaseMouseCapture(); e.Handled = true; } }
    protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); _dragging = false; Cursor = Cursors.Hand; }
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e); if (!IsEnabled) return;
        Change(Value + e.Delta / 120.0 * SmallChange * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? .1 : 1)); e.Handled = true;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (!IsEnabled) return;
        double step = SmallChange * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? .1 : 1);
        switch (e.Key) {
            case Key.Up: case Key.Right: Change(Value + step); break;
            case Key.Down: case Key.Left: Change(Value - step); break;
            case Key.PageUp: Change(Value + LargeChange); break;
            case Key.PageDown: Change(Value - LargeChange); break;
            case Key.Home: Change(Minimum); break;
            case Key.End: Change(Maximum); break;
            default: return;
        }
        e.Handled = true;
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new KnobPeer(this);
    private sealed class KnobPeer(AmpKnob owner) : FrameworkElementAutomationPeer(owner), IRangeValueProvider
    {
        protected override string GetClassNameCore() => nameof(AmpKnob);
        protected override string GetNameCore() => owner.Label;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
        public override object? GetPattern(PatternInterface pattern) => pattern == PatternInterface.RangeValue ? this : base.GetPattern(pattern);
        public bool IsReadOnly => !owner.IsEnabled;
        public double LargeChange => owner.LargeChange;
        public double Maximum => owner.Maximum;
        public double Minimum => owner.Minimum;
        public double SmallChange => owner.SmallChange;
        public double Value => owner.Value;
        public void SetValue(double value)
        {
            if (!owner.IsEnabled) throw new ElementNotEnabledException();
            if (!double.IsFinite(value) || value < Minimum || value > Maximum) throw new ArgumentOutOfRangeException(nameof(value));
            owner.Change(value);
        }
    }
}
