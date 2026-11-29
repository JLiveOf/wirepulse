using Avalonia.Controls;
using Avalonia.Media;

namespace WirePulse;

internal sealed class MediaBackground : Panel, IDisposable
{
    readonly BackdropMedia media = new();
    readonly Border shade = new() { Background = Brushes.Black, IsHitTestVisible = false };
    readonly Border flash = new() { Background = Brushes.White, IsHitTestVisible = false };
    double pulse, intensity;
    public long VideoFrames => media.VideoFrames;
    public MediaBackground()
    {
        Children.Add(media);
        Children.Add(shade);
        Children.Add(flash);
        shade.Opacity = flash.Opacity = 0;
    }

    public void Configure(SceneItem item)
    {
        media.SetSource(item.Asset);
        shade.Opacity = item.Asset.Length > 0 ? item.MediaDim / 100 : 0;
        intensity = item.MediaPulse && item.Asset.Length > 0 ? item.MediaPulseIntensity / 100 : 0;
        if (intensity == 0) flash.Opacity = pulse = 0;
    }

    public void Advance(double time, double dt, bool paused, SpectrumFrame audio)
    {
        media.Advance(time, paused);
        if (intensity == 0) return;
        double beat = !paused && audio.Age < .45 ? Math.Clamp(audio.Beat, 0, 1) * Math.Exp(-audio.Age * 8) : 0;
        pulse = Math.Max(beat, pulse * Math.Exp(-Math.Clamp(dt, 0, .2) * 7));
        if (pulse < .003) pulse = 0;
        flash.Opacity = pulse * intensity * .35;
    }

    public void Suspend(bool paused) => media.Suspend(paused);
    public void Dispose() => media.Dispose();
}
