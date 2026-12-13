using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WirePulse;

public sealed partial class MediaService
{
    internal const string LrclibInstructions =
        "LRCLIB funciona sin clave. Si quieres un ID opcional, crea una aplicación de cliente en lrclib.net/developers y pega su ID público aquí.";
    internal const string LrclibInvalidId = "ID de LRCLIB inválido. Revísalo en Conexiones de terceros o deja el campo vacío.";
    static readonly HttpClient LrclibHttp = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(12) };
    static long lrclibRetryAfter;
    static readonly Regex LrcStamp = new(@"\[(\d{1,4}):([0-5]\d(?:[.,:]\d{1,3})?)\]",
        RegexOptions.CultureInvariant);
    static readonly Regex LrcOffset = new(@"(?im)^\[offset:([+-]?\d+)\]");
    (string AppId, string Provider, string Title, string Artist, string Album, int Duration)? lrclibLyricKey;
    CancellationTokenSource? lrclibLyricCancellation;
    Task<LyricResult>? lrclibLyricRequest;
    DateTimeOffset lrclibLyricRetry;

    internal HttpClient LyricsClient { get; init; } = LrclibHttp;

    LyricsDisplay LrclibLyrics(Track track)
    {
        CancelLyrics();
        if (Environment.GetEnvironmentVariable("WIREPULSE_DISABLE_LRCLIB")=="1"){
            CancelLrclibLyrics();
            return new("","","",Hideable:true);
        }
        string appId = settings.LrclibAppId.Trim();
        var key = (appId, track.Provider, track.Title, track.Artist, track.Album, MatchDuration(track.Duration));
        if (lrclibLyricKey != key || (lrclibLyricRequest is { IsCompletedSuccessfully: true } &&
            lrclibLyricRequest.Result.Retry && DateTimeOffset.UtcNow >= lrclibLyricRetry))
        {
            CancelLrclibLyrics();
            lrclibLyricKey = key;
            lrclibLyricRetry = DateTimeOffset.UtcNow.AddMinutes(1);
            lrclibLyricCancellation = new();
            lrclibLyricRequest = FetchLrclibLyrics(LyricsClient, appId, track, lrclibLyricCancellation.Token);
        }
        if (lrclibLyricRequest is not { IsCompletedSuccessfully: true })
            return new("", L10n.Text("Buscando letra…"), "");
        var result = lrclibLyricRequest.Result;
        if (result.Unauthorized) return new("", L10n.Text(LrclibInvalidId), "");
        readyLyrics = result;
        return default;
    }

    void CancelLrclibLyrics()
    {
        lrclibLyricCancellation?.Cancel();
        lrclibLyricCancellation?.Dispose();
        lrclibLyricCancellation = null;
        lrclibLyricKey = null;
        lrclibLyricRequest = null;
    }

    static int MatchDuration(double duration) => duration is >= 1 and <= 3600 ? (int)Math.Round(duration) : 0;

    internal static async Task<LyricResult> FetchLrclibLyrics(HttpClient client, string appId, Track track, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(track.Title) || string.IsNullOrWhiteSpace(track.Artist)) return Failure(404);
            int duration = MatchDuration(track.Duration);
            var keys = "track_name=" + Uri.EscapeDataString(track.Title) + "&artist_name=" + Uri.EscapeDataString(track.Artist);
            if (duration > 0)
            {
                var exact = await Get("get", keys + "&album_name=" + Uri.EscapeDataString(track.Album) +
                    "&duration=" + duration.ToString(CultureInfo.InvariantCulture));
                if (exact is { Status: 200, Body: JsonObject record } && IsMatch(record)) return Read(record);
                if (exact.Status is not (200 or 404)) return Failure(exact.Status);
                await Task.Delay(250, ct);
            }
            var search = await Get("search", keys);
            if (search is not { Status: 200, Body: JsonArray results }) return Failure(search.Status);
            var best = results.OfType<JsonObject>().Where(IsMatch)
                .OrderByDescending(record => Matches(track.Album, record["albumName"]?.ToString()))
                .ThenBy(record => duration > 0 ? Math.Abs(Duration(record) - duration) : 0)
                .ThenByDescending(record => record["syncedLyrics"] is not null).FirstOrDefault();
            return best == null ? Failure(404) : Read(best);

            bool IsMatch(JsonObject record) =>
                Matches(track.Title, record["trackName"]?.ToString()) &&
                Matches(track.Artist, record["artistName"]?.ToString(), allowAdditionalArtists: true) &&
                (duration == 0 || Duration(record) > 0 && Math.Abs(Duration(record) - duration) <= 3);

            static double Duration(JsonObject record) =>
                record["duration"] is JsonValue value && value.TryGetValue<double>(out double seconds) ? seconds : 0;

            LyricResult Read(JsonObject record)
            {
                if (record["instrumental"]?.GetValue<bool>() == true) return new([], false, true);
                var lines = duration > 0 ? ParseLrc(record["syncedLyrics"]?.GetValue<string>() ?? "") : [];
                if (lines.Length > 0) return new(lines, true, false, Credit: "LRCLIB");
                string body = record["plainLyrics"]?.GetValue<string>().Trim() ?? "";
                return new(body.Length == 0 ? [] : [new(0, 0, body, [])], false, false,
                    Credit: body.Length > 0 ? "LRCLIB" : "");
            }

            async Task<(int Status, JsonNode? Body)> Get(string method, string query)
            {
                if (DateTimeOffset.UtcNow.UtcTicks < Interlocked.Read(ref lrclibRetryAfter)) return (429, null);
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net/api/" + method + "?" + query);
                request.Headers.UserAgent.ParseAdd($"WirePulse/{UpdateService.BuildVersion} (https://github.com/JLiveOf/wirepulse)");
                if (appId.Length > 0)
                {
                    if (appId.Length > 256 || appId.Any(c => c <= ' ' || c >= 127)) return (401, null);
                    request.Headers.Add("Lrclib-App-Id", appId);
                }
                using var reply = await client.SendAsync(request, ct);
                if ((int)reply.StatusCode == 429)
                {
                    var now = DateTimeOffset.UtcNow;
                    var delay = reply.Headers.RetryAfter?.Delta ?? (reply.Headers.RetryAfter?.Date - now) ?? TimeSpan.FromMinutes(1);
                    var next = now + (delay < TimeSpan.Zero ? TimeSpan.Zero : delay) + TimeSpan.FromSeconds(Random.Shared.Next(1, 10));
                    Interlocked.Exchange(ref lrclibRetryAfter, next.UtcTicks);
                }
                if (!reply.IsSuccessStatusCode) return ((int)reply.StatusCode, null);
                return (200, JsonNode.Parse(await reply.Content.ReadAsStringAsync(ct)));
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or
            System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return Failure(503);
        }
    }

    static LyricResult Failure(int status) => new([], false, false,
        Retry: status is 429 or >= 500, Unauthorized: status is 401 or 403);

    static bool Matches(string expected, string? actual, bool allowAdditionalArtists = false)
    {
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(actual)) return false;
        static string Normalize(string value) => string.Concat(value.Normalize()
            .Where(char.IsLetterOrDigit)).ToUpperInvariant();
        var key = Normalize(expected);
        if (key.Length == 0) return false;
        if (key == Normalize(actual)) return true;
        return allowAdditionalArtists && Normalize(PrimaryArtist(expected)) == Normalize(PrimaryArtist(actual));
    }

    static string PrimaryArtist(string name) => Regex.Split(name, @"\s+(?:feat\.?|ft\.?|&)\s+|[,;]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)[0];

    static LyricLine[] ParseLrc(string lrc)
    {
        var cues = new SortedDictionary<double, string>();
        double adjustment = int.TryParse(LrcOffset.Match(lrc).Groups[1].Value, out int offset) ? offset / 1000d : 0;
        foreach (string row in lrc.Split('\n'))
        {
            var stamps = LrcStamp.Matches(row);
            if (stamps.Count == 0) continue;
            var last = stamps[^1];
            string line = row[(last.Index + last.Length)..].Trim();
            foreach (Match stamp in stamps)
                if (int.TryParse(stamp.Groups[1].Value, out int minutes) &&
                    double.TryParse(stamp.Groups[2].Value.Replace(',', '.').Replace(':', '.'), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double seconds))
                    cues[Math.Max(0, minutes * 60 + seconds + adjustment)] = line;
        }
        var entries = cues.ToArray();
        return entries.Select((entry, i) => new LyricLine(entry.Key,
                i + 1 < entries.Length ? entries[i + 1].Key : double.PositiveInfinity, entry.Value, []))
            .Where(line => line.Text.Length > 0).ToArray();
    }
}
