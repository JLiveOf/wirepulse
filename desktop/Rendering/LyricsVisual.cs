using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace WirePulse;

internal sealed class LyricsVisual : Control
{
    const double TransitionSeconds = .42;
    const double SideOpacity = .47, SideScale = .86;
    readonly Dictionary<(string Text, bool Context), (FormattedText Text, Geometry? Glyphs, TextLayout? Shape)> layouts = [];
    SceneItem item = new();
    LyricsDisplay previous, current;
    Size layoutSize;
    double transition = 1, elapsed, dotTime;
    readonly Dictionary<(int Offset,int Length),Geometry?> clips = [];
    FormattedText? activeLayout, creditLayout;
    string? creditText;
    Point activeOrigin;
    bool animate;

    internal static double Phase(double elapsed, double start, double until)
    {
        double span = until - start;
        if (span <= .08) return 1;
        return Math.Clamp((elapsed - start) / Math.Min(TransitionSeconds, span * .4), 0, 1);
    }

    readonly record struct Row(string Text, int Id, int Index, bool Context, bool Dots)
    {
        public bool Visible => Dots || Text.Length > 0;
        public double Opacity => Index == 1 ? 1 : SideOpacity;
        public double Scale => Index == 1 ? 1 : SideScale;
    }

    void ClearLayouts()
    {
        foreach (var entry in layouts.Values) entry.Shape?.Dispose();
        layouts.Clear();
        clips.Clear();
        activeLayout = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ClearLayouts();
        base.OnDetachedFromVisualTree(e);
    }

    public void Configure(SceneItem next)
    {
        item = next;
        ClearLayouts();
        InvalidateVisual();
    }

    public void Advance(LyricsDisplay next, double playbackTime, double dt, bool paused)
    {
        IsVisible = !item.HideMissingLyrics || !next.Hideable;
        bool changed = !ReferenceEquals(current.Timeline, next.Timeline) || !SameRows(current, next);
        double delta = playbackTime - elapsed;
        if (changed)
        {
            previous = current;
            animate = next.Timeline != null && ReferenceEquals(previous.Timeline, next.Timeline)
                && next.HasContext && previous.HasContext
                && next.LineId == previous.LineId + (next.Gap ? 0 : 1);
            if (layouts.Count >= 12) ClearLayouts();
        }
        if (paused || !next.Playing || delta < 0 || delta > .15) animate = false;
        current = next;
        elapsed = playbackTime;
        dotTime = Math.Max(0, playbackTime - next.Start);
        double phase = animate ? Phase(elapsed, next.Start, next.Until) : 1;
        bool moving = phase != transition || (delta != 0 && (next.Gap || next.Words is { Length: > 0 }));
        transition = phase;
        if (changed || moving || (!paused && item.Gradients.GetValueOrDefault("color") is { IsMoving: true }))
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
            creditLayout = null;
            ClearLayouts();
        }

        double ease = 1 - Math.Pow(1 - transition, 3);
        double lyricHeight = size.Height;
        if (!string.IsNullOrEmpty(current.Credit))
        {
            if (creditText != current.Credit) { creditLayout = null; creditText = current.Credit; }
            var credit = creditLayout ??= new FormattedText(current.Credit, CultureInfo.CurrentCulture,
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
                    row.Index == 1 ? 1 : Mix(from.Opacity, row.Opacity, ease));
            else
                Draw(row, Center(row) + (1 - ease) * rowHeight * .18, row.Scale, row.Index == 1 ? 1 : row.Opacity * ease);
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

            var (label, glyphs, shape) = Layout(row.Text, row.Context);
            var origin = new Point(size.Width * .03, center - label.Height / 2);
            var pivot = new Point(size.Width / 2, center);
            // Bound transient glyph raster sizes on CPU Skia. Keep translation,
            // timing, endpoint scales and the word sweep continuous.
            if (OperatingSystem.IsLinux() && scale > SideScale && scale < 1)
            {
                double steps = Math.Max(24, Math.Ceiling((1 - SideScale) * label.Height * 4));
                scale = SideScale + (1 - SideScale) * Math.Round((scale-SideScale)*steps)/steps;
            }
            var transform = Matrix.CreateTranslation(-pivot.X, -pivot.Y) *
                Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(pivot.X, pivot.Y);
            using var transformed = context.PushTransform(transform);
            void PaintLine()
            {
                if (shape != null) { shape.Draw(context,origin); return; }
                if (glyphs == null) { context.DrawText(label,origin); return; }
                using var translated = context.PushTransform(Matrix.CreateTranslation(origin.X, origin.Y));
                context.DrawGeometry(ink, null, glyphs);
            }

            // Fill the shaped line once, so font fallback does not restart the gradient on each run.
            if (!outgoing && row.Index == 1 && current.Words is { Length: > 0 } words)
                DrawSweep(context, label, shape, origin, row.Text.Length, words, elapsed, PaintLine);
            else PaintLine();
        }

