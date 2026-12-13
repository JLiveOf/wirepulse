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
        CaptureReportSample();
        var platform = OperatingSystem.IsWindows() ? "Windows" : "Linux";
        var diagnostics = string.Join("\n", sessionReport.Select(line => "    " + line));
        var body = $"## What happened?\n\n\n## How can we reproduce it?\n\n\n## Session diagnostics\n\n    WirePulse {UpdateService.BuildVersion} | {platform} {Environment.OSVersion.Version}\n{diagnostics}";
        var url = "https://github.com/JLiveOf/wirepulse/issues/new?body=" + Uri.EscapeDataString(body);
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
