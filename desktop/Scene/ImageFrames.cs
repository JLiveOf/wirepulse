using SkiaSharp;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace WirePulse;

/// A playback cursor. Multiple cursors can retain different frames of the same resource.
public sealed class ImageFrames : IDisposable
{
    static readonly SemaphoreSlim Workers = new(Math.Clamp(Environment.ProcessorCount / 4, 1, 4));
    static readonly SKSamplingOptions Sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    readonly Resource resource;
    readonly object gate = new();
    readonly bool asynchronous;
    Frame? image;
    int front = -1, wanted;
    double clock;
    bool working, disposed;

    public int Width => resource.Width;
    public int Height => resource.Height;
    public bool Animated => resource.Animated;
    public long DecodedFrames { get; private set; }
    public long CacheHits { get; private set; }
    public double DecodeMilliseconds { get; private set; }
    internal static long CachedFrameBytes => Resource.CachedFrameBytes;
    internal static long CachedTextureBytes => Resource.CachedTextureBytes;
    internal static long FrameBudgetBytes => Resource.GlobalBudget;
    internal static long TextureBudgetBytes => Resource.TextureBudget;
    public event Action? FrameReady;

    public ImageFrames(string path, bool asynchronous = false)
    {
        this.asynchronous = asynchronous;
        resource = Resource.Acquire(path);
        try { Update(0, false); }
        catch { Dispose(); throw; }
    }

    public void Update(double dt, bool paused)
    {
        int next;
        lock (gate)
        {
            if (disposed) return;
            var ends = resource.Ends;
            double period = ends[^1] / 1000d;
            if (!paused && double.IsFinite(dt) && dt > 0) clock = (clock + dt % period) % period;
            next = Array.BinarySearch(ends, (long)(clock * 1000 % ends[^1]) + 1);
            wanted = next = next < 0 ? ~next : next;
            if (next == front) return;
            if (asynchronous)
            {
                if (!working)
                {
                    working = true;
                    _ = Task.Run(Work);
                }
                return;
            }
        }
        Load(next);
    }

    async Task Work()
    {
        await Workers.WaitAsync().ConfigureAwait(false);
        try
        {
            while (true)
            {
                int next;
                lock (gate)
                {
                    if (disposed || wanted == front) { working = false; return; }
                    next = wanted;
                }
                Load(next);
                lock (gate)
                {
                    if (disposed || wanted == next) { working = false; return; }
                }
            }
        }
        catch (Exception)
        {
            // Keep the last complete frame if a decoder fails.
            lock (gate) working = false;
        }
        finally { Workers.Release(); }
    }

    void Load(int next)
    {
        var frame = resource.Read(next, out bool cached, out double milliseconds);
        if (frame is null) return;
        lock (gate)
        {
            if (disposed || wanted != next && (!asynchronous || front == wanted))
            {
                frame.Release();
                return;
            }
            if (cached) CacheHits++;
            else { DecodedFrames++; DecodeMilliseconds += milliseconds; }
            image?.Release();
            image = frame;
            front = next;
        }
        FrameReady?.Invoke();
    }

    public void Draw(SKCanvas canvas, SKRect bounds, bool cover = false, SKPaint? paint = null, GRContext? context = null)
    {
        lock (gate)
        {
            if (disposed || image is null) return;
            var drawing = resource.DrawImage(image.Pixels, context);
            if (!cover)
            {
                canvas.DrawImage(drawing, bounds, Sampling, paint);
                return;
            }
            float scale = Math.Max(bounds.Width / Width, bounds.Height / Height);
            float width = bounds.Width / scale, height = bounds.Height / scale;
            var source = new SKRect((Width - width) / 2, (Height - height) / 2,
                (Width + width) / 2, (Height + height) / 2);
            canvas.DrawImage(drawing, source, bounds, Sampling, paint);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            image?.Release();
            image = null;
        }
        resource.Release();
    }

