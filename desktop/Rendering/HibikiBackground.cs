using System.Numerics;
using SkiaSharp;

namespace WirePulse;

internal sealed class HibikiBackground
{
    static class Artwork
    {
        // Centers and visible extents on the seven original canvases.
        static readonly (int X,int Y,int Side)[] Bounds = [(1156,790,1110),(1230,732,940),(1074,707,1250),(1110,724,1180),(1267,730,1110),(1030,811,1290),(1231,864,1600)];
        internal static readonly SKImage[] Faces=Bounds.Select((box,i)=>{
            using var stream=typeof(HibikiBackground).Assembly.GetManifestResourceStream($"WirePulse.neko-{i+1}.png")!;
            using var source=SKImage.FromEncodedData(stream);
            using var mask=new SKBitmap(new SKImageInfo(256,256,SKColorType.Alpha8,SKAlphaType.Premul));
            using var canvas=new SKCanvas(mask);
            canvas.Clear(SKColors.Transparent);
            float scale=256f/box.Side;
            canvas.DrawImage(source,SKRect.Create(128-box.X*scale,128-box.Y*scale,source.Width*scale,source.Height*scale),
                new SKSamplingOptions(SKFilterMode.Linear,SKMipmapMode.Linear));
            mask.SetImmutable();
            return SKImage.FromBitmap(mask);
        }).ToArray();
    }
    internal void Cats(SKCanvas canvas,SKPaint paint,SpaceOptions o,StarMotion motion,double w,double h,
        double dt,double speed,double pulse,bool paused,bool light)
    {
        int n=Math.Clamp(o.Stars,10,light?80:400);
        motion.Advance(n,dt,speed,o.Direction,paused);
        if(!paused)phase+=dt*o.Spin;
        if(o.Collisions && !paused && dt>0)motion.Separate(n,w,h,6*o.Size*(1+pulse*.5),o.Size);
        var sampling=new SKSamplingOptions(SKFilterMode.Linear,SKMipmapMode.Linear);
        using var gain=SKColorFilter.CreateColorMatrix([1,0,0,0,0, 0,1,0,0,0, 0,0,1,0,0, 0,0,0,(float)(o.Line/.325),0]);
        paint.ColorFilter=gain;
        for(int i=0;i<n;i++){
            var p=motion.CatPosition(i,w,h,o.Size);
            float r=(float)(StarMotion.Radius(i)*(1+pulse*.5)*o.Size*6.825);
            canvas.Save();
            canvas.Translate((float)p.X,(float)p.Y);
            canvas.RotateRadians((float)(phase*(StarMotion.Seed((uint)i,0x4312)*2-1)));
            canvas.DrawImage(Artwork.Faces[i%7],new SKRect(-r,-r,r,r),sampling,paint);
            canvas.Restore();
        }
        paint.ColorFilter=null;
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
            int capacity = n * 8;
            if (buffer.Length < capacity) buffer = new Segment[capacity];
            for (int i = 0; i < n; i++)
            {
                var point = motion.Position(i,w,h);
                double radius = StarMotion.Radius(i) * (1 + pulse * .5) * o.Size;
                double angle = phase * (StarMotion.Seed((uint)i,0x4312)*2-1);
                var (sin,cos) = Math.SinCos(angle);
                double scale = radius;
                Vector2 Transform(double x, double y) => new((float)(point.X+scale*(x*cos-y*sin)),(float)(point.Y+scale*(x*sin+y*cos)));
                for (int j=0;j<8;j++)
                {
                    var a=StarMotion.Ring[j]; var b=StarMotion.Ring[j+1];
                    buffer[count++] = new(Transform(a.X,a.Y),Transform(b.X,b.Y),(float)o.Line,1);
                }
            }
        }
        return buffer.AsSpan(0,count);
    }
}
