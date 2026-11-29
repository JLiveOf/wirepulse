using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SkiaSharp;

namespace WirePulse;

internal sealed class CoverGradient(MediaService media) : Control, IDisposable
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    static readonly Color[] Idle = [Color.Parse("#191529"), Color.Parse("#243564"), Color.Parse("#552a56")];
    readonly GradientStop[] stops = [new(), new(), new(), new()];
    readonly LinearGradientBrush brush = new();
    Color[] palette = Idle;
    CancellationTokenSource? request;
    string? key;
    double phase;
    bool disposed;

    public void Advance(double dt, bool paused)
    {
        var track = media.Current;
        var nextKey = string.Join('|', track.Provider, track.Title, track.Artist, track.Album, track.Artwork);
        if (key != nextKey)
        {
            key = nextKey;
            request?.Cancel();
            request?.Dispose();
            request = new();
            palette = Idle;
            _ = Load(track, request.Token);
        }
        if (!paused) phase = (phase + Math.Min(.1, dt) * .22) % (Math.PI * 2);
        InvalidateVisual();
    }

    async Task Load(Track track, CancellationToken token)
    {
        try
        {
            var colors = await Task.Run(async () =>
            {
                var bytes = track.ImageBytes;
                if (bytes == null && Uri.TryCreate(track.Artwork, UriKind.Absolute, out var url))
                {
                    if (url.Scheme == "https") bytes = await Http.GetByteArrayAsync(url, token);
                    else if (url.IsFile && new FileInfo(url.LocalPath).Length < 20_000_000)
                        bytes = await File.ReadAllBytesAsync(url.LocalPath, token);
                }
                if (bytes is not { Length: > 0 and < 20_000_000 }) return null;
                using var source = SKBitmap.Decode(bytes);
                if (source == null) return null;
                using var thumb = source.Resize(new SKImageInfo(32, 32), new SKSamplingOptions(SKFilterMode.Linear));
                if (thumb == null) return null;
                var buckets = thumb.Pixels.Where(p => p.Alpha >= 128)
                    .GroupBy(p => (p.Red / 48, p.Green / 48, p.Blue / 48))
                    .OrderByDescending(g => g.Count())
                    .Take(4)
                    .Select(g => Color.FromRgb((byte)g.Average(p => p.Red),
                        (byte)g.Average(p => p.Green), (byte)g.Average(p => p.Blue)))
                    .ToList();
                if (buckets.Count == 0) return null;
                var shade = buckets[0];
                if (buckets.Count < 3) buckets.Add(Color.FromRgb((byte)(shade.R / 2), (byte)(shade.G / 2), (byte)(shade.B / 2)));
                if (buckets.Count < 3) buckets.Add(Color.FromRgb((byte)((shade.R + 255) / 2), (byte)((shade.G + 255) / 2), (byte)((shade.B + 255) / 2)));
                return buckets.ToArray();
            }, token);
            if (colors != null) await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (disposed || token.IsCancellationRequested) return;
                palette = colors;
                InvalidateVisual();
            });
        }
        catch (Exception) { /* Artwork is optional and may disappear between tracks. */ }
    }

    public override void Render(DrawingContext context)
    {
        if (brush.GradientStops.Count != palette.Length)
        {
            brush.GradientStops.Clear();
            for (int i = 0; i < palette.Length; i++) brush.GradientStops.Add(stops[i]);
        }
        for (int i = 0; i < palette.Length; i++)
        {
            stops[i].Color = palette[i];
            stops[i].Offset = i / (double)(palette.Length - 1);
        }
        double x = Math.Cos(phase) * .57, y = Math.Sin(phase) * .57;
        brush.StartPoint = new RelativePoint(.5-x, .5-y, RelativeUnit.Relative);
        brush.EndPoint = new RelativePoint(.5+x, .5+y, RelativeUnit.Relative);
        context.FillRectangle(brush, new Rect(Bounds.Size));
    }

    public void Dispose()
    {
        disposed = true;
        request?.Cancel();
        request?.Dispose();
    }
}
