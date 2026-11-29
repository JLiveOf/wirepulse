using Avalonia;
using Avalonia.Media;
using SkiaSharp;
using System.Numerics;
namespace WirePulse;

public sealed record GradientPoint(double Offset, string Color);
public sealed record GradientSpec(bool Enabled=false,string End="#007aff",double Angle=0)
{
 public GradientPoint[]? Stops { get; init; }
 public GradientSpec Clean(){
  var points=Stops?.Where(p=>p!=null&&double.IsFinite(p.Offset)&&Color.TryParse(p.Color,out _))
      .Select(p=>p with{Offset=Math.Clamp(p.Offset,0,1)}).OrderBy(p=>p.Offset).ToArray();
  return this with{End=Color.TryParse(End,out _)?End:"#007aff",Angle=double.IsFinite(Angle)?Angle%360:0,Stops=points is {Length:>=2}?points:null};
 }
 public GradientPoint[] PointsFor(string start)=>Stops is {Length:>=2} points?points:[new(0,start),new(1,End)];
 public (Point Start,Point End) Points(double w,double h){w=Math.Max(1,w);h=Math.Max(1,h);double a=Angle*Math.PI/180,x=Math.Cos(a),y=Math.Sin(a),span=Math.Abs(x)*w+Math.Abs(y)*h;return(new(w/2-x*span/2,h/2-y*span/2),new(w/2+x*span/2,h/2+y*span/2));}
 public IBrush Brush(string start,Size size=default){if(!Enabled)return new SolidColorBrush(Color.Parse(start));double w=Math.Max(1,size.Width),h=Math.Max(1,size.Height);var (a,b)=Points(w,h);var brush=new LinearGradientBrush{StartPoint=new RelativePoint(a.X/w,a.Y/h,RelativeUnit.Relative),EndPoint=new RelativePoint(b.X/w,b.Y/h,RelativeUnit.Relative)};foreach(var p in PointsFor(start))brush.GradientStops.Add(new(Color.Parse(p.Color),p.Offset));return brush;}
 public SKShader Shader(SKColor start,double w,double h){var(a,b)=Points(w,h);var stops=PointsFor($"#{start.Alpha:X2}{start.Red:X2}{start.Green:X2}{start.Blue:X2}");return SKShader.CreateLinearGradient(new((float)a.X,(float)a.Y),new((float)b.X,(float)b.Y),stops.Select(p=>{var c=Color.Parse(p.Color);return new SKColor(c.R,c.G,c.B,c.A);}).ToArray(),stops.Select(p=>(float)p.Offset).ToArray(),SKShaderTileMode.Clamp);}
 public Vector4 Sample(Vector4 start,double x,double y,double w,double h)=>new GradientSampler(this,new((byte)(start.X*255),(byte)(start.Y*255),(byte)(start.Z*255),(byte)(start.W*255)),w,h).Sample((float)x,(float)y);
}
public static class TextMotion
{
 public static readonly string[] Modes=["none","float","pulse","typewriter","scroll"];
 public static (double X,double Y,double Scale,double Opacity,int Characters) Frame(string mode,double time,double speed,double distance,int count){double t=Math.Max(0,time)*Math.Clamp(speed,.1,5),wave=Math.Sin(t*Math.PI*2/3);return mode switch{"float"=>(0,wave*distance,1,1,count),"pulse"=>(0,0,1+.05*wave,.75+.25*(wave+1)/2,count),"scroll"=>((1-(t/6%1)*2)*distance,0,1,1,count),"typewriter"=>(0,0,1,1,Math.Clamp((int)((t/5%1)*1.5*count),0,count)),_=>(0,0,1,1,count)};}
}
internal sealed class GradientShaderCache:IDisposable
{
 GradientSpec? spec;SKColor start;double width,height;SKShader? shader;
 public SKShader? Get(GradientSpec? next,SKColor color,double w,double h){if(next?.Enabled!=true){shader?.Dispose();shader=null;spec=null;return null;}if(spec!=next||start!=color||width!=w||height!=h){shader?.Dispose();spec=next;start=color;width=w;height=h;shader=next.Shader(color,w,h);}return shader;}
 public void Dispose()=>shader?.Dispose();
}
/// Cached palette and projection for the native line engines. Construct once per color group/frame.
internal readonly struct GradientSampler
{
 readonly (float Offset,Vector4 Color)[] stops;
 readonly float dx,dy,offset,inverse;
 public GradientSampler(GradientSpec spec,SKColor color,double w,double h){
  stops=spec.PointsFor($"#{color.Alpha:X2}{color.Red:X2}{color.Green:X2}{color.Blue:X2}").Select(p=>{var c=Color.Parse(p.Color);return ((float)p.Offset,new Vector4(c.R/255f,c.G/255f,c.B/255f,c.A/255f));}).ToArray();
  double a=spec.Angle*Math.PI/180;dx=(float)Math.Cos(a);dy=(float)Math.Sin(a);inverse=1/(float)Math.Max(.0001,Math.Abs(dx)*w+Math.Abs(dy)*h);offset=.5f-((float)w/2*dx+(float)h/2*dy)*inverse;
 }
 public Vector4 Sample(float x,float y){
  float t=(x*dx+y*dy)*inverse+offset;
  if(t<=stops[0].Offset)return stops[0].Color;
  for(int i=1;i<stops.Length;i++)if(t<=stops[i].Offset){
   var a=stops[i-1];var b=stops[i];return Vector4.Lerp(a.Color,b.Color,b.Offset>a.Offset?(t-a.Offset)/(b.Offset-a.Offset):1);
  }
  return stops[^1].Color;
 }
}
