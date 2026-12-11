using System.Net;
using System.Text.Json.Nodes;

namespace WirePulse;

internal readonly record struct LyricWord(int Offset, int Length, double Start, double End);
internal readonly record struct LyricsDisplay(string Previous, string Current, string Next, bool Hideable = false,
    bool HasContext = false, bool Gap = false, LyricWord[]? Words = null, int LineId = -1, bool Playing = false, string Credit = "");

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

    internal LyricsDisplay Lyrics()
    {
        var token = settings.CiderToken;
        var track = Current;
        if (track is { Provider: "Bluetooth", Title.Length: > 0, Artist.Length: > 0, Duration: > 0, HasPlaybackPosition: true }) return LrclibLyrics(track);
        if (track is { Provider: "Spotify" or "Apple Music", Title.Length: > 0 }) return LrclibLyrics(track);
        CancelLrclibLyrics();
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
        return DisplayLyrics(track, result);
    }

    internal static LyricsDisplay DisplayLyrics(Track track, LyricResult result) => FormatLyrics(track, result) with { Credit = result.Credit };

    static LyricsDisplay FormatLyrics(Track track, LyricResult result)
    {
        if (result.Instrumental) return new("", L10n.Text("Canción instrumental"), "", true);
        if (result.Lines.Length == 0) return new("", L10n.Text("Letra no encontrada"), "", true);
        if (!result.Timed) return new("", L10n.Text("Estos lyrics no tienen seguimiento"), "");

        double elapsed = track.LyricsElapsed;
        var lines = result.Lines;
        int i = Array.FindLastIndex(lines, l => l.Start <= elapsed);
        if (i < 0) return new("", "", lines[0].Text, HasContext: true, Gap: true, Playing: track.Playing);
        string next = i + 1 < lines.Length ? lines[i + 1].Text : "";
        if (elapsed >= lines[i].End)
        {
            bool silent = i + 1 < lines.Length ? lines[i + 1].Start - lines[i].End >= .45 :
                track.Duration - lines[i].End >= .45 && elapsed < track.Duration;
            if (silent) return new(lines[i].Text, "", next, HasContext: true, Gap: true, LineId: i, Playing: track.Playing);
        }
        return new(i > 0 ? lines[i - 1].Text : "", lines[i].Text, next, HasContext: true,
            Words: lines[i].Words, LineId: i, Playing: track.Playing);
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
                available.Add(new(line["start"]?.GetValue<double>() ?? 0,
                    line["end"]?.GetValue<double>() ?? double.PositiveInfinity, text, ParseWords(text, line["words"] as JsonArray)));
            }
            return new(available.OrderBy(l => l.Start).ToArray(), timed, instrumental);
        }
        catch (OperationCanceledException) { return new([], false, false, !cancellation.IsCancellationRequested); }
        catch (HttpRequestException) { return new([], false, false, true); }
        catch (Exception) { return new([], false, false); }
    }
}
