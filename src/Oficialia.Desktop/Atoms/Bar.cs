using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Oficialia.Desktop.Atoms;

// One chart bar: a rectangle whose length is Value / Maximum, with the far end rounded and
// the base square. Drawn by hand instead of using a chart library: it is all these charts
// need, and it costs almost nothing on the old PCs.
public sealed class Bar : FrameworkElement
{
    private const double Radius = 4;

    public static readonly DependencyProperty ValueProperty = Register(nameof(Value), 0);
    public static readonly DependencyProperty MaximumProperty = Register(nameof(Maximum), 0);
    public static readonly DependencyProperty OrientationProperty = Register(nameof(Orientation), Orientation.Horizontal);
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);

    // Vertical bars: height of the largest one. Horizontal bars use the width they are given.
    public static readonly DependencyProperty FullHeightProperty = Register(nameof(FullHeight), 100.0);

    public int Value { get => (int)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    public int Maximum { get => (int)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }

    public double FullHeight { get => (double)GetValue(FullHeightProperty); set => SetValue(FullHeightProperty, value); }

    private static DependencyProperty Register<T>(string name, T initial) =>
        DependencyProperty.Register(name, typeof(T), typeof(Bar),
            new FrameworkPropertyMetadata(initial, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    // A vertical bar is as tall as its value, so the number above it rests on the bar.
    protected override Size MeasureOverride(Size availableSize) =>
        Orientation == Orientation.Vertical ? new Size(0, Length(FullHeight)) : new Size(0, 0);

    // Small values keep 2 px, so they do not look like zero.
    private double Length(double full) => Value <= 0 || Maximum <= 0 ? 0 : Math.Max(2, Math.Round(full * Value / Maximum));

    protected override void OnRender(DrawingContext drawing)
    {
        var vertical = Orientation == Orientation.Vertical;
        var size = vertical ? new Size(ActualWidth, ActualHeight) : new Size(Length(ActualWidth), ActualHeight);
        if (Value <= 0 || size.Width <= 0 || size.Height <= 0)
        {
            return;
        }

        // Drawn a bit longer than it is and cut at the base: only the far end looks rounded.
        var rounded = vertical ? new Rect(0, 0, size.Width, size.Height + Radius) : new Rect(-Radius, 0, size.Width + Radius, size.Height);
        drawing.PushClip(new RectangleGeometry(new Rect(size)));
        drawing.DrawRoundedRectangle(Fill, null, rounded, Radius, Radius);
        drawing.Pop();
    }
}
