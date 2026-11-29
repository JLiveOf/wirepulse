using System.Net;
using System.Text.Json.Nodes;

namespace WirePulse;

public sealed partial class MediaService
{
    internal bool HasCiderToken => !string.IsNullOrWhiteSpace(settings.CiderToken);
    static readonly HttpClient LyricsHttp = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(60) };
    sealed record LyricLine(double Start, double End, string Text);
    sealed record LyricResult(LyricLine[] Lines, bool Timed, bool Instrumental, bool Retry = false);
    (string Host, string Token, string Id, string Title, string Artist)? lyricKey;
    Task<LyricResult>? lyricRequest;
    CancellationTokenSource? lyricCancellation;
    DateTimeOffset lyricRetry;

    internal (bool Available, bool Missing, string Text) Lyrics()
    {
        var token = settings.CiderToken;
        if (string.IsNullOrWhiteSpace(token)) return (false, true, "");
        var track = Current;
        string missing = L10n.Text("Letra no encontrada");
        if (track.Title.Length == 0 || track.CiderId == null ||
            !Uri.TryCreate(settings.CiderUrl, UriKind.Absolute, out var host) ||
            !host.IsLoopback || host.Scheme != "http")
        {
            if (lyricKey != null)
            {
                lyricCancellation?.Cancel();
                lyricKey = null;
            }
            return (true, true, missing);
        }

        var key = (host.AbsoluteUri, token, track.CiderId, track.Title, track.Artist);
        var now = DateTimeOffset.UtcNow;
        if (lyricKey != key || (lyricRequest is { IsCompletedSuccessfully: true } &&
            lyricRequest.Result.Retry && now >= lyricRetry))
        {
            lyricCancellation?.Cancel();
            lyricCancellation?.Dispose();
            lyricCancellation = new();
            lyricKey = key;
            lyricRetry = now.AddMinutes(1);
            lyricRequest = FetchLyrics(host, token, track.CiderId, lyricCancellation.Token);
        }
        if (lyricRequest is not { IsCompletedSuccessfully: true }) return (true, false, "");
        var result = lyricRequest.Result;
        if (result.Instrumental) return (true, true, L10n.Text("Canción instrumental"));
        if (result.Lines.Length == 0) return (true, true, missing);
        if (!result.Timed) return (true, false, string.Join("\n", result.Lines.Select(l => l.Text)));
        double elapsed = track.Elapsed;
        foreach (var line in result.Lines)
            if (elapsed >= line.Start && elapsed < line.End) return (true, false, line.Text);
        return (true, false, "");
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
                return new([], false, false, response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.GatewayTimeout);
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
