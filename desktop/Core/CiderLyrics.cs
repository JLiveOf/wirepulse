using System.Net;
using System.Text.Json.Nodes;

namespace WirePulse;

internal readonly record struct LyricsDisplay(string Previous, string Current, string Next, bool Hideable = false, bool HasContext = false);

public sealed partial class MediaService
{
    static readonly HttpClient LyricsHttp = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(60) };
    sealed record LyricLine(double Start, double End, string Text);
    sealed record LyricResult(LyricLine[] Lines, bool Timed, bool Instrumental, bool Retry = false, bool Unauthorized = false);
    (string Host, string Token, string Id, string Title, string Artist)? lyricKey;
    Task<LyricResult>? lyricRequest;
    CancellationTokenSource? lyricCancellation;
    DateTimeOffset lyricRetry;

    internal const string LyricsTokenInstructions = "En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros.";

    internal LyricsDisplay Lyrics()
    {
        var token = settings.CiderToken;
        var track = Current;
        var instructions = new LyricsDisplay("", L10n.Text(LyricsTokenInstructions), "");
        if (track.Title.Length > 0 && track.Provider != "Cider")
        {
            CancelLyrics();
            return new("", L10n.Text("La letra solo es compatible con Cider"), "");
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
        if (result.Instrumental) return new("", L10n.Text("Canción instrumental"), "", true);
        if (result.Lines.Length == 0) return new("", L10n.Text("Letra no encontrada"), "", true);
        if (!result.Timed) return new("", string.Join("\\n", result.Lines.Select(l => l.Text)), "");

        double elapsed = track.Elapsed;
        var lines = result.Lines;
        int i = Array.FindLastIndex(lines, l => l.Start <= elapsed);
        if (i < 0) return new("", "", lines[0].Text, HasContext: true);
        string next = i + 1 < lines.Length ? lines[i + 1].Text : "";
        if (elapsed >= lines[i].End) return new(lines[i].Text, "", next, HasContext: true);
        return new(i > 0 ? lines[i - 1].Text : "", lines[i].Text, next, HasContext: true);
    }

    void CancelLyrics()
    {
        lyricCancellation?.Cancel();
        lyricCancellation?.Dispose();
        lyricCancellation = null;
        lyricKey = null;
        lyricRequest = null;
    }

    static async Task<LyricResult> FetchLyrics(Uri host, string token, string id, CancellationToken cancellation)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(host,
                id.Length == 0 ? "/api/v2/lyrics/current" : "/api/v2/lyrics/" + Uri.EscapeDataString(id)));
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
                    line["end"]?.GetValue<double>() ?? double.PositiveInfinity, text));
            }
            return new(available.OrderBy(l => l.Start).ToArray(), timed, instrumental);
        }
        catch (OperationCanceledException) { return new([], false, false, !cancellation.IsCancellationRequested); }
        catch (HttpRequestException) { return new([], false, false, true); }
        catch (Exception) { return new([], false, false); }
    }
}
