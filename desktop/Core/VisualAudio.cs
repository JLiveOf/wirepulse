namespace WirePulse;

public sealed partial class MediaService
{
    internal SpectrumFrame VisualAudio(SpectrumFrame audio, string channel = "both") =>
        audio.SelectChannel(channel) with { Bpm = PlaybackTempo.Resolve(Current, audio.Bpm) };
}
