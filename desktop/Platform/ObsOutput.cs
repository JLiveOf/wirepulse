using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Runtime.InteropServices;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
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
        fps = obsFps, open = obsOutput != null, frames = obsOutput?.Frames ?? 0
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
                    var output = new ObsOutput();
                    obsOutput = output;
                    output.Closed += (_, _) =>
                    {
                        if (obsOutput != output) return;
                        DetachObsSource();
                        output.Dispose();
                        obsOutput = null;
                    };
                    output.Show();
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

    void CloseObsOutput() => obsOutput?.Close();
}

sealed class ObsOutput : Window, IDisposable
{
    readonly object gate = new();
    readonly Image image = new() { Stretch = Stretch.Uniform };
    SKBitmap? staging;
    WriteableBitmap? bitmap;
    PixelSize sourceSize, outputSize;
    long nextFrame;
    int fps;
    bool queued, disposed;
    long frames;
    public long Frames => frames;

    public ObsOutput()
    {
        Title = "WirePulse — OBS Output";
        Background = Brushes.Black;
        Content = image;
        CanResize = false;
        WindowDecorations = WindowDecorations.None;
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        Opened += (_, _) => ResizeClient();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
                lock (gate) minimized = WindowState == WindowState.Minimized;
        };
    }

    bool minimized;

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    public void Configure(PixelSize source, int height, int rate)
    {
        lock (gate)
        {
            sourceSize = source;
            fps = rate;
            outputSize = height == 0 ? source : new PixelSize(
                Math.Max(1, (int)Math.Round(height * (double)source.Width / source.Height)), height);
        }
        ResizeClient();
    }

    void ResizeClient()
    {
        if (outputSize.Width == 0) return;
        Width = outputSize.Width / RenderScaling;
        Height = outputSize.Height / RenderScaling;
        // Apply the capture size in physical pixels after Avalonia has laid out the window.
        Dispatcher.UIThread.Post(() =>
        {
            if (disposed || TryGetPlatformHandle()?.Handle is not { } hwnd) return;
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, outputSize.Width, outputSize.Height, 0x216);
        }, DispatcherPriority.Background);
    }

    public void Capture(SKSurface surface)
    {
        lock (gate)
        {
            if (disposed || queued || minimized || fps == 0) return;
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
            queued = true;
            Dispatcher.UIThread.Post(Present, DispatcherPriority.Render);
        }
    }

    void Present()
    {
        lock (gate)
        {
            queued = false;
            if (disposed || staging == null) return;
            var size = new PixelSize(staging.Width, staging.Height);
            if (bitmap == null || bitmap.PixelSize != size)
            {
                image.Source = null;
                bitmap?.Dispose();
                bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            }
            using (var buffer = bitmap.Lock())
            using (var pixels = staging.PeekPixels())
                pixels.ReadPixels(staging.Info, buffer.Address, buffer.RowBytes, 0, 0);
            image.Source = bitmap;
            image.InvalidateVisual();
            frames++;
        }
    }

    public void ClearFrame()
    {
        lock (gate)
        {
            image.Source = null;
            bitmap?.Dispose();
            bitmap = null;
            staging?.Dispose();
            staging = null;
            nextFrame = 0;
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            ClearFrame();
        }
    }
}
