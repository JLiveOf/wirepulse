using System.Numerics;
using System.Text.Json;

namespace WirePulse;

// Original pen strokes, coordinates centered on each face in source pixels.
internal sealed class HibikiBackground
{
    static class Artwork
    {
        internal static readonly int[][] Faces = Read();
        internal static readonly int MaxSegments = Faces.Max(f=>f.Length)/4;
        static int[][] Read()
        {
            using var stream = typeof(HibikiBackground).Assembly.GetManifestResourceStream("WirePulse.Neko")!;
            return JsonSerializer.Deserialize<int[][]>(stream)!;
        }
    }

    internal readonly record struct Segment(Vector2 A, Vector2 B, float Width, float Alpha);
    Segment[] buffer = [];
    double phase;
    internal ReadOnlySpan<Segment> Build(SpaceOptions o, StarMotion motion, double w, double h,
        double dt, double speed, double pulse, bool paused, bool light)
    {
        int count = 0;
        if (o.Style == "Aurora")
        {
            if (!paused) phase += dt * speed * .016;
            int samples = light ? 64 : 128;
            const int bands = 24;
            if (buffer.Length < samples * bands) buffer = new Segment[samples * bands];
            double amplitude = h * .10 * o.Wave * (1 + pulse * .45);
            double Y(double t) => h * .64 + amplitude * (Math.Sin(t * 6 + phase)
                + .42 * Math.Sin(t * 13 - phase * .71) + .12 * Math.Sin(t * 31 + phase));
            float width = (float)(h * .021);
            double previous = Y(0);
            for (int i = 1; i <= samples; i++)
            {
                double t = (double)i / samples, next = Y(t);
                float glow = (float)(o.Curtain * (.74 + .26 * Math.Sin(t * 17 + phase)));
                for (int j = 0; j < bands; j++)
                {
                    float lift = j * width * .74f;
                    buffer[count++] = new(new((float)(w*(i-1)/samples),(float)previous-lift),
                        new((float)(w*t),(float)next-lift),width,Math.Min(1,glow*(bands-j)*(bands-j)/(bands*bands)));
                }
                previous = next;
            }
        }
        else
        {
            int n = Math.Clamp(o.Stars,10,light ? 80 : 400);
            motion.Advance(n, dt, speed, o.Direction, paused);
            if (!paused) phase += dt * o.Spin;
            bool neko = o.Style == "Neko Rain";
            if (neko && o.Collisions && !paused && dt>0)
                motion.Separate(n,w,h,6*o.Size*(1+pulse*.5));
            int capacity = n * (neko ? Artwork.MaxSegments : 8);
            if (buffer.Length < capacity) buffer = new Segment[capacity];
            for (int i = 0; i < n; i++)
            {
                var point = motion.Position(i,w,h);
                double radius = StarMotion.Radius(i) * (1 + pulse * .5) * o.Size;
                double angle = phase * (StarMotion.Seed((uint)i,0x4312)*2-1);
                var (sin,cos) = Math.SinCos(angle);
                double scale = radius * (neko ? .105 : 1);
                Vector2 Transform(double x, double y) => new((float)(point.X+scale*(x*cos-y*sin)),(float)(point.Y+scale*(x*sin+y*cos)));
                if (neko)
                {
                    var face = Artwork.Faces[i % Artwork.Faces.Length];
                    for (int j=0;j<face.Length;j+=4)
                        buffer[count++] = new(Transform(face[j],face[j+1]),Transform(face[j+2],face[j+3]),(float)o.Line,1);
                }
                else for (int j=0;j<8;j++)
                {
                    var a=StarMotion.Ring[j]; var b=StarMotion.Ring[j+1];
                    buffer[count++] = new(Transform(a.X,a.Y),Transform(b.X,b.Y),(float)o.Line,1);
                }
            }
        }
        return buffer.AsSpan(0,count);
    }
}
