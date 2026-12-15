using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace WirePulse.WindowsSettings;

internal sealed class WheelSafeSlider : Slider
{
    protected override void OnPointerWheelChanged(PointerRoutedEventArgs e)
    {
        // Preserve the dial value and let the nearest scrollable panel consume the wheel.
        double delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
        for (DependencyObject? parent = VisualTreeHelper.GetParent(this);
             parent != null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is not ScrollViewer scroll || scroll.ScrollableHeight <= 0) continue;
            const double pixelsPerNotch = 48;
            double offset = Math.Clamp(scroll.VerticalOffset - delta / 120 * pixelsPerNotch, 0, scroll.ScrollableHeight);
            if (offset == scroll.VerticalOffset) continue;
            if (scroll.ChangeView(null, offset, null, disableAnimation: true))
            {
                e.Handled = true;
                return;
            }
        }
        // Deliberately omit the Slider implementation so a wheel cannot edit the dial.
        e.Handled = false;
    }
}