    sealed class Frame(SKImage pixels)
    {
        int references = 1;
        public SKImage Pixels { get; } = pixels;
        public Frame Retain() { Interlocked.Increment(ref references); return this; }
        public void Release() { if (Interlocked.Decrement(ref references) == 0) Pixels.Dispose(); }
    }

    readonly record struct FileKey(string Path, long Size, long Modified, long Created)
    {
        public static FileKey Read(string path)
        {
            var file = new FileInfo(path);
            file = file.ResolveLinkTarget(true) as FileInfo ?? file;
            string canonical = file.FullName;
            return new(canonical, file.Length, file.LastWriteTimeUtc.Ticks, file.CreationTimeUtc.Ticks);
        }
    }

    sealed class Resource
    {
        const long MiB = 1024 * 1024;
        static readonly long Ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        internal static long GlobalBudget { get; } = Math.Clamp(Ram / 24, 48 * MiB, 384 * MiB);
        static readonly long PerImageBudget = GlobalBudget / 3;
        internal static long TextureBudget { get; } = Math.Clamp(Ram / 48, 24 * MiB, 192 * MiB);
        sealed class ContextQuota { public long Used; }
        static readonly ConditionalWeakTable<GRContext,ContextQuota> ContextQuotas = new();
        static readonly Dictionary<FileKey, Resource> Pool = [];
        static long cachedBytes, textureBytes;
        internal static long CachedFrameBytes => Interlocked.Read(ref cachedBytes);
        internal static long CachedTextureBytes => Interlocked.Read(ref textureBytes);

        readonly FileKey key;
        SKCodec? codec;
        SKBitmap? bitmap;
        int cachedCount;
        readonly SKCodecFrameInfo[] frames;
        readonly Frame?[] cache;
        readonly object decodeGate = new(), textureGate = new();
        readonly Dictionary<GRContext, SKImage?> textures = new(ReferenceEqualityComparer.Instance);
        int references = 1, decoded = -1;
        bool disposed;
        long reserved;
        public int Width { get; }
        public int Height { get; }
        public bool Animated => frames.Length > 1;
        public long[] Ends { get; }
        long TextureCost => (long)Width * Height * 16 / 3 + 64;

        public static Resource Acquire(string path)
        {
            var key = FileKey.Read(path);
            lock (Pool)
            {
                if (Pool.TryGetValue(key, out var existing)) { existing.references++; return existing; }
            }
            var candidate = new Resource(key, path);
            lock (Pool)
            {
                if (!Pool.TryGetValue(key, out var existing))
                {
                    Pool.Add(key, candidate);
                    return candidate;
                }
                existing.references++;
                candidate.DisposeResources();
                return existing;
            }
        }

        Resource(FileKey key, string path)
        {
            this.key = key;
            codec = SKCodec.Create(path) ?? throw new InvalidDataException("No se puede abrir esta imagen.");
            try
            {
                Width = codec.Info.Width;
                Height = codec.Info.Height;
                if (Width <= 0 || Height <= 0 || Width > 8192 || Height > 8192 || (long)Width * Height > 32_000_000)
                    throw new InvalidDataException("La imagen es demasiado grande para animarla.");
                frames = codec.FrameInfo;
                Ends = new long[Math.Max(1, frames.Length)];
                cache = new Frame?[Ends.Length];
                long total = 0;
                for (int i = 0; i < Ends.Length; i++)
                {
                    total += Animated ? Math.Clamp(frames[i].Duration, 20, 60000) : 1000;
                    Ends[i] = total;
                }

            }
            catch { codec.Dispose(); throw; }
        }

