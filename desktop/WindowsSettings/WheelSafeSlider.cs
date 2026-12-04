using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace WirePulse.WindowsSettings;

internal sealed class WheelSafeSlider : Slider
{
    protected override void OnPointerWheelChanged(PointerRoutedEventArgs e)
    {
        e.Handled = true;
    }
}
