using Avalonia.Controls;
using Avalonia.Input;

namespace WirePulse;

internal sealed class WheelSafeSlider : Slider
{
    protected override Type StyleKeyOverride => typeof(Slider);

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        e.Handled = !OperatingSystem.IsWindows();
    }
}
