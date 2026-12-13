using System.Diagnostics;

namespace WirePulse;

public sealed partial class App
{
    readonly Queue<string> sessionReport = new();

    void CaptureReportSample()
    {
        var frame = spectrum.Snapshot();
        var track = media.Current;
        var provider = track.Provider is "Apple Music" or "Spotify" or "Cider" or "Firefox" or "Chrome"
            ? track.Provider : "other";
        var fps = walls.FirstOrDefault()?.View.Statistics.Fps ?? 0;
        var line = FormattableString.Invariant(
            $"[{DateTime.UtcNow:HH:mm:ss} UTC] rate={frame.SampleRate} fft={frame.FftSize} focus={settings.FocusMusicAudio} provider={provider} playing={track.Playing} displays={walls.Count} drawFps={fps:F1}");
        if (sessionReport.Count >= 10) sessionReport.Dequeue();
        sessionReport.Enqueue(line);
        RecoverySession.Append(line);
    }

    internal void OpenBugReport()
    {
        const string url = "https://github.com/JLiveOf/wirepulse/issues/new";
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
