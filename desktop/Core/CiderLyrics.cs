using System.Net;
using System.Text.Json.Nodes;

namespace WirePulse;

internal readonly record struct LyricWord(int Offset, int Length, double Start, double End)
{
    internal double Progress(double time) => Math.Clamp((time - Start) / (End - Start), 0, 1);
}
internal readonly record struct LyricsDisplay(string Previous, string Current, string Next, bool Hideable = false,
    bool HasContext = false, bool Gap = false, LyricWord[]? Words = null, int LineId = -1, bool Playing = false, string Credit = "",
    double Start = 0, double Until = double.PositiveInfinity, object? Timeline = null);

public sealed partial class MediaService
{
    static readonly HttpClient LyricsHttp = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(60) };
    internal sealed record LyricLine(double Start, double End, string Text, LyricWord[] Words);
    internal sealed record LyricResult(LyricLine[] Lines, bool Timed, bool Instrumental, bool Retry = false, bool Unauthorized = false, string Credit = "");
    (string Host, string Token, string Id, string Title, string Artist)? lyricKey;
    Task<LyricResult>? lyricRequest;
    CancellationTokenSource? lyricCancellation;
    DateTimeOffset lyricRetry;

    internal const string LyricsTokenInstructions = "En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros.";

    Track? resolvedTrack;
    LyricResult? readyLyrics;
    LyricsDisplay fallback;
    double nextRequestCheck;
    bool awaitingLyrics;

    internal LyricsDisplay Lyrics(Track track, double elapsed, double now)
    {
        // Network, credentials and metadata are not part of the frame clock.
        if (!ReferenceEquals(track, resolvedTrack) || now >= nextRequestCheck ||
            (awaitingLyrics && (lyricRequest?.IsCompleted == true || lrclibLyricRequest?.IsCompleted == true)))
        {
            readyLyrics = null;
            resolvedTrack = track;
            nextRequestCheck = now + .25;
            fallback = ResolveLyrics(track);
            awaitingLyrics = lyricRequest is { IsCompleted:false } || lrclibLyricRequest is { IsCompleted:false };
            if (readyLyrics == null && (lyricRequest?.IsCompletedSuccessfully == true ||
                lrclibLyricRequest?.IsCompletedSuccessfully == true)) nextRequestCheck = now;
        }
        return readyLyrics is { } data ? DisplayLyrics(track, data, elapsed) : fallback;
    }

    LyricsDisplay ResolveLyrics(Track track)
    {
        if (track is { Provider: "Bluetooth", Title.Length: > 0, Artist.Length: > 0, Duration: > 0, HasPlaybackPosition: true }) return LrclibLyrics(track);
        if (track is { Provider: "Spotify" or "Apple Music", Title.Length: > 0 }) return LrclibLyrics(track);
        CancelLrclibLyrics();
        var token = settings.CiderToken;
        var instructions = new LyricsDisplay("", L10n.Text(LyricsTokenInstructions), "");
        if (track.Title.Length > 0 && track.Provider != "Cider")
        {
            CancelLyrics();
            return new("", L10n.Text("La letra solo es compatible con Cider, Spotify y Apple Music"), "");
        }
        if (string.IsNullOrWhiteSpace(token) || ciderAuthorizationRejected ||
            !Uri.TryCreate(settings.CiderUrl, UriKind.Absolute, out var host) ||
            !host.IsLoopback || host.Scheme != "http")
        {
            CancelLyrics();
            return instructions;
        }
        if (track.Title.Length == 0)
        {
            CancelLyrics();
            return new("", L10n.Text("Reproduce una canción en Cider"), "", true);
        }
        if (track.CiderId == null)
        {
            CancelLyrics();
            return instructions;
        }

        var key = (host.AbsoluteUri, token, track.CiderId, track.Title, track.Artist);
        var now = DateTimeOffset.UtcNow;
        if (lyricKey != key || (lyricRequest is { IsCompletedSuccessfully: true } &&
            lyricRequest.Result.Retry && now >= lyricRetry))
        {
            CancelLyrics();
            lyricCancellation = new();
            lyricKey = key;
            lyricRetry = now.AddMinutes(1);
            lyricRequest = FetchLyrics(host, token, track.CiderId, lyricCancellation.Token);
        }
        if (lyricRequest is not { IsCompletedSuccessfully: true }) return new("", L10n.Text("Buscando letra…"), "");
        var result = lyricRequest.Result;
        if (result.Unauthorized) return instructions;
        readyLyrics = result;
        return default;
    }

    internal static LyricsDisplay DisplayLyrics(Track track, LyricResult result) => DisplayLyrics(track, result, track.Elapsed);

    internal static LyricsDisplay DisplayLyrics(Track track, LyricResult result, double elapsed) =>
        FormatLyrics(track, result, elapsed) with { Credit = result.Credit, Timeline = result.Lines };

    static LyricsDisplay FormatLyrics(Track track, LyricResult result, double elapsed)
    {
        if (result.Instrumental) return new("", L10n.Text("Canción instrumental"), "", true);
        if (result.Lines.Length == 0) return new("", L10n.Text("Letra no encontrada"), "", true);
        if (!result.Timed) return new("", L10n.Text("Estos lyrics no tienen seguimiento"), "");

        if (!track.HasPlaybackPosition) return new("", "", "", true);
        var lines = result.Lines;
        int low = 0, high = lines.Length;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (lines[mid].Start <= elapsed) low = mid + 1;
            else high = mid;
        }
        int i = low - 1;
        if (i < 0) return new("", "", lines[0].Text, HasContext:true, Gap:true,
            Playing:track.Playing, Until:lines[0].Start);
        var line = lines[i];
        double nextStart = low < lines.Length ? lines[low].Start :
            track.Duration > 0 ? track.Duration : double.PositiveInfinity;
        string next = low < lines.Length ? lines[low].Text : "";
        bool gap = double.IsFinite(line.End) && nextStart - line.End >= .45;
        if (gap && elapsed >= line.End)
            return new(line.Text, "", next, HasContext:true, Gap:true, LineId:i,
                Playing:track.Playing, Start:line.End, Until:nextStart);
        return new(i > 0 ? lines[i - 1].Text : "", line.Text, next, HasContext:true,
            Words:line.Words, LineId:i, Playing:track.Playing, Start:line.Start, Until:gap ? line.End : nextStart);
    }

    void CancelLyrics()
    {
        lyricCancellation?.Cancel();
        lyricCancellation?.Dispose();
        lyricCancellation = null;
        lyricKey = null;
        lyricRequest = null;
    }

    internal static LyricWord[] ParseWords(string line, JsonArray? words)
    {
        if (words == null) return [];
        var result = new List<LyricWord>();
        int cursor = 0;
        foreach (var item in words.OfType<JsonObject>())
        {
            string word = (item["text"] ?? item["word"])?.ToString().Trim() ?? "";
            if (word.Length == 0 || item["start"] is not JsonValue start || item["end"] is not JsonValue end ||
                !start.TryGetValue<double>(out double from) || !end.TryGetValue<double>(out double to) ||
                !double.IsFinite(from) || !double.IsFinite(to) || to <= from) continue;
            int offset = line.IndexOf(word, cursor, StringComparison.OrdinalIgnoreCase);
            if (offset < 0) continue;
            result.Add(new(offset, word.Length, from, to));
            cursor = offset + word.Length;
        }
        return result.ToArray();
    }

    static async Task<LyricResult> FetchLyrics(Uri host, string token, string id, CancellationToken cancellation)
    {
        try
        {
            string path = id.Length == 0 ? "/api/v2/lyrics/current" : "/api/v2/lyrics/" + Uri.EscapeDataString(id);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(host, path + "?words=true"));
            request.Headers.Add("apptoken", token);
            using var response = await LyricsHttp.SendAsync(request, cancellation);
            if (!response.IsSuccessStatusCode)
                return new([], false, false, response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.GatewayTimeout,
                    response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
            var data = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellation))?["data"];
            bool instrumental = data?["instrumental"]?.GetValue<bool>() == true;
            if (data?["lines"] is not JsonArray lines) return new([], false, instrumental);
            bool timed = data["source"]?["timingType"]?.ToString() != "None";
            var available = new List<LyricLine>();
            foreach (var line in lines.OfType<JsonObject>())
            {
                if (line["empty"]?.GetValue<bool>() == true || line["isBackground"]?.GetValue<bool>() == true)
                    continue;
                string text = line["text"]?.ToString() ?? "";
                if (string.IsNullOrWhiteSpace(text)) continue;
                var words = ParseWords(text, line["words"] as JsonArray);
                double start = line["start"]?.GetValue<double>() ?? (words.Length > 0 ? words.Min(w=>w.Start) : double.NaN);
                if (!double.IsFinite(start)) { timed = false; start = 0; }
                double end = line["end"]?.GetValue<double>() ?? double.PositiveInfinity;
                available.Add(new(start, end >= start ? end : double.PositiveInfinity, text, words));
            }
            return new(available.OrderBy(l => l.Start).ToArray(), timed, instrumental);
        }
        catch (OperationCanceledException) { return new([], false, false, !cancellation.IsCancellationRequested); }
        catch (HttpRequestException) { return new([], false, false, true); }
        catch (Exception) { return new([], false, false); }
    }
}