        public Frame? Read(int index, out bool cached, out double milliseconds)
        {
            lock (decodeGate)
            {
                cached = false;
                milliseconds = 0;
                if (disposed) return null;
                if (cache[index] is { } hit)
                {
                    cached = true;
                    return hit.Retain();
                }
                // Allocate only once a worker actually starts decoding.
                bitmap ??= new SKBitmap(new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul));
                long start = Stopwatch.GetTimestamp();
                int prior = Animated && decoded >= 0 && decoded < index && decoded >= frames[index].RequiredFrame ? decoded : -1;
                var result = codec!.GetPixels(bitmap.Info, bitmap.GetPixels(), new SKCodecOptions(index, prior));
                if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
                {
                    decoded = -1;
                    return null;
                }
                bitmap.NotifyPixelsChanged();
                // A still never needs a subsequent delta decode. Skia may share its pixel storage.
                if (!Animated) bitmap.SetImmutable();
                var frame = new Frame(SKImage.FromBitmap(bitmap));
                decoded = index;
                milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                long bytes = (long)Width * Height * 4;
                if (!Animated || reserved + bytes <= PerImageBudget && Reserve(ref cachedBytes, bytes, GlobalBudget))
                {
                    if (Animated) reserved += bytes;
                    cache[index] = frame.Retain();
                    // Cached frames live until the last cursor releases this resource.
                    if (++cachedCount == cache.Length) ReleaseDecoder();
                }
                return frame;
            }
        }

        public SKImage DrawImage(SKImage pixels, GRContext? context)
        {
            if (Animated || context == null || context.Handle == IntPtr.Zero || context.IsAbandoned) return pixels;
            lock (textureGate)
            {
                if (textures.TryGetValue(context, out var existing)) return existing ?? pixels;
                foreach (var old in textures.Keys.Where(c => c.Handle == IntPtr.Zero || c.IsAbandoned).ToArray())
                {
                    if (textures.Remove(old, out var stale) && stale != null)
                    {
                        stale.Dispose();
                        ReleaseTextureBytes(old);
                    }
                }
                var quota=ContextQuotas.GetValue(context,_=>new ContextQuota());
                long budget=Math.Min(TextureBudget,context.GetResourceCacheLimit()/2);
                if (!Reserve(ref quota.Used,TextureCost,budget)) return pixels;
                if (!Reserve(ref textureBytes,TextureCost,TextureBudget)) {
                    Interlocked.Add(ref quota.Used,-TextureCost);
                    return pixels;
                }
                SKImage? texture = null;
                try
                {
                    var candidate = pixels.ToTextureImage(context, mipmapped: true, budgeted: true);
                    if (candidate != null && !ReferenceEquals(candidate, pixels)) texture = candidate;
                    textures.Add(context, texture);
                    return texture ?? pixels;
                }
                finally
                {
                    if (texture == null) ReleaseTextureBytes(context);
                }
            }
        }

        void ReleaseTextureBytes(GRContext context)
        {
            Interlocked.Add(ref textureBytes,-TextureCost);
            if(ContextQuotas.TryGetValue(context,out var quota))Interlocked.Add(ref quota.Used,-TextureCost);
        }

        static bool Reserve(ref long counter, long bytes, long limit)
        {
            while (true)
            {
                long current = Interlocked.Read(ref counter);
                if (current + bytes > limit) return false;
                if (Interlocked.CompareExchange(ref counter, current + bytes, current) == current) return true;
            }
        }

        public void Release()
        {
            lock (Pool)
            {
                if (--references != 0) return;
                Pool.Remove(key);
            }
            DisposeResources();
        }

        void ReleaseDecoder()
        {
            bitmap?.Dispose();
            bitmap = null;
            codec?.Dispose();
            codec = null;
        }

        void DisposeResources()
        {
            lock (decodeGate)
            {
                disposed = true;
                foreach (var frame in cache) frame?.Release();
                ReleaseDecoder();
                Interlocked.Add(ref cachedBytes, -reserved);
            }
            lock (textureGate)
            {
                foreach (var (context,texture) in textures)
                {
                    if (texture == null) continue;
                    texture.Dispose();
                    ReleaseTextureBytes(context);
                }
                textures.Clear();
            }
        }
    }
}
