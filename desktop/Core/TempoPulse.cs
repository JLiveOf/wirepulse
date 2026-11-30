using System.Diagnostics;

namespace WirePulse;

internal sealed class TempoPulse
{
    readonly object sync = new();
    Track? previous;
    double time, phase, tempo;

    public (double Bpm, double Pulse) Read(Track track, SpectrumFrame audio, double now)
    {
        double bpm = PlaybackTempo.Valid(PlaybackTempo.Resolve(track, audio.Age < 2 ? audio.Bpm : 0));
        if (track.Title.Length > 0 && !track.Playing) bpm = 0;
        lock (sync)
        {
            bool changed = previous == null || previous.Provider != track.Provider ||
                previous.Title != track.Title || previous.Artist != track.Artist || previous.Album != track.Album;
            if (bpm == 0) phase = 0;
            else if (changed || tempo == 0) phase = track.Title.Length > 0 ? track.Elapsed * bpm / 60 % 1 : 0;
            else phase = (phase + Math.Max(0, now - time) * bpm / 60) % 1;
            time = now;
            tempo = bpm;
            previous = track;
            return (bpm, bpm > 0 ? Math.Exp(-phase * 7) : 0);
        }
    }
}

public sealed partial class MediaService
{
    readonly TempoPulse visualTempo = new();

    internal static double SoundPulse(SpectrumFrame audio, string channel)
    {
        if (audio.Age >= .45) return 0;
        var bands = channel switch { "left" => audio.LeftBands, "right" => audio.RightBands, _ => null };
        double pulse = audio.Beat;
        if (bands != null)
        {
            pulse = 0;
            for (int i = 0; i < bands.Length && audio.Low[i] < 160; i++)
                pulse = Math.Max(pulse, bands[i]);
        }
        return Math.Clamp(pulse, 0, 1) * Math.Exp(-audio.Age * 7);
    }

    internal SpectrumFrame VisualAudio(SpectrumFrame audio, bool soundBased = false, string channel = "both")
    {
        var tempo = visualTempo.Read(Current, audio, Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        return audio.SelectChannel(channel) with
        {
            Bpm = tempo.Bpm,
            Beat = soundBased ? SoundPulse(audio, channel) : tempo.Pulse
        };
    }
}
