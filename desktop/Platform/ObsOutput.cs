using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Avalonia;
using SkiaSharp;

namespace WirePulse;

public sealed partial class App
{
    ObsOutput? obsOutput;
    Surface? obsSource;
    bool obsEnabled;
    string obsMonitor = "";
    int obsHeight = 1080, obsFps = 60;

    object? ObsStatus() => OperatingSystem.IsWindows() ? new
    {
        enabled = obsEnabled, monitor = obsMonitor, height = obsHeight,
        fps = obsFps, open = obsOutput != null, frames = obsOutput?.Frames ?? 0, error = obsOutput?.Error ?? ""
    } : null;

    void ChangeObsOutput(JsonObject request)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        int height = request["height"]?.GetValue<int>() ?? obsHeight;
        int fps = request["fps"]?.GetValue<int>() ?? obsFps;
        if (height is not (0 or 720 or 1080 or 1440 or 2160) || fps is not (30 or 60))
            throw new ArgumentException("Resolución o frecuencia no válida.");
        obsHeight = height;
        obsFps = fps;
        obsMonitor = request["monitor"]?.GetValue<string>() ?? obsMonitor;

        switch (request["action"]?.GetValue<string>())
        {
            case "disable": obsEnabled = false; CloseObsOutput(); return;
            case "close": CloseObsOutput(); return;
            case "enable": case "open":
                obsEnabled = true;
                if (obsOutput == null)
                {
                    if (walls.Count == 0) throw new InvalidOperationException("No hay ningún monitor activo.");
                    obsOutput = new ObsOutput();
                }
                break;
            case "configure": break;
            default: throw new ArgumentException("Acción de salida desconocida.");
        }
        AttachObsSource();
    }

    void DetachObsSource()
    {
        obsSource?.View.SetObsCapture(null);
        obsSource = null;
    }

    void AttachObsSource()
    {
        if (obsOutput is not { } output) return;
        var source = walls.FirstOrDefault(w => w.Name == obsMonitor) ?? walls.FirstOrDefault();
        if (source == null) { CloseObsOutput(); return; }
        if (obsSource != source)
        {
            DetachObsSource();
            obsSource = source;
            output.ClearFrame();
        }
        obsMonitor = source.Name;
        output.Configure(source.Bounds.Size, obsHeight, obsFps);
        source.View.SetObsCapture(output.Capture);
    }

    void CloseObsOutput()
    {
        DetachObsSource();
        obsOutput?.Dispose();
        obsOutput = null;
    }
}

// One shared D3D11 texture and at most one frame awaiting upload.
sealed class ObsOutput : IDisposable
{
    readonly object gate = new();
    readonly AutoResetEvent ready = new(false);
    readonly Thread worker;
    SKBitmap? staging, scaled;
    PixelSize sourceSize, outputSize;
    long nextFrame, frames;
    int fps;
    bool pending, disposed;
    string error = "";
    public long Frames => Interlocked.Read(ref frames);
    public string Error => Volatile.Read(ref error);

    public ObsOutput()
    {
        if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "WirePulseSpout.dll")))
            throw new InvalidOperationException(L10n.Text("El emisor Spout2 no está instalado."));
        worker = new Thread(Send) { IsBackground = true, Name = "WirePulse Spout2" };
        worker.Start();
    }

    public void Configure(PixelSize source, int height, int rate)
    {
        lock (gate)
        {
            sourceSize = source;
            fps = rate;
            outputSize = height == 0 ? source : new PixelSize(
                Math.Max(1, (int)Math.Round(height * (double)source.Width / source.Height)), height);
            if (outputSize.Width > 8192 || outputSize.Height > 4320)
                outputSize = source;
        }
    }

    public void Capture(SKSurface surface)
    {
        if (!Monitor.TryEnter(gate)) return;
        try
        {
            if (disposed || pending || fps == 0 || Error.Length != 0) return;
            long now = Stopwatch.GetTimestamp();
            if (now < nextFrame) return;

            var size = new SKImageInfo(sourceSize.Width, sourceSize.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
            if (staging == null || staging.Width != size.Width || staging.Height != size.Height)
            {
                staging?.Dispose();
                staging = new SKBitmap(size);
            }

            if (!surface.ReadPixels(size, staging.GetPixels(), staging.RowBytes, 0, 0)) return;
            long period = Stopwatch.Frequency / fps;
            nextFrame = nextFrame == 0 || nextFrame + period <= now ? now + period : nextFrame + period;
            pending = true;
            ready.Set();
        }
        finally { Monitor.Exit(gate); }
    }

    void Send()
    {
        IntPtr sender = IntPtr.Zero;
        try
        {
            sender = WirePulseSpoutOpen();
            if (sender == IntPtr.Zero) throw new InvalidOperationException();
            while (true)
            {
                ready.WaitOne();
                lock (gate)
                {
                    if (disposed) return;
                    if (!pending || staging == null) continue;
                    pending = false;
                    var frame = staging;
                    if (staging.Width != outputSize.Width || staging.Height != outputSize.Height)
                    {
                        if (scaled == null || scaled.Width != outputSize.Width || scaled.Height != outputSize.Height)
                        {
                            scaled?.Dispose();
                            scaled = new SKBitmap(staging.Info.WithSize(new SKSizeI(outputSize.Width, outputSize.Height)));
                        }
                        if (!staging.ScalePixels(scaled, new SKSamplingOptions(SKFilterMode.Linear))) continue;
                        frame = scaled;
                    }

                    if (WirePulseSpoutSend(sender, frame.GetPixels(), frame.Width, frame.Height, frame.RowBytes) == 0)
                        throw new InvalidOperationException();
                    Interlocked.Increment(ref frames);
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or
            EntryPointNotFoundException or InvalidOperationException)
        {
            Volatile.Write(ref error, "No se pudo iniciar o mantener la salida Spout2.");
        }
        finally { if (sender != IntPtr.Zero) WirePulseSpoutClose(sender); }
    }

    public void ClearFrame()
    {
        lock (gate)
        {
            pending = false;
            staging?.Dispose();
            staging = null;
            scaled?.Dispose();
            scaled = null;
            nextFrame = 0;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            ClearFrame();
            ready.Set();
        }
        worker.Join();
        ready.Dispose();
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("WirePulseSpout.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr WirePulseSpoutOpen();
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("WirePulseSpout.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int WirePulseSpoutSend(IntPtr sender, IntPtr pixels, int width, int height, int pitch);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("WirePulseSpout.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern void WirePulseSpoutClose(IntPtr sender);
}
