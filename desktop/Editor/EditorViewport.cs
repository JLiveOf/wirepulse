using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace WirePulse;

sealed class EditorViewport : Grid
{
    readonly Grid document = new();
    readonly MatrixTransform transform = new();
    readonly EditorCanvas canvas;
    double zoom = 0.9;
    Vector offset;

    public EditorViewport(Control preview, EditorCanvas input, Func<bool> fadeMesh)
    {
        canvas = input;
        ClipToBounds = true;
        Background = Brushes.Transparent;
        Children.Add(new Mesh(() => (fadeMesh(), new Rect(offset.X, offset.Y, Bounds.Width * zoom, Bounds.Height * zoom))));
        document.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
        document.RenderTransform = transform;
        document.Children.Add(preview);
        document.Children.Add(input);
        Children.Add(document);
        SizeChanged += (_, _) => UpdateTransform();
        AddHandler(PointerWheelChangedEvent, Zoom, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    void Zoom(object? sender, PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Delta.Y == 0) return;
        double factor = Math.Pow(1.15, e.Delta.Y);
        if (canvas.ResizeExclusive(factor)) { e.Handled = true; return; }
        var point = e.GetPosition(this);
        var next = Math.Clamp(zoom * factor, 0.5, 4);
        offset = new Vector(point.X - (point.X - offset.X) * next / zoom,
                            point.Y - (point.Y - offset.Y) * next / zoom);
        zoom = next;
        UpdateTransform();
        e.Handled = true;
    }

    void UpdateTransform()
    {
        var width = Bounds.Width * (1 - zoom);
        var height = Bounds.Height * (1 - zoom);
        offset = new Vector(width > 0 ? width / 2 : Math.Clamp(offset.X, width, 0),
                            height > 0 ? height / 2 : Math.Clamp(offset.Y, height, 0));
        transform.Matrix = new Matrix(zoom, 0, 0, zoom, offset.X, offset.Y);
    }

    sealed class Mesh : Control
    {
        const double Pitch = 44;
        static readonly Pen Line = new(new SolidColorBrush(Color.Parse("#29486d")), 0.85);
        static readonly IBrush Background = new SolidColorBrush(Color.Parse("#090d14"));
        static readonly IBrush LeftShade = Shade(1,0.5,0,0.5);
        static readonly IBrush RightShade = Shade(0,0.5,1,0.5);
        static readonly IBrush TopShade = Shade(0.5,1,0.5,0);
        static readonly IBrush BottomShade = Shade(0.5,0,0.5,1);

        static IBrush Shade(double x1,double y1,double x2,double y2) => new LinearGradientBrush
        {
            StartPoint = new RelativePoint(x1,y1,RelativeUnit.Relative),
            EndPoint = new RelativePoint(x2,y2,RelativeUnit.Relative),
            GradientStops = [new(Colors.Black, 0), new(Color.FromArgb(0,0,0,0), 1)]
        };

        readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };

        readonly Func<(bool Fade, Rect Desktop)> getDesktop;

        public Mesh(Func<(bool, Rect)> getDesktop)
        {
            this.getDesktop = getDesktop;
            IsHitTestVisible = false;
            timer.Tick += (_, _) => InvalidateVisual();
            AttachedToVisualTree += (_, _) => timer.Start();
            DetachedFromVisualTree += (_, _) => timer.Stop();
        }

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Background, new Rect(Bounds.Size));
            var phase = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency * (Pitch / 4) % Pitch;
            for (double y = phase - 2 * Pitch; y <= Bounds.Height + Pitch; y += Pitch)
            {
                context.DrawLine(Line, new Point(0, y), new Point(Bounds.Width, y));
                for (double x = phase - 2 * Pitch; x <= Bounds.Width + Pitch; x += Pitch)
                {
                    var from = new Point(x, y);
                    context.DrawLine(Line, from, new Point(x, y + Pitch));
                    context.DrawLine(Line, from, new Point(x + Pitch, y - Pitch));
                }
            }
            var (fade, desktop) = getDesktop();
            if (!fade || desktop.Width <= 0 || desktop.Height <= 0) return;
            const double band = 36;
            context.FillRectangle(LeftShade,new Rect(desktop.X-band,desktop.Y-band,band,desktop.Height+2*band));
            context.FillRectangle(RightShade,new Rect(desktop.Right,desktop.Y-band,band,desktop.Height+2*band));
            context.FillRectangle(TopShade,new Rect(desktop.X,desktop.Y-band,desktop.Width,band));
            context.FillRectangle(BottomShade,new Rect(desktop.X,desktop.Bottom,desktop.Width,band));
        }
    }
}
