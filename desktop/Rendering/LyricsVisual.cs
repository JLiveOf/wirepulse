using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace WirePulse;

internal sealed class LyricsVisual : Control
{
    const double TransitionSeconds = .42;
    const double SideOpacity = .47, SideScale = .86;
    readonly Dictionary<(string Text, bool Context), (FormattedText Text, Geometry? Glyphs)> layouts = [];
    SceneItem item = new();
    LyricsDisplay previous, current;
    Size layoutSize;
    double transition = 1, elapsed, dotTime;

    readonly record struct Row(string Text, int Id, int Index, bool Context, bool Dots)
    {
        public bool Visible => Dots || Text.Length > 0;
        public double Opacity => Index == 1 ? 1 : SideOpacity;
        public double Scale => Index == 1 ? 1 : SideScale;
    }

    public void Configure(SceneItem next)
    {
        item = next;
        layouts.Clear();
        InvalidateVisual();
    }

    public void Advance(LyricsDisplay next, double playbackTime, double dt, bool paused)
    {
        IsVisible = !item.HideMissingLyrics || !next.Hideable;
        bool changed = !SameRows(current, next);
        if (changed)
        {
            previous = current;
            transition = 0;
            layouts.Clear();
            if (next.Gap && !current.Gap) dotTime = 0;
        }

        current = next;
        bool wordMoved = current.Words is { Length: > 0 } && elapsed != playbackTime;
        if (!paused)
        {
            elapsed = playbackTime;
            if (next.Gap && next.Playing) dotTime += Math.Clamp(dt, 0, .1);
        }
        if (!paused && item.Gradients.GetValueOrDefault("color") is { IsMoving: true }) InvalidateVisual();
        if (!changed && transition >= 1 && (paused || (!wordMoved && !(next.Gap && next.Playing)))) return;
        transition = paused ? 1 : Math.Min(1, transition + Math.Clamp(dt, 0, .1) / TransitionSeconds);
        InvalidateVisual();
    }

    static bool SameRows(LyricsDisplay a, LyricsDisplay b) =>
        a.Previous == b.Previous && a.Current == b.Current && a.Next == b.Next &&
        a.Credit == b.Credit && a.LineId == b.LineId && a.HasContext == b.HasContext && a.Gap == b.Gap;

    static Row GetRow(LyricsDisplay frame, int index) => index switch
    {
        0 => new(frame.Previous ?? "", frame.LineId - (frame.Gap ? 0 : 1), 0, frame.HasContext, false),
        1 => new(frame.Current ?? "", frame.Gap ? int.MinValue : frame.LineId, 1, frame.HasContext, frame.Gap),
        _ => new(frame.Next ?? "", frame.LineId + 1, 2, frame.HasContext, false)
    };

    static bool Matches(Row a, Row b) => a.Visible && b.Visible &&
        a.Id == b.Id && a.Context == b.Context && a.Dots == b.Dots && a.Text == b.Text;

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        if (size.Width < 4 || size.Height < 4) return;
        if (size != layoutSize)
        {
            layoutSize = size;
            layouts.Clear();
        }

        double ease = 1 - Math.Pow(1 - transition, 3);
        double lyricHeight = size.Height;
        if (!string.IsNullOrEmpty(current.Credit))
        {
            var credit = new FormattedText(current.Credit, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, Typeface.Default, 10, Brushes.White) { MaxTextWidth = size.Width };
            lyricHeight = Math.Max(0, size.Height - credit.Height - 2);
            context.DrawText(credit, new Point((size.Width - credit.Width) / 2, lyricHeight));
        }
        var gradient = item.Gradients.GetValueOrDefault("color") ?? new();
        var ink = gradient.Brush(item.Color, size);
        double rowHeight = lyricHeight / 3;
        using var clip = context.PushClip(new Rect(0, 0, size.Width, lyricHeight));
        // Give each lyric one moving visual. A matched line changes position, scale and opacity together.
        for (int i = 0; i < 3; i++)
        {
            var row = GetRow(current, i);
            if (!row.Visible) continue;
            Row? origin = null;
            if (ease < 1)
                for (int j = 0; j < 3; j++)
                {
                    var other = GetRow(previous, j);
                    if (Matches(row, other)) { origin = other; break; }
                }

            if (origin is { } from)
                Draw(row, Mix(Center(from), Center(row), ease), Mix(from.Scale, row.Scale, ease),
                    Mix(from.Opacity, row.Opacity, ease));
            else
                Draw(row, Center(row) + (1 - ease) * rowHeight * .18, row.Scale, row.Opacity * ease);
        }

