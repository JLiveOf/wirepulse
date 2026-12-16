namespace WirePulse;

public sealed partial class MediaService
{
    internal SpectrumFrame VisualAudio(SpectrumFrame audio, string channel = "both")
    {
        var track=Current;
        return audio.SelectChannel(channel) with
        {
            Bpm=OperatingSystem.IsWindows() && !settings.UseCiderBpm ? audio.Bpm : PlaybackTempo.Resolve(track,audio.Bpm),
            FastAttack=OperatingSystem.IsWindows() && settings.FocusMusicAudio && track.Provider=="Apple Music"
        };
    }
}
