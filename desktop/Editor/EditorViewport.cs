using System.Diagnostics;
using Avalonia.Rendering.Composition;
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
    readonly Mesh mesh;
    double zoom = 1;
#if !WINDOWS
    DispatcherTimer? transition;
#else
    Action? stopMotion;
#endif
    TaskCompletionSource? transitionCompletion;
    bool returningToDesktop;
    Vector offset;
    IPointer? panPointer;
    Point panPosition;

    public EditorViewport(Control preview, EditorCanvas input, Func<bool> fadeMesh)
    {
        canvas = input;
        ClipToBounds = true;
        Background = Brushes.Transparent;
        mesh = new Mesh(() => (fadeMesh(), new Rect(offset.X, offset.Y, Bounds.Width * zoom, Bounds.Height * zoom)));
        Children.Add(mesh);
        document.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
        document.RenderTransform = transform;
        document.Children.Add(preview);
        Children.Add(document);
        Children.Add(input);
        SizeChanged += (_, _) => UpdateTransform();
        DetachedFromVisualTree += (_, _) => StopTransition();
        AddHandler(PointerWheelChangedEvent, Zoom, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, BeginPan, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, Pan, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, EndPan, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        PointerCaptureLost += (_, e) => { if(panPointer == e.Pointer)panPointer=null; };
    }

    void BeginPan(object? sender, PointerPressedEventArgs e)
    {
        if (returningToDesktop || panPointer != null || !e.KeyModifiers.HasFlag(KeyModifiers.Control) ||
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed) return;
        StopTransition();
        panPointer = e.Pointer;
        panPosition = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    void Pan(object? sender, PointerEventArgs e)
    {
        if (panPointer != e.Pointer) return;
        var point = e.GetPosition(this);
        offset += point - panPosition;
        panPosition = point;
        UpdateTransform();
        e.Handled = true;
    }

    void EndPan(object? sender, PointerReleasedEventArgs e)
    {
        if (panPointer != e.Pointer || e.InitialPressMouseButton != MouseButton.Left) return;
        panPointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    // Keep the larger margins on the inspector and toolbar sides.
    const double InitialZoom = 0.68;
    Vector TransitionOffset(double scale, bool reserveInspector) =>
        new(Bounds.Width * (1 - scale) * (reserveInspector ? 0.20 : 0.50),
            Bounds.Height * (1 - scale) * 0.307);

    void Zoom(object? sender, PointerWheelEventArgs e)
    {
        if (returningToDesktop || !e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.Delta.Y == 0) return;
        StopTransition();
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

    internal void EnterEditor(bool reserveInspector = true)
    {
        if (!returningToDesktop) _ = Animate(InitialZoom, reserveInspector);
    }

    internal Task ReturnToDesktop()
    {
        returningToDesktop = true;
        canvas.IsVisible = false;
        IsHitTestVisible = false;
        return Animate(1);
    }

    Task Animate(double target, bool reserveInspector = false)
    {
        StopTransition();
#if WINDOWS
        if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled)
        {
            zoom = target;
            offset = TransitionOffset(target, reserveInspector);
            UpdateTransform();
            return Task.CompletedTask;
        }
#endif
        if (Math.Abs(zoom - target) < 0.0001 && offset == TransitionOffset(target, reserveInspector))
            return Task.CompletedTask;

#if !WINDOWS
        var start = Stopwatch.GetTimestamp();
#endif
        var fromZoom = zoom;
        var fromOffset = offset;
        transitionCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completion = transitionCompletion.Task;
#if WINDOWS
        var root = TopLevel.GetTopLevel(this);
        void Begin(TimeSpan _)
        {
            if (transitionCompletion?.Task != completion) return;
            var visual = ElementComposition.GetElementVisual(document);
            var height = Bounds.Height;
            var destination = TransitionOffset(target, reserveInspector);
            if (visual == null || height <= 0)
            {
                zoom = target;
                offset = destination;
                UpdateTransform();
                StopTransition();
                return;
            }

            // Sample the AppKit arc once. The compositor interpolates at display
            // cadence independently of the editor's preview and inspector.
            (double Scale, Vector Position) Pose(double t)
            {
                var eased = t * t * (3 - 2 * t);
                var scale = fromZoom + (target - fromZoom) * eased;
                var originX = -fromOffset.X / fromZoom;
                var originY = (fromOffset.Y - height * (1 - fromZoom)) / fromZoom;
                var endX = -destination.X / target;
                var endY = (destination.Y - height * (1 - target)) / target;
                return (scale, new Vector(-scale * (originX * (1 - eased) + endX * eased),
                    height * (1 - scale) + scale * (originY * (1 - eased) + endY * eased)));
            }

            var scaleKeys = visual.Compositor.CreateVector3DKeyFrameAnimation();
            var positionKeys = visual.Compositor.CreateVector3DKeyFrameAnimation();
            var duration = TimeSpan.FromMilliseconds(280);
            scaleKeys.Duration = positionKeys.Duration = duration;
            for (int i = 0; i <= 64; i++)
            {
                var t = i / 64f;
                var (scale, position) = Pose(t);
                scaleKeys.InsertKeyFrame(t, new Vector3D(scale, scale, 1));
                positionKeys.InsertKeyFrame(t, new Vector3D(position.X, position.Y, 0));
            }
            transform.Matrix = Matrix.Identity;
            canvas.IsVisible = false;
            visual.StartAnimation(nameof(visual.Scale), scaleKeys);
            visual.StartAnimation(nameof(visual.Offset), positionKeys);
            var start = Stopwatch.GetTimestamp();
            double Progress() => Math.Min(1, Stopwatch.GetElapsedTime(start) / duration);
            stopMotion = () =>
            {
                visual.StopAnimation(nameof(visual.Scale));
                visual.StopAnimation(nameof(visual.Offset));
                // StopAnimation leaves the server-side pose in place. Force a
                // property commit even when the UI-side value is still identity.
                visual.Scale = new Vector3D(2, 2, 1);
                visual.Offset = new Vector3D(1, 1, 0);
                visual.Scale = new Vector3D(1, 1, 1);
                visual.Offset = default;
                (zoom, offset) = Pose(Progress());
                canvas.IsVisible = !returningToDesktop;
                UpdateTransform();
            };
            void FinishFrame(TimeSpan timestamp)
            {
                if (transitionCompletion?.Task != completion) return;
                (zoom, offset) = Pose(Progress());
                if (Stopwatch.GetElapsedTime(start) >= duration) StopTransition();
                else root!.RequestAnimationFrame(FinishFrame);
            }
            root!.RequestAnimationFrame(FinishFrame);
        }
        if (root == null) StopTransition();
        else root.RequestAnimationFrame(Begin);
#else
        transition = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000d / 60) };
        transition.Tick += (_, _) =>
        {
            var progress = Math.Min(1, Stopwatch.GetElapsedTime(start).TotalSeconds / 0.28);
            var eased = progress * progress * (3 - 2 * progress);
            zoom = fromZoom + (target - fromZoom) * eased;
            offset = fromOffset * (1 - eased) + TransitionOffset(target, reserveInspector) * eased;
            UpdateTransform();
            if (progress >= 1) StopTransition();
        };
        transition.Start();
#endif
        return completion;
    }

    void StopTransition()
    {
#if !WINDOWS
        transition?.Stop();
        transition = null;
#else
        stopMotion?.Invoke();
        stopMotion = null;
#endif
        transitionCompletion?.TrySetResult();
        transitionCompletion = null;
    }

    void UpdateTransform()
    {
        var width = Bounds.Width * (1 - zoom);
        var height = Bounds.Height * (1 - zoom);
        offset = new Vector(Math.Clamp(offset.X, Math.Min(0,width), Math.Max(0,width)),
                            Math.Clamp(offset.Y, Math.Min(0,height), Math.Max(0,height)));
        transform.Matrix = new Matrix(zoom, 0, 0, zoom, offset.X, offset.Y);
        canvas.SetViewport(transform.Matrix);
#if WINDOWS
        // Track the desktop edge and mesh phase on every zoom/pan frame.
        mesh.InvalidateVisual();
#endif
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
#if WINDOWS
            // Each diagonal is x + y = 2 * phase + n * Pitch.
            var w = Bounds.Width;
            var h = Bounds.Height;
            for (double y = phase; y <= h + Pitch; y += Pitch)
                context.DrawLine(Line, new Point(0, y), new Point(w, y));
            for (double x = phase; x <= w + Pitch; x += Pitch)
                context.DrawLine(Line, new Point(x, 0), new Point(x, h));
            for (double sum = phase * 2 - Pitch; sum <= w + h + Pitch; sum += Pitch)
            {
                double left = Math.Max(0, sum - h) - 1, right = Math.Min(sum, w) + 1;
                if (right > left) context.DrawLine(Line, new Point(left, sum-left), new Point(right, sum-right));
            }
#else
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
#endif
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
