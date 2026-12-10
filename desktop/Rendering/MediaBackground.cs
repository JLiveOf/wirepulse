using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace WirePulse;

internal sealed class MediaBackground : Panel, IDisposable
{
    readonly BackdropMedia media = new();
    readonly Border shade = new() { Background = Brushes.Black, IsHitTestVisible = false };
    readonly Border flash = new() { Background = Brushes.White, IsHitTestVisible = false };
    readonly bool systemWallpaper;
    string systemPath = "";
    bool disposed;
    SceneItem? currentItem;
    double pulse, intensity;
    internal bool IsVideo=>media.HasVideo;
    public long VideoFrames => media.VideoFrames;
    public MediaBackground(bool systemWallpaper = false)
    {
        this.systemWallpaper = systemWallpaper;
        Children.Add(media);
        Children.Add(shade);
        Children.Add(flash);
        shade.Opacity = flash.Opacity = 0;
        if (systemWallpaper) _ = LoadSystemWallpaperAsync();
    }

    public void Configure(SceneItem item)
    {
        currentItem = item;
        string path = systemWallpaper ? systemPath : item.Asset;
        media.SetSource(path);
        shade.Opacity = path.Length > 0 ? item.MediaDim / 100 : 0;
        intensity = item.MediaPulse && path.Length > 0 ? item.MediaPulseIntensity / 100 : 0;
        if (intensity == 0) flash.Opacity = pulse = 0;
    }

    async Task LoadSystemWallpaperAsync()
    {
        try
        {
            string? path = await Task.Run(DesktopWallpaper.CurrentAsync);
            if (path == null) return;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (disposed) return;
                systemPath = path;
                if (currentItem != null) Configure(currentItem);
            });
        }
        catch (Exception error) { System.Diagnostics.Trace.WriteLine(error); }
    }

    public void Advance(double time, double dt, bool paused, SpectrumFrame audio)
    {
        media.Advance(time, paused);
        if (intensity == 0) return;
        double beat = paused ? 0 : audio.Beat;
        pulse = Math.Max(beat, pulse * Math.Exp(-Math.Clamp(dt, 0, .2) * 7));
        if (pulse < .003) pulse = 0;
        flash.Opacity = pulse * intensity * .35;
    }

    public void Suspend(bool paused) => media.Suspend(paused);
    public void Dispose()
    {
        disposed = true;
        media.Dispose();
    }
}
