using System.Text.Json;

namespace WirePulse;

internal sealed record SupportCredits(string SupportUrl, string[] Supporters, string? SupportersUrl = null)
{
    internal static SupportCredits Current { get; } = Load();

    static SupportCredits Load()
    {
        using var resource = typeof(SupportCredits).Assembly.GetManifestResourceStream("WirePulse.Assets.supporters.json");
        return resource is null ? new("", []) :
            JsonSerializer.Deserialize<SupportCredits>(resource, JsonSerializerOptions.Web) ?? new("", []);
    }

    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false });
    sealed record SupportersResponse(string[] Supporters);

    internal async Task<string[]> ReadSupportersAsync()
    {
        if (Environment.GetEnvironmentVariable("WIREPULSE_DISABLE_CREDITS")=="1") return [];
        if (!Uri.TryCreate(SupportersUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return Supporters;

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var data = new MemoryStream();
            await BoundedCopy.CopyAsync(stream, data, 65536, timeout.Token);
            data.Position = 0;
            var reply = await JsonSerializer.DeserializeAsync<SupportersResponse>(data, JsonSerializerOptions.Web, timeout.Token);
            return reply?.Supporters?.Where(name => !string.IsNullOrWhiteSpace(name) && name.Length <= 80).Take(500).ToArray() ?? Supporters;
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or JsonException or OperationCanceledException)
        {
            return Supporters;
        }
    }

    internal void Open()
    {
        if (Uri.TryCreate(SupportUrl, UriKind.Absolute, out var page) &&
            page.Scheme == Uri.UriSchemeHttps && page.Host == "ko-fi.com")
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
    }
}
