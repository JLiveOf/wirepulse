using System.Runtime.InteropServices;
using System.Text;

namespace WirePulse;

internal static class DesktopWallpaper
{
    public static async Task<string> ImportAsync() => await LoadAsync(copy: true)
        ?? throw new InvalidOperationException(L10n.Text("No se encontró una imagen de fondo del escritorio."));

    public static Task<string?> CurrentAsync() => LoadAsync(copy: false);

    static async Task<string?> LoadAsync(bool copy)
    {
        string? path = OperatingSystem.IsWindows() ? ReadWindows() : await ReadLinux();
        if (path == null) return null;
        using (var codec = SkiaSharp.SKCodec.Create(path))
            if (codec != null) return copy ? await AssetStore.ImportMediaAsync(path) : path;

        // Some GNOME themes ship wallpapers as JPEG XL, which Skia may not decode.
        if (!OperatingSystem.IsLinux())
            throw new InvalidOperationException(L10n.Text("No se pudo abrir el fondo"));
        string png = Path.Combine(Path.GetTempPath(), $"wirepulse-wallpaper-{Guid.NewGuid():N}.png");
        try
        {
            var (exit, _) = await Commands.Run("ffmpeg", "-v", "error", "-nostdin", "-i", path,
                "-frames:v", "1", "-vf", "scale=3840:2160:force_original_aspect_ratio=decrease",
                "-threads", "1", png);
            if (exit != 0 || !File.Exists(png))
                throw new InvalidOperationException(L10n.Text("No se pudo abrir el fondo"));
            return await AssetStore.ImportMediaAsync(png);
        }
        finally { File.Delete(png); }
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SystemParametersInfo(uint action, uint length, StringBuilder buffer, uint flags);

    static string? ReadWindows()
    {
        var name = new StringBuilder(32768);
        if (SystemParametersInfo(0x73, (uint)name.Capacity, name, 0) && Resolve(name.ToString()) is { } image)
            return image;
        return Resolve(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Microsoft", "Windows", "Themes", "TranscodedWallpaper"));
    }

    static async Task<string?> ReadLinux()
    {
        string desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        if (desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase))
        {
            string folder = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            string config = Path.Combine(folder, "plasma-org.kde.plasma.desktop-appletsrc");
            try
            {
                if (File.Exists(config))
                    foreach (var line in await File.ReadAllLinesAsync(config))
                        if (line.StartsWith("Image=", StringComparison.Ordinal) && Resolve(line[6..]) is { } image)
                            return image;
            }
            catch (IOException) { }
        }
        if (desktop.Contains("XFCE", StringComparison.OrdinalIgnoreCase))
        {
            var (_, keys) = await Commands.Run("xfconf-query", "-c", "xfce4-desktop", "-l");
            foreach (var key in keys.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                         .Where(key => key.EndsWith("/last-image", StringComparison.Ordinal)))
            {
                var (_, value) = await Commands.Run("xfconf-query", "-c", "xfce4-desktop", "-p", key);
                if (Resolve(value) is { } image) return image;
            }
        }
        string schema = desktop.Contains("Cinnamon", StringComparison.OrdinalIgnoreCase) ?
            "org.cinnamon.desktop.background" : "org.gnome.desktop.background";
        var (_, scheme) = await Commands.Run("gsettings", "get", "org.gnome.desktop.interface", "color-scheme");
        if (schema == "org.gnome.desktop.background" && scheme.Contains("prefer-dark", StringComparison.Ordinal))
        {
            var (_, dark) = await Commands.Run("gsettings", "get", schema, "picture-uri-dark");
            if (Resolve(dark) is { } image) return image;
        }
        var (_, current) = await Commands.Run("gsettings", "get", schema, "picture-uri");
        return Resolve(current);
    }

    static string? Resolve(string value)
    {
        value = value.Trim().Trim('\'', '"');
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsFile) value = uri.LocalPath;
        return Path.IsPathFullyQualified(value) && File.Exists(value) ? value : null;
    }
}
