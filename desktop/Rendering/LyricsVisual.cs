using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WirePulse;

internal sealed class LyricsVisual : Control
{
    const double TransitionSeconds = .34;
    readonly Dictionary<(string Text, int Row, bool Context), FormattedText> layouts = [];
    SceneItem item = new();
    LyricsDisplay previous, current;
    Size layoutSize;
    double progress = 1;
    int direction;

    public void Configure(SceneItem next)
    {
        item = next;
        layouts.Clear();
        InvalidateVisual();
    }

    public void Advance(LyricsDisplay next, double dt, bool paused)
    {
        IsVisible = !item.HideMissingLyrics || !next.Hideable;
        bool changed = next != current;
        if (changed)
        {
            previous = current;
            current = next;
            direction = previous.HasContext && next.HasContext && previous.Current?.Length > 0 &&
                previous.Current == next.Previous ? 1 : previous.HasContext && next.HasContext &&
                previous.Current?.Length > 0 && previous.Current == next.Next ? -1 : 0;
            progress = 0;
            layouts.Clear();
        }
        if (!changed && progress >= 1) return;
        progress = paused ? 1 : Math.Min(1, progress + Math.Clamp(dt, 0, .1) / TransitionSeconds);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width < 4 || size.Height < 4) return;
        if (size != layoutSize)
        {
            layoutSize = size;
            layouts.Clear();
        }
        double ease = progress * progress * (3 - 2 * progress);
        using var clip = context.PushClip(new Rect(size));
        for (int row = 0; row < 3; row++)
        {
            string before = Line(previous, row), after = Line(current, row);
            double height = size.Height / 3;
            if (ease < 1 && before.Length > 0 &&
                (direction != 0 || before != after || previous.HasContext != current.HasContext))
                Draw(before, row, previous.HasContext, -direction * height * ease, 1 - ease);
            if (after.Length > 0)
                Draw(after, row, current.HasContext, direction * height * (1 - ease),
                    direction == 0 && before == after && previous.HasContext == current.HasContext ? 1 : ease);
        }

        void Draw(string text, int row, bool hasContext, double offset, double fade)
        {
            if (fade <= 0) return;
            double rowHeight = hasContext ? size.Height / 3 : size.Height;
            if (!layouts.TryGetValue((text, row, hasContext), out var label))
            {
                var typeface = new Typeface(item.Font == "System" ? FontFamily.Default : new FontFamily(item.Font),
                    item.TextItalic ? FontStyle.Italic : FontStyle.Normal,
                    row == 1 || item.TextBold ? FontWeight.SemiBold : FontWeight.Normal);
                var ink = (item.Gradients.GetValueOrDefault("color") ?? new()).Brush(item.Color, size);
                double limit = rowHeight * .92;
                double width = size.Width * .94;
                double high = Math.Min(120, limit * (row == 1 ? .74 : .59));
                FormattedText Layout(double fontSize) =>
                    new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, Math.Max(.25, fontSize), ink)
                    {
                        MaxTextWidth = width,
                        TextAlignment = item.TextAlign switch { "left" => TextAlignment.Left, "right" => TextAlignment.Right, _ => TextAlignment.Center }
                    };
                if (item.TextSize > 0) label = Layout(item.TextSize * (row == 1 ? 1 : .82));
                else
                {
                    double low = .25;
                    label = Layout(low);
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        double mid = (low + high) / 2;
                        var candidate = Layout(mid);
                        if (candidate.Height <= limit && candidate.Width <= width + .1) { low = mid; label = candidate; }
                        else high = mid;
                    }
                }
                layouts[(text, row, hasContext)] = label;
            }
            double y = (hasContext ? (row + .5) * rowHeight : size.Height / 2) - label.Height / 2 + offset;
            using var opacity = context.PushOpacity(fade * (row == 1 ? 1 : .48));
            context.DrawText(label, new Point(size.Width * .03, y));
        }
    }

    static string Line(LyricsDisplay value, int row) =>
        (row switch { 0 => value.Previous, 1 => value.Current, _ => value.Next }) ?? "";
}
