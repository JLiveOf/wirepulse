using Avalonia.Controls;
using Avalonia.Input;

namespace WirePulse;

internal sealed class WheelSafeSlider : Slider
{
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        e.Handled = true;
    }
}
