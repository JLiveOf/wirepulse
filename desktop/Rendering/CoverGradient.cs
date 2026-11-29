using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using SkiaSharp;

namespace WirePulse;

internal sealed class CoverGradient(MediaService media) : Control, IDisposable
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    static readonly Color[] Idle = [Color.Parse("#191529"), Color.Parse("#243564"), Color.Parse("#552a56")];
    const int WashCount = 7;
    const int FieldWidth = 128, FieldHeight = 96;
    readonly int[] pixels = new int[FieldWidth * FieldHeight];
    readonly WriteableBitmap field = new(new PixelSize(FieldWidth, FieldHeight), new Vector(96, 96),
        PixelFormat.Bgra8888, AlphaFormat.Premul);
    double previousPhase = -1, previousBlend = -1, previousBrightness = -1;
    Color[] palette = Idle, from = Idle;
    double blend = 1, pendingTime, pulse, previousPulse;
    public double Brightness { get; set; } = 80;
    CancellationTokenSource? request;
    string? key;
    double phase;
    bool disposed;

    public void Advance(double dt, bool paused, SpectrumFrame audio)
    {
        var track = media.Current;
        var nextKey = string.Join('|', track.Provider, track.Title, track.Artist, track.Album, track.Artwork);
        if (key != nextKey)
        {
            key = nextKey;
            request?.Cancel();
            request?.Dispose();
            request = new();
            if (track.ImageBytes is { Length: > 0 } || track.Artwork.Length > 0)
                _ = Load(track, request.Token);
            else SetPalette(Idle);
        }
        blend = Math.Min(1, blend + Math.Clamp(dt, 0, .1) * .85);
        if (!paused)
        {
            // Each wash has a different speed. Wrapping a shared angle would jump all the centers.
            phase += Math.Min(.1, dt) * .22;
            double onset = audio.Age < .5 ? Math.Clamp(audio.Beat, 0, 1) * Math.Exp(-audio.Age * 7) : 0;
            pulse = Math.Max(onset, pulse * Math.Exp(-Math.Clamp(dt, 0, .1) * 5));
            if (pulse < .004) pulse = 0;
        }
        pendingTime += Math.Clamp(dt, 0, .1);
        if (pendingTime >= 1d / 30)
        {
            pendingTime %= 1d / 30;
            if (previousPhase != phase || previousBlend != blend || previousBrightness != Brightness || previousPulse != pulse)
            {
                UpdateField();
                InvalidateVisual();
            }
        }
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
                var candidates = thumb.Pixels.Where(p => p.Alpha >= 128)
                    .GroupBy(p => (p.Red / 32, p.Green / 32, p.Blue / 32))
                    .Select(g => (Weight: Math.Sqrt(g.Count()), Ink: Color.FromRgb((byte)g.Average(p => p.Red),
                        (byte)g.Average(p => p.Green), (byte)g.Average(p => p.Blue))))
                    .OrderByDescending(c => c.Weight).ToArray();
                var buckets = new List<Color>();
                if (candidates.Length > 0)
                {
                    buckets.Add(candidates[0].Ink);
                    while (buckets.Count < 6)
                    {
                        var next = candidates
                            .Select(c => (c.Ink, Distance: buckets.Min(ink => Distance(ink, c.Ink)), c.Weight))
                            .Where(c => c.Distance > 900)
                            .OrderByDescending(c => c.Distance * c.Weight).FirstOrDefault();
                        if (next.Distance == 0) break;
                        buckets.Add(next.Ink);
                    }
                }
                if (buckets.Count == 0) return null;
                var shade = buckets[0];
                if (buckets.Count < 3) buckets.Add(Color.FromRgb((byte)(shade.R / 2), (byte)(shade.G / 2), (byte)(shade.B / 2)));
                if (buckets.Count < 3) buckets.Add(Color.FromRgb((byte)((shade.R + 255) / 2), (byte)((shade.G + 255) / 2), (byte)((shade.B + 255) / 2)));
                return buckets.ToArray();
            }, token);
            if (colors != null) await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (disposed || token.IsCancellationRequested) return;
                SetPalette(colors);
                InvalidateVisual();
            });
        }
        catch (Exception) { /* Artwork is optional and may disappear between tracks. */ }
    }

    static int Distance(Color a, Color b) =>
        (a.R-b.R)*(a.R-b.R) + (a.G-b.G)*(a.G-b.G) + (a.B-b.B)*(a.B-b.B);

    void SetPalette(Color[] next)
    {
        from = Enumerable.Range(0, WashCount + 1).Select(Sample).ToArray();
        palette = next;
        blend = 0;
    }

    Color Sample(int i)
    {
        var a = from[i % from.Length];
        var b = palette[i % palette.Length];
        double t = blend * blend * (3-2*blend);
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*t), (byte)(a.G+(b.G-a.G)*t), (byte)(a.B+(b.B-a.B)*t));
    }

    void UpdateField()
    {
        previousPhase = phase;
        previousBlend = blend;
        previousBrightness = Brightness;
        previousPulse = pulse;
        double light = Math.Clamp(Brightness / 100, 0, 1);
        var ground = Sample(0);
        Span<(double X, double Y, double InverseRadius, Color Ink)> washes = stackalloc (double, double, double, Color)[WashCount];
        for (int i = 0; i < WashCount; i++)
        {
            double a = phase * (.75 + i * .13) + i * 2.39996;
            double radius = .48 + .12 * Math.Sin(a * .77);
            washes[i] = (.5 + Math.Cos(a) * .52, .5 + Math.Sin(a * 1.19) * .49,
                1 / (radius * radius), Sample(i + 1));
        }
        for (int row = 0; row < FieldHeight; row++)
        for (int col = 0; col < FieldWidth; col++)
        {
            double x = col / (double)(FieldWidth - 1), y = row / (double)(FieldHeight - 1);
            double red = ground.R * .10, green = ground.G * .10, blue = ground.B * .10, weight = .10;
            foreach (var wash in washes)
            {
                double dx = x - wash.X, dy = y - wash.Y;
                double strength = Math.Max(0, 1 - (dx * dx + dy * dy) * wash.InverseRadius);
                strength *= strength;
                weight += strength;
                red += wash.Ink.R * strength;
                green += wash.Ink.G * strength;
                blue += wash.Ink.B * strength;
            }
            double average = (red * .2126 + green * .7152 + blue * .0722);
            double saturation = .18 * pulse;
            double factor = light * (1 + .10 * pulse) / weight;
            int Channel(double c) => (int)Math.Clamp((c + (c - average) * saturation) * factor, 0, 255);
            pixels[row * FieldWidth + col] = unchecked((int)0xff000000) |
                Channel(red) << 16 | Channel(green) << 8 | Channel(blue);
        }

        using var framebuffer = field.Lock();
        if (framebuffer.RowBytes == FieldWidth * 4)
            Marshal.Copy(pixels, 0, framebuffer.Address, pixels.Length);
        else
            for (int row = 0; row < FieldHeight; row++)
                Marshal.Copy(pixels, row * FieldWidth, framebuffer.Address + row * framebuffer.RowBytes, FieldWidth);
    }

    public override void Render(DrawingContext context) =>
        context.DrawImage(field, new Rect(field.Size), new Rect(Bounds.Size));

    public void Dispose()
    {
        disposed = true;
        field.Dispose();
        request?.Cancel();
        request?.Dispose();
    }
}