        (FormattedText Text, Geometry? Glyphs, TextLayout? Shape) Layout(string text, bool contextual)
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
            double chosen = item.TextSize;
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
                chosen = low;
            }
            var glyphs = gradient.Enabled ? label.BuildGeometry(default) : null;
            TextLayout? shape = null;
            if (!gradient.Enabled)
            {
                shape = new TextLayout(text,typeface,Math.Max(.25,chosen),ink,label.TextAlignment,
                    TextWrapping.Wrap,maxWidth:width);
                if (Math.Abs(shape.Height-label.Height)>.01 || Math.Abs(shape.Width-label.Width)>.01)
                {
                    shape.Dispose();
                    shape = null;
                }
            }
            var entry = (label,glyphs,shape);
            layouts[(text, contextual)] = entry;
            return entry;
        }
    }

    static bool AllEnded(LyricWord[] words,double time)
    {
        foreach (var word in words) if (word.End > time) return false;
        return true;
    }

    void DrawSweep(DrawingContext context, FormattedText text, TextLayout? shape, Point origin, int length, LyricWord[] words, double elapsed, Action draw)
    {
        if (activeLayout != text || activeOrigin != origin)
        {
            activeLayout = text;
            activeOrigin = origin;
            clips.Clear();
        }
        Geometry? Clip(int offset,int count)
        {
            if (!clips.TryGetValue((offset,count),out var clip))
            {
                if (clips.Count >= 128) clips.Clear();
                if (shape != null)
                {
                    var rects = shape.HitTestTextRange(offset, count).Take(2).ToList();
                    if (rects.Count == 1) clip = new RectangleGeometry(rects[0].Translate(new Vector(origin.X,origin.Y)));
                }
                clips[(offset,count)] = clip ??= text.BuildHighlightGeometry(origin, offset, count);
            }
            return clip;
        }
        if (elapsed >= words[^1].End && AllEnded(words,elapsed))
        {
            draw();
            return;
        }
        using (context.PushOpacity(.45)) draw();

        int complete = 0;
        bool prefix = true;
        foreach (var word in words)
        {
            if (prefix && elapsed >= word.End) { complete = word.Offset + word.Length; continue; }
            if (prefix && elapsed > word.Start) complete = word.Offset;
            prefix = false;
            if (elapsed <= word.Start || Clip(word.Offset, word.Length) is not { } active) continue;
            var bounds = active.Bounds;
            double fraction = word.Progress(elapsed);
            using var range = active is RectangleGeometry ? default : context.PushGeometryClip(active);
            using var edge = context.PushClip(new Rect(bounds.X, bounds.Y, bounds.Width * fraction, bounds.Height));
            draw();
        }
        if (complete > 0 && Clip(0, Math.Min(complete, length)) is { } sung)
        {
            using var range = sung is RectangleGeometry ? context.PushClip(sung.Bounds) : context.PushGeometryClip(sung);
            draw();
        }
    }

    static double Mix(double a, double b, double t) => a + (b - a) * t;
}
