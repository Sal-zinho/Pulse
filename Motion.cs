using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Pulso;

internal static class Motion
{
    public static void To(Animatable target, DependencyProperty property, double end, int milliseconds, double? start = null)
    {
        double from = start ?? (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, end);
        if (Ease(from, end, milliseconds) is { } animation) target.BeginAnimation(property, animation);
    }

    public static void To(UIElement target, DependencyProperty property, double end, int milliseconds, double? start = null)
    {
        double from = start ?? (double)target.GetValue(property);
        target.BeginAnimation(property, null);
        target.SetValue(property, end);
        if (Ease(from, end, milliseconds) is { } animation) target.BeginAnimation(property, animation);
    }

    static DoubleAnimation? Ease(double start, double end, int milliseconds) => start != end ? new DoubleAnimation
    {
        From = start, To = end, Duration = TimeSpan.FromMilliseconds(milliseconds), FillBehavior = FillBehavior.HoldEnd,
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
    } : null;
}

public sealed class MotionButton : Button
{
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("Frame") is Border frame)
            frame.RenderTransform = new ScaleTransform();
        UpdateFeedback();
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        UpdateFeedback();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        UpdateFeedback();
    }

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        UpdateFeedback();
    }

    void UpdateFeedback()
    {
        if (GetTemplateChild("Frame") is Border { RenderTransform: ScaleTransform scale })
        {
            double amount = IsPressed ? .975 : 1;
            Motion.To(scale, ScaleTransform.ScaleXProperty, amount, 115);
            Motion.To(scale, ScaleTransform.ScaleYProperty, amount, 115);
        }
        if (GetTemplateChild("Highlight") is Border overlay)
            Motion.To(overlay, OpacityProperty, IsPressed ? .32 : IsMouseOver ? .23 : 0, 150);
    }
}

public sealed class SwitchButton : ToggleButton
{
    public string OffLabel { get; } = L.T("Desligado");
    public string OnLabel { get; } = L.T("Ligado");

    protected override AutomationPeer OnCreateAutomationPeer() => new SwitchPeer(this);
    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("Thumb") is FrameworkElement thumb)
            thumb.RenderTransform = new TranslateTransform(IsChecked == true ? 19 : 0, 0);
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        MoveThumb();
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        MoveThumb();
    }

    void MoveThumb()
    {
        if (GetTemplateChild("Thumb") is FrameworkElement { RenderTransform: TranslateTransform position })
            Motion.To(position, TranslateTransform.XProperty, IsChecked == true ? 19 : 0, 175);
    }

    sealed class SwitchPeer(SwitchButton button) : ToggleButtonAutomationPeer(button), IToggleProvider
    {
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Toggle ? this : base.GetPattern(patternInterface);

        void IToggleProvider.Toggle()
        {
            if (!IsEnabled()) throw new ElementNotEnabledException();
            button.Dispatcher.BeginInvoke(() =>
            {
                if (button.IsEnabled) button.OnClick();
            });
        }

        ToggleState IToggleProvider.ToggleState => button.IsChecked switch
        {
            true => ToggleState.On,
            false => ToggleState.Off,
            _ => ToggleState.Indeterminate
        };
    }
}
