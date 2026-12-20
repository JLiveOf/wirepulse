#if WINDOWS
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using SkiaSharp;
namespace WirePulse;
[StructLayout(LayoutKind.Sequential)] internal struct NativeLine {public Vector4 Ends,Color,Style,EndColor;public NativeLine(Vector2 a,Vector2 b,Vector4 color,float width){Ends=new(a.X,a.Y,b.X,b.Y);Color=EndColor=color;Style=new(width,0,0,0);}}
/// Retained CPU geometry shared by the two native Windows engines; no bitmap rasterization.
internal sealed class VectorFrame {
 public GradientSpec? WireGradient,BgGradient;public SKColor WireColor,BgColor;GradientSpec? activeGradient;SKColor activeColor;int gradientIndex;GradientSampler sampler;
 public NativeLine[] Lines=new NativeLine[32768];public int Count;public int ProjectedVertices{get;private set;}
 readonly double[] smooth=new double[64],peaks=new double[64];OrbMesh? mesh;Vector3[] projected=[];double angle,last,pulse,detail=1;readonly BackgroundMotion motion=new();readonly StarMotion stars=new();Vector2[] grid=[];
 Vector4 ActiveColor(SKColor c,double opacity)=>Color(activeGradient?.Enabled==true?c.WithAlpha(255):c,opacity);
 static Vector4 Color(SKColor c,double opacity)=>new(c.Red/255f,c.Green/255f,c.Blue/255f,(float)(c.Alpha/255d*opacity));
 void Line(Vector2 a,Vector2 b,Vector4 color,double width,double w,double h){double pad=width+2;if(Math.Max(a.X,b.X)<-pad||Math.Min(a.X,b.X)>w+pad||Math.Max(a.Y,b.Y)<-pad||Math.Min(a.Y,b.Y)>h+pad)return;if(Count==Lines.Length)Array.Resize(ref Lines,Lines.Length*2);var line=new NativeLine(a,b,color,(float)width);if(activeGradient?.Enabled==true){float alpha=color.W;line.Color=sampler.Sample(a.X,a.Y);line.EndColor=sampler.Sample(b.X,b.Y);line.Color.W*=alpha;line.EndColor.W*=alpha;line.Style.Y=gradientIndex;line.Style.Z=alpha;}Lines[Count++]=line;}
 void Rect(double x,double y,double w,double h,Vector4 color,double vw,double vh)=>Line(new((float)x,(float)(y+h/2)),new((float)(x+w),(float)(y+h/2)),color,h,vw,vh);
 public void Build(double w,double h,double time,VisualizerOptions o,SpectrumFrame audio,bool paused){Count=0;WireGradient=o.WireGradient;WireColor=o.Color;BgGradient=o.Space?.Gradient;BgColor=o.Space?.Color??SKColors.White;activeGradient=null;gradientIndex=0;double dt=last==0?1/60d:Math.Clamp(time-last,0,.1);last=time;double decay=Math.Pow(o.Smoothing,dt*60),bass=0;int bassCount=0;for(int i=0;i<64;i++){bool low=audio.High[i]>20&&audio.Low[i]<160;double input=audio.Age<.3&&!paused?audio.Bands[i]:0,v=Math.Clamp(Math.Max(0,input-o.Gate)*o.Sensitivity*(low?o.Bass:1),0,1);smooth[i]=audio.FastAttack&&v>smooth[i]?v:v+(smooth[i]-v)*decay;if(smooth[i]<.0001)smooth[i]=0;if(low){bass+=smooth[i];bassCount++;}}
  if(o.Space is{Visible:true} space)Space(w,h,time,dt,space,paused?0:audio.MotionPulse(space.FollowTempo),space.FollowTempo?audio.GridBpm:0,paused,o.Profile=="Ligero");if(!paused)angle+=dt*o.Rotation;
  activeGradient=WireGradient;activeColor=WireColor;gradientIndex=1;if(activeGradient?.Enabled==true)sampler=new(activeGradient,activeColor,w,h);
  if(o.Sphere){int density=o.Profile=="Ligero"?Math.Min(o.Density,24):o.Profile=="Automático"?Math.Clamp((int)(o.Density*detail),Math.Min(12,o.Density),o.Density):o.Density;if(mesh==null||mesh.Vertices.Length!=2+(density-1)*density*2){mesh=new OrbMesh(density);projected=new Vector3[mesh.Vertices.Length];}double r=h*o.Radius/100*(1+(bassCount>0?bass/bassCount:0)*o.Pulse),x=w*o.X/100,y=h*o.Y/100,pad=o.Glow+o.Line+2;mesh.Project(projected,smooth,angle,time,r,x,y,o.Deformation,o.Full,o.Optimized?new Rect(-pad,-pad,w+pad*2,h+pad*2):null);ProjectedVertices=mesh.Visibility.ProjectedVertices;
   for(int pass=o.Optimized?1:0;pass<2;pass++){double opacity=o.Opacity*(pass==0?.24:.85),glow=o.Profile=="Ligero"?0:o.Glow*(o.Profile=="Automático"?detail*detail:1);for(int halo=glow>0?0:1;halo<2;halo++){var color=ActiveColor(o.Color,opacity*(halo==0?.08:1));for(int i=0;i<mesh.Edges.Length;i++){if(!mesh.Visibility.Edge(i))continue;var(a,b)=mesh.Edges[i];var p=projected[a];var q=projected[b];if(o.Optimized&&!OrbMesh.ClipFront(ref p,ref q))continue;double z=(p.Z+q.Z)*.5;if(!o.Full&&Math.Abs(z)>.25||(z>0)!=(pass==1))continue;Line(new(p.X,p.Y),new(q.X,q.Y),color,o.Line+(halo==0?glow:0),w,h);}}}
   if(!o.Full){var color=ActiveColor(o.Color,o.Opacity*.48);for(int j=0;j<14;j++){Vector2 previous=default;for(int i=0;i<=48;i++){double a=i/48d*Math.PI*2,radial=r*(.48+j*.007+smooth[i%48]*o.Deformation*.42),twist=a+Math.Sin(a*3+time*.3+j*.13)*.09;var p=new Vector2((float)(x+Math.Cos(twist)*radial),(float)(y+Math.Sin(twist)*radial*.94));if(i>0)Line(previous,p,color,o.Line,w,h);previous=p;}}}
  }
  activeGradient=null;gradientIndex=0;
  if(o.Spectrum){double x=w*o.SpectrumX/100,y=h*o.SpectrumY/100,height=h*o.SpectrumH/100,maximum=w*o.SpectrumW/100,row=height/64,step=Math.Max(4,w/240),bar=Math.Max(1,row*.68);for(int i=0;i<64;i++){double length=smooth[63-i]*maximum;peaks[i]=Math.Max(length,peaks[i]-dt*maximum*.25);for(double offset=0;offset<length;offset+=step){double f=(offset+Math.Min(step,length-offset)*.5)/Math.Max(1,length);Vector4 color;if(f<.4){double t=f/.4;color=new((float)(.34+.38*t),(float)(1-.14*t),0,1);}else if(f<.75){double t=(f-.4)/.35;color=new((float)(.72+.28*t),(float)(.86-.47*t),0,1);}else{double t=(f-.75)/.25;color=new(1,(float)(.39*(1-t)),(float)(.16*t),1);}Rect(x+offset,y+i*row,Math.Min(o.Segmented?step-1:step,length-offset),bar,color,w,h);}if(peaks[i]>3)Rect(x+peaks[i],y+i*row,1,bar,new(1,.15f,.2f,.45f),w,h);}}
 }
 public void Orientation(double w,double h){Count=2;Lines[0]=new NativeLine(new((float)(w*.1),(float)(h*.2)),new((float)(w*.3),(float)(h*.2)),new(1,0,0,1),24);Lines[1]=new NativeLine(new((float)(w*.65),(float)(h*.75)),new((float)(w*.85),(float)(h*.75)),new(0,1,0,1),24);}
 public void Adapt(double target,RenderStatistics stats){double budget=1000/Math.Max(1,target);if(stats.DrawMs>budget*.65||(stats.Frames>120&&stats.Fps>0&&stats.Fps<target*.85))detail=Math.Max(.5,detail-.05);else if(stats.DrawMs<budget*.25)detail=Math.Min(1,detail+.025);}
 readonly HibikiBackground hibiki=new();
 void Space(double w,double h,double time,double dt,SpaceOptions o,double beat,double bpm,bool paused,bool light){activeGradient=o.Gradient;activeColor=o.Color;gradientIndex=2;if(activeGradient?.Enabled==true)sampler=new(activeGradient,activeColor,w,h);pulse+=((o.Reactive?beat:0)-pulse)*(1-Math.Exp(-dt*18));motion.Advance(dt,o.Speed,o.Direction,o.Reactive?o.Boost:0,pulse,bpm,paused);var color=ActiveColor(o.Color,Math.Clamp(o.Opacity*(1+pulse*.8),0,1));if(o.Procedural){
   foreach(var segment in hibiki.Build(o,stars,w,h,dt,motion.Speed,pulse,paused,light)){
    var tint=color;tint.W*=segment.Alpha;
    Line(segment.A,segment.B,tint,segment.Width,w,h);
   }
   return;
  }
  if(o.Style=="Estrellas"){int count=Math.Clamp(o.Stars,10,light?80:400);stars.Advance(count,dt,motion.Speed,o.Direction,paused);for(int i=0;i<count;i++){var p=stars.Position(i,w,h);double r=StarMotion.Radius(i)*(1+pulse*.5);for(int j=0;j<8;j++){var a=StarMotion.Ring[j];var b=StarMotion.Ring[j+1];Line(new((float)(p.X+a.X*r),(float)(p.Y+a.Y*r)),new((float)(p.X+b.X*r),(float)(p.Y+b.Y*r)),color,o.Line,w,h);}}return;}
  double spacing=Math.Clamp(o.Spacing,40,240);if(light)spacing=Math.Max(120,spacing);int cols=(int)Math.Ceiling(w/spacing)+3,rows=(int)Math.Ceiling(h/spacing)+3;if(grid.Length<cols*rows)grid=new Vector2[cols*rows];long startX=(long)Math.Floor(-motion.X/spacing)-1,startY=(long)Math.Floor(-motion.Y/spacing)-1;for(int y=0;y<rows;y++)for(int x=0;x<cols;x++){double gx=startX+x,gy=startY+y,warp=spacing*.08*pulse;grid[y*cols+x]=new((float)(gx*spacing+motion.X+Math.Sin(gx*.71+gy*.93+time*.3)*warp),(float)(gy*spacing+motion.Y+Math.Cos(gx*.83-gy*.63+time*.3)*warp));}for(int y=0;y<rows-1;y++)for(int x=0;x<cols-1;x++){var p=grid[y*cols+x];Line(p,grid[y*cols+x+1],color,o.Line,w,h);Line(p,grid[(y+1)*cols+x],color,o.Line,w,h);Line(p,grid[(y+1)*cols+x+1],color,o.Line,w,h);}
 }
}
#endif
