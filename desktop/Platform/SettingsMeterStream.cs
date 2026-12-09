using System.IO.MemoryMappedFiles;

namespace WirePulse;

// Shared, read-only snapshot for the native settings windows. Odd sequence values
// mark writes in progress so a reader can keep its previous, complete frame.
internal sealed class SettingsMeterStream : IDisposable
{
    const int Length = 16 + 64 * sizeof(float);
    readonly object gate = new();
    readonly Spectrum spectrum;
    readonly MemoryMappedFile mapping;
    readonly MemoryMappedViewAccessor view;
    readonly float[] bands = new float[64];
    bool disposed;
    int sequence;
    public string Path { get; }

    public SettingsMeterStream(Spectrum spectrum)
    {
        this.spectrum = spectrum;
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"wirepulse-meter-{Guid.NewGuid():N}");
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.ReadWrite | FileShare.Delete
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var file = new FileStream(Path, options);
        file.SetLength(Length);
        mapping = MemoryMappedFile.CreateFromFile(file, null, Length, MemoryMappedFileAccess.ReadWrite,
            HandleInheritability.None, leaveOpen: true);
        view = mapping.CreateViewAccessor();
        spectrum.FramePublished += Write;
    }

    void Write(double[] next)
    {
        lock (gate)
        {
            if (disposed) return;
            for (int i = 0; i < bands.Length; i++) bands[i] = (float)next[i];
            view.Write(0, ++sequence);
            Thread.MemoryBarrier();
            view.Write(8, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            view.WriteArray(16, bands, 0, bands.Length);
            Thread.MemoryBarrier();
            view.Write(0, ++sequence);
        }
    }

    public void Dispose()
    {
        spectrum.FramePublished -= Write;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            view.Dispose();
            mapping.Dispose();
            try { File.Delete(Path); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

public sealed partial class App
{
    SettingsMeterStream? settingsMeter;
    bool settingsMeterUnavailable;

    string SettingsMeterPath()
    {
        if (settingsMeter != null) return settingsMeter.Path;
        if (settingsMeterUnavailable) return "";
        try { settingsMeter = new SettingsMeterStream(spectrum); }
        catch (IOException) { settingsMeterUnavailable = true; return ""; }
        catch (UnauthorizedAccessException) { settingsMeterUnavailable = true; return ""; }
        if (ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime life)
            life.Exit += (_, _) => settingsMeter.Dispose();
        return settingsMeter.Path;
    }
}
