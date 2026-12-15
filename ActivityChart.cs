using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Pulso;

internal sealed class PercentMetric
{
    readonly TextBlock number;
    readonly ProgressBar meter;
    bool hasValue;

    public PercentMetric(TextBlock number, ProgressBar meter) => (this.number, this.meter) = (number, meter);

    public void Set(double? value, bool animate)
    {
        if (value is double percent)
        {
            percent = Math.Clamp(percent, 0, 100);
            Motion.To(meter, RangeBase.ValueProperty, percent, 360, hasValue && animate ? null : percent);
            if (!hasValue)
            {
                number.SetBinding(TextBlock.TextProperty, new Binding(nameof(meter.Value)) { Source = meter, StringFormat = "{0:N0}%" });
                hasValue = true;
            }
        }
        else if (hasValue)
        {
            number.Text = "—";
            Motion.To(meter, RangeBase.ValueProperty, 0, 250, animate ? null : 0);
            hasValue = false;
        }
    }
}

internal record ActivityPoint(DateTime Time, double Cpu, double Ram);

internal sealed class ActivityChart : FrameworkElement
{
    public const int Capacity = 45;
    const double Inset = 6;
    static readonly DependencyProperty OffsetProperty = DependencyProperty.Register(
        nameof(Offset), typeof(double), typeof(ActivityChart), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    readonly IReadOnlyList<ActivityPoint> points;
    readonly Action<ActivityPoint?> inspect;
    readonly Pen guide, cursor, cpu, ram;
    int selected = -1;

    public ActivityChart(IReadOnlyList<ActivityPoint> points, Action<ActivityPoint?> inspect, Brush grid, Brush cpuColor, Brush ramColor)
    {
        (this.points, this.inspect) = (points, inspect);
        guide = new Pen(grid, 1);
        cursor = new Pen(Brushes.SlateGray, 1) { DashStyle = DashStyles.Dash };
        cpu = new Pen(cpuColor, 2.1);
        ram = new Pen(ramColor, 2.1);
        Focusable = true;
        Cursor = Cursors.Cross;
        AutomationProperties.SetName(this, L.T("Histórico de utilização de CPU e RAM"));
        AutomationProperties.SetHelpText(this, L.T("Use as setas para consultar cada amostra."));
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    double Offset => (double)GetValue(OffsetProperty);
    double Step => Math.Max(1, ActualWidth - 2 * Inset) / (Capacity - 1);
    double X(int index) => Inset + Step * (Capacity - points.Count + index + Offset);
    double Y(double value) => Inset + Math.Max(1, ActualHeight - 2 * Inset) * (1 - value / 100);

    public void Advance(bool discardedOldest)
    {
        if (IsMouseOver) InspectAt(Mouse.GetPosition(this).X);
        else if (IsKeyboardFocused && selected >= 0) Select(Math.Max(0, selected - (discardedOldest ? 1 : 0)));
        Motion.To(this, OffsetProperty, 0, 420, points.Count > 1 && selected < 0 ? 1 : 0);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        InspectAt(e.GetPosition(this).X);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsKeyboardFocused) Select(-1);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        InspectAt(e.GetPosition(this).X);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        if (selected < 0) Select(points.Count - 1);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        if (!IsMouseOver) Select(-1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is not (Key.Left or Key.Right or Key.Home or Key.End) || points.Count == 0) return;
        int index = e.Key switch
        {
            Key.Home => 0,
            Key.End => points.Count - 1,
            Key.Left => Math.Max(0, selected - 1),
            _ => Math.Min(points.Count - 1, selected + 1)
        };
        Select(index);
        e.Handled = true;
    }

    void InspectAt(double x)
    {
        if (points.Count > 0) Select(Math.Clamp((int)Math.Round((x - X(0)) / Step), 0, points.Count - 1));
    }

    void Select(int index)
    {
        // Snap the graph into place before showing the requested reading.
        if (index >= 0) Motion.To(this, OffsetProperty, 0, 0, 0);
        selected = index;
        var point = index >= 0 && index < points.Count ? points[index] : null;
        inspect(point);
        if (IsKeyboardFocused && point is not null)
            AutomationProperties.SetHelpText(this, $"{point.Time:HH:mm:ss}. CPU {point.Cpu:N0}%. RAM {point.Ram:N0}%.");
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        drawing.DrawRectangle(Brushes.Transparent, null, bounds);
        drawing.PushClip(new RectangleGeometry(bounds));
        for (int i = 0; i <= 4; i++)
        {
            double y = Y(i * 25);
            drawing.DrawLine(guide, new Point(Inset, y), new Point(ActualWidth - Inset, y));
        }
        if (points.Count > 0)
        {
            DrawTrace(drawing, ram, point => point.Ram);
            DrawTrace(drawing, cpu, point => point.Cpu);
            int index = selected >= 0 && selected < points.Count ? selected : points.Count - 1;
            double x = X(index);
            if (selected >= 0) drawing.DrawLine(cursor, new Point(x, Y(100)), new Point(x, Y(0)));
            drawing.DrawEllipse(ram.Brush, null, new Point(x, Y(points[index].Ram)), 3.2, 3.2);
            drawing.DrawEllipse(cpu.Brush, null, new Point(x, Y(points[index].Cpu)), 3.2, 3.2);
        }
        drawing.Pop();
    }

    void DrawTrace(DrawingContext drawing, Pen pen, Func<ActivityPoint, double> read)
    {
        for (int i = 1; i < points.Count; i++)
            drawing.DrawLine(pen, new Point(X(i - 1), Y(read(points[i - 1]))), new Point(X(i), Y(read(points[i]))));
    }
}