        if (ease >= 1) return;
        for (int i = 0; i < 3; i++)
        {
            var row = GetRow(previous, i);
            if (!row.Visible || Matches(row, GetRow(current, 0)) ||
                Matches(row, GetRow(current, 1)) || Matches(row, GetRow(current, 2))) continue;
            Draw(row, Center(row) - ease * rowHeight * .18, row.Scale, row.Opacity * (1 - ease), outgoing: true);
        }

        double Center(Row row) => row.Context ? (row.Index + .5) * rowHeight : lyricHeight / 2;

        void Draw(Row row, double center, double scale, double fade, bool outgoing = false)
        {
            if (fade <= .001) return;
            using var opacity = context.PushOpacity(fade);
            if (row.Dots)
            {
                double radius = Math.Clamp(rowHeight * .047, 2, 11);
                for (int i = 0; i < 3; i++)
                {
                    double wave = .48 + .52 * Math.Pow((1 + Math.Sin(dotTime * 5.5 - i * 1.2)) / 2, 2);
                    using var dotOpacity = context.PushOpacity(wave);
                    context.DrawEllipse(ink, null, new Point(size.Width / 2 + (i - 1) * radius * 3.2, center), radius, radius);
                }
                return;
            }

            var (label, glyphs) = Layout(row.Text, row.Context);
            var origin = new Point(size.Width * .03, center - label.Height / 2);
            var pivot = new Point(size.Width / 2, center);
            var transform = Matrix.CreateTranslation(-pivot.X, -pivot.Y) *
                Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(pivot.X, pivot.Y);
            using var transformed = context.PushTransform(transform);
            void PaintLine()
            {
                if (glyphs == null) { context.DrawText(label, origin); return; }
                using var translated = context.PushTransform(Matrix.CreateTranslation(origin.X, origin.Y));
                context.DrawGeometry(ink, null, glyphs);
            }

            // Fill the shaped line once, so font fallback does not restart the gradient on each run.
            if (!outgoing && row.Index == 1 && current.Words is { Length: > 0 } words)
                DrawSweep(context, label, origin, row.Text.Length, words, elapsed, PaintLine);
            else PaintLine();
        }

        (FormattedText Text, Geometry? Glyphs) Layout(string text, bool contextual)
        {
            if (layouts.TryGetValue((text, contextual), out var cached)) return cached;
            var typeface = new Typeface(item.Font == "System" ? FontFamily.Default : new FontFamily(item.Font),
                item.TextItalic ? FontStyle.Italic : FontStyle.Normal,
                item.TextBold || contextual ? FontWeight.SemiBold : FontWeight.Normal);
            double height = (contextual ? rowHeight : lyricHeight) * .92;
            double width = size.Width * .94;
            FormattedText Format(double fontSize) =>
                new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, Math.Max(.25, fontSize), ink)
                {
                    MaxTextWidth = width,
                    TextAlignment = item.TextAlign switch { "left" => TextAlignment.Left, "right" => TextAlignment.Right, _ => TextAlignment.Center }
                };
            FormattedText label;
            if (item.TextSize > 0) label = Format(item.TextSize);
            else
            {
                double low = .25, high = Math.Min(120, height * .74);
                label = Format(low);
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    double mid = (low + high) / 2;
                    var candidate = Format(mid);
                    if (candidate.Height <= height && candidate.Width <= width + .1) { low = mid; label = candidate; }
                    else high = mid;
                }
            }
            var entry = (label, gradient.Enabled ? label.BuildGeometry(default) : null);
            layouts[(text, contextual)] = entry;
            return entry;
        }
    }

    static void DrawSweep(DrawingContext context, FormattedText text, Point origin, int length, LyricWord[] words, double elapsed, Action draw)
    {
        if (elapsed >= words[^1].End)
        {
            draw();
            return;
        }
        using (context.PushOpacity(.45)) draw();

        int complete = 0;
        foreach (var word in words)
        {
            if (elapsed >= word.End) { complete = Math.Max(complete, word.Offset + word.Length); continue; }
            if (elapsed <= word.Start) break;
            complete = Math.Max(complete, word.Offset);
            if (text.BuildHighlightGeometry(origin, word.Offset, word.Length) is { } active)
            {
                var bounds = active.Bounds;
                double fraction = Math.Clamp((elapsed - word.Start) / (word.End - word.Start), 0, 1);
                using var range = context.PushGeometryClip(active);
                using var edge = context.PushClip(new Rect(bounds.X, bounds.Y, bounds.Width * fraction, bounds.Height));
                draw();
            }
            break;
        }

        if (complete > 0 && text.BuildHighlightGeometry(origin, 0, Math.Min(complete, length)) is { } sung)
        {
            using var range = context.PushGeometryClip(sung);
            draw();
        }
    }

    static double Mix(double a, double b, double t) => a + (b - a) * t;
}
