using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
namespace WirePulse;

public sealed record Track(string Provider = "Audio del sistema", string Title = "", string Artist = "", string Album = "", double Duration = 0, double Position = 0, bool Playing = false, string Artwork = "", byte[]? ImageBytes = null)
{
    public string MusicalKey { get; init; } = "";
    public string Isrc { get; init; } = "";
    public string? CiderId { get; init; }
    public double Bpm { get; init; }
    internal bool HasPlaybackPosition { get; init; } = true;
    public DateTimeOffset Updated { get; init; } = DateTimeOffset.UtcNow; // Metadata freshness, not playback.
    internal long SampledAt { get; init; } = Stopwatch.GetTimestamp();
    internal double Rate { get; init; } = 1;
    internal double At(long now)
    {
        if (!HasPlaybackPosition || !double.IsFinite(Position)) return 0;
        double delta = Playing ? Math.Max(0, Stopwatch.GetElapsedTime(SampledAt, now).TotalSeconds) : 0;
        var value = Math.Max(0, Position + delta * (double.IsFinite(Rate) ? Rate : 1));
        return Duration > 0 ? Math.Min(Duration, value) : value;
    }
    public double Elapsed => At(Stopwatch.GetTimestamp());
}
public static class Commands
{
    public static async Task<(int Code, string Text)> Run(string file, params string[] args) { using var p = new Process { StartInfo = new() { FileName = file, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false } }; foreach (var a in args) p.StartInfo.ArgumentList.Add(a); try { p.Start(); var stdout = p.StandardOutput.ReadToEndAsync(); var stderr = p.StandardError.ReadToEndAsync(); using var c = new CancellationTokenSource(TimeSpan.FromSeconds(8)); try { await p.WaitForExitAsync(c.Token); } catch { p.Kill(true); return (-1, ""); } await stderr; return (p.ExitCode, (await stdout).Trim()); } catch { return (-1, ""); } }
}
public sealed partial class MediaService(Settings settings, Func<Track?>? bluetooth=null)
{
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(3) };
    bool ciderAuthorizationRejected;
    // One playback clock for all layers, independent of render frequency.
    private (string Provider,string Artist,string Title) danceSong;
    private int routine;
    private long lastDanceTick;
    private double remaining;
    internal bool Watching=>settings.SmartReactions && Current.Playing && Current.Provider is "Chrome" or "Firefox" or "Edge" or "Brave" or "Opera" or "Vivaldi" or "Safari" or "Arc" or "Zen";
    internal bool ReactToMusic=>!settings.SmartReactions || Current.Playing && Current.Provider is "Spotify" or "Apple Music" or "Cider" or "Music" or "TIDAL" or "Deezer" or "MusicBee" or "foobar2000" or "AIMP" or "Qobuz" or "Amazon Music";
    internal int DanceCue(bool audioActive)
    {
        var song=Current;
        if(!song.Playing && !audioActive){lastDanceTick=0;return 0;}
        var key=(song.Provider,song.Artist,song.Title);
        long now=Stopwatch.GetTimestamp();
        if(lastDanceTick!=0)remaining-=Stopwatch.GetElapsedTime(lastDanceTick,now).TotalSeconds;
        lastDanceTick=now;
        if(danceSong!=key || remaining<=0){
            // All three routines are eligible initially. Subsequently skip
            // the current one so every draw produces a visible change.
            int next=Random.Shared.Next(1,routine==0?4:3);
            routine=routine!=0 && next>=routine?next+1:next;
            danceSong=key;
            remaining=8+12*Random.Shared.NextDouble();
        }
        return routine;
    }
    public Track Current { get; private set; } = new(); public string Status { get; private set; } = "Esperando reproductor";
    public async Task Poll()
    {
        try
        {
            var requestedSource=settings.MediaSource;
            ciderAuthorizationRejected = false;
            if (settings.MediaSource == "Automático" && bluetooth?.Invoke() is { } incoming) { Current=incoming; Status="Audio Bluetooth"; return; }
            Track? cider = null; if (settings.MediaSource is "Automático" or "Cider") try { cider = await Cider(); } catch { }

            if (settings.MediaSource!=requestedSource) return;
            // Poll every snapshot, even after a successful read. Retain the raw
            // tempo only; position, speed, pause and freshness come from this poll.
            if (OperatingSystem.IsWindows() && cider != null)
                cider = RecoverTempo(cider);
            if ((settings.MediaSource == "Cider" || cider?.Playing == true) && cider != null) { Current = cider; Status = "Leyendo Cider"; return; }
            var native = await Native();
            if (settings.MediaSource!=requestedSource) return;
            Current = ChooseTrack(cider, native); Status = Current.Title.Length > 0 ? "Leyendo " + Current.Provider : "Sin canción activa";
        }
        catch (Exception e) { Status = e.Message; }
    }
    internal static Track ChooseTrack(Track? cider, Track? native)
    {
        if (cider?.Playing == true) return cider;
        if (native?.Playing == true)
        {
            if (cider != null && native.Provider == "Cider" &&
                string.Equals(native.Title.Trim(), cider.Title.Trim(), StringComparison.OrdinalIgnoreCase))
                return cider with { Playing = true, Position = native.Position, SampledAt = native.SampledAt, Rate = native.Rate, HasPlaybackPosition = native.HasPlaybackPosition };
            return native;
        }
        return cider ?? native ?? new();
    }
    async Task<Track?> Native()
    {
#if WINDOWS
  return await WindowsMedia.Read(settings.MediaSource);
#else
        var names = await Commands.Run("playerctl", "--list-all"); Track? paused = null;
        foreach (var id in names.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(24))
        {
            async Task<string> Query(params string[] a) { var result = await Commands.Run("playerctl", new[] { "--player", id }.Concat(a).ToArray()); return result.Code == 0 ? result.Text : ""; }
            var state = await Query("status"); if (state.Length == 0) continue;
            var title = await Query("metadata", "xesam:title"); if (title.Length == 0) continue;
            var url = await Query("metadata", "xesam:url"); var provider = Provider(id, url);
            if (settings.MediaSource != "Automático" && !provider.Contains(settings.MediaSource, StringComparison.OrdinalIgnoreCase)) continue;
            double.TryParse(await Query("metadata", "mpris:length"), NumberStyles.Float, CultureInfo.InvariantCulture, out var length); var hasPosition = double.TryParse(await Query("position"), NumberStyles.Float, CultureInfo.InvariantCulture, out var pos) && double.IsFinite(pos) && pos >= 0;
            long sampledAt = Stopwatch.GetTimestamp();
            var track = new Track(provider, title, await Query("metadata", "xesam:artist"), await Query("metadata", "xesam:album"), length / 1e6, pos, state == "Playing", await Query("metadata", "mpris:artUrl")) { SampledAt = sampledAt, HasPlaybackPosition = hasPosition }; if (track.Playing) return track; paused ??= track;
        }
        return paused;
#endif
    }
    internal static bool IsOpaqueProvider(string id) => id.Length is >= 12 and <= 16 &&
        ulong.TryParse(id, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);

    public static string Provider(string id, string url = "")
    {
        if (id.Contains("cider", StringComparison.OrdinalIgnoreCase)) return "Cider";
        if (id.Contains("spotify", StringComparison.OrdinalIgnoreCase)) return "Spotify";
        if (Uri.TryCreate(url, UriKind.Absolute, out var site))
        {
            if (site.Host == "open.spotify.com") return "Spotify";
            if (site.Host == "music.youtube.com") return "YouTube Music";
            if (site.Host == "youtube.com" || site.Host.EndsWith(".youtube.com") || site.Host == "youtu.be") return "YouTube";
            if (site.Host == "music.apple.com") return "Apple Music";
        }
        if (id.Contains("applemusic", StringComparison.OrdinalIgnoreCase) || id.Contains("apple.music", StringComparison.OrdinalIgnoreCase)) return "Apple Music";
        foreach(var name in new[]{"Brave","Opera","Vivaldi","Safari","msedge","MicrosoftEdge","zen.exe","arc.exe"})
            if(id.Contains(name,StringComparison.OrdinalIgnoreCase))return name switch{"msedge" or "MicrosoftEdge"=>"Edge","zen.exe"=>"Zen","arc.exe"=>"Arc",_=>name};
        if (id.Contains("chrome", StringComparison.OrdinalIgnoreCase) || id.Contains("chromium", StringComparison.OrdinalIgnoreCase)) return "Chrome";
        if (id.Contains("firefox", StringComparison.OrdinalIgnoreCase) || id.Equals("308046B0AF4A39CB", StringComparison.OrdinalIgnoreCase)) return "Firefox";
        return string.IsNullOrWhiteSpace(id) || IsOpaqueProvider(id) ? "Audio del sistema" : id.Split('.')[0];
    }
    Track? recentCider,alternateCider;
    Track RecoverTempo(Track song)
    {
        // Keep only two fresh recordings across transient native fallbacks and A/B/A events.
        foreach(var old in new[]{recentCider,alternateCider})
            if(old!=null && (song.Updated-old.Updated).TotalSeconds<15)
                song=PlaybackTempo.Retain(old,song);
        if(song.Bpm>0){
            if(recentCider!=null && !PlaybackTempo.Same(recentCider,song))alternateCider=recentCider;
            recentCider=song;
        }
        return song;
    }
    async Task<Track?> Cider()
    {
        if (!Uri.TryCreate(settings.CiderUrl, UriKind.Absolute, out var host) || !host.IsLoopback || host.Scheme != "http") return null;
        var authToken = settings.CiderToken; async Task<JsonNode?> Get(string path,CancellationToken cancel=default) { using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(host, path)); if (authToken.Length > 0) req.Headers.Add("apptoken", authToken); using var r = await Http.SendAsync(req,cancel); if (r.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) { ciderAuthorizationRejected = true; Status = "Cider requiere un token de Playback válido"; return null; } return r.IsSuccessStatusCode ? JsonNode.Parse(await r.Content.ReadAsStringAsync()) : null; }
        var v2 = (await Get("/api/v2/playback"))?["data"]; var info = v2?["nowPlaying"]; bool playing; double position, duration; long sampledAt = Stopwatch.GetTimestamp();
        if (info != null) { playing = v2?["state"]?.GetValue<string>() == "playing"; position = v2?["time"]?["currentTime"]?.GetValue<double>() ?? double.NaN; duration = v2?["time"]?["duration"]?.GetValue<double>() ?? info["durationInMillis"]?.GetValue<double>() / 1000 ?? 0; }
        else { info = (await Get("/api/v1/playback/now-playing"))?["info"]; if (info == null) return null; sampledAt = Stopwatch.GetTimestamp(); playing = (await Get("/api/v1/playback/is-playing"))?["is_playing"]?.GetValue<bool>() == true; position = info["currentPlaybackTime"]?.GetValue<double>() ?? double.NaN; duration = info["durationInMillis"]?.GetValue<double>() / 1000 ?? 0; }
        double bpm=PlaybackTempo.Read(info);
        string recording=PlaybackTempo.Recording(info["isrc"]?.ToString());
        string id=(info["id"]??info["playParams"]?["id"])?.ToString()??"";
        if(playing && v2?["nowPlaying"]!=null && bpm==0 &&
           (Current.Provider!="Cider" || Current.CiderId!=id || Current.Title!=info["name"]?.ToString())){
            // The legacy snapshot sometimes receives analysis first during a crossfade.
            using var timeout=new CancellationTokenSource(350);
            try {
                var alt=(await Get("/api/v1/playback/now-playing",timeout.Token))?["info"];
                string other=PlaybackTempo.Recording(alt?["isrc"]?.ToString());
                bool matches=recording.Length>0 && other.Length>0 ? recording==other :
                    id.Length>0 && id==(alt?["id"]??alt?["playParams"]?["id"])?.ToString();
                if(matches && alt?["name"]?.ToString()==info["name"]?.ToString() &&
                   alt?["artistName"]?.ToString()==info["artistName"]?.ToString())bpm=PlaybackTempo.Read(alt);
            } catch(Exception e) when(e is OperationCanceledException or HttpRequestException or System.Text.Json.JsonException or InvalidOperationException) {}
        }
        return new("Cider", info["name"]?.GetValue<string>() ?? "", info["artistName"]?.GetValue<string>() ?? "", info["albumName"]?.GetValue<string>() ?? "", duration, double.IsFinite(position) ? position : 0, playing, (info["artwork"]?["url"]?.GetValue<string>() ?? "").Replace("{w}", "600").Replace("{h}", "600")){SampledAt=sampledAt,HasPlaybackPosition=double.IsFinite(position)&&position>=0,Rate=v2?["rate"] is JsonValue speed && speed.TryGetValue<double>(out var factor) && factor is >=.1 and <=4 ? factor : 1,MusicalKey=PlaybackTempo.Key(info["key"]?.ToString()),Bpm=bpm,Isrc=recording,CiderId=id};
    }
}
