namespace WirePulse;

/// Persistent particle offsets: each point has its own depth, heading and gentle inertial sway.
public sealed class StarMotion {
 public static readonly (double X,double Y)[] Ring=Enumerable.Range(0,9).Select(i=>(Math.Cos(i*Math.PI/4),Math.Sin(i*Math.PI/4))).ToArray();
 readonly double[] x=new double[400],y=new double[400];double time;
 public static double Seed(uint index,uint salt){uint v=index^salt;v^=v>>16;v*=0x7feb352d;v^=v>>15;v*=0x846ca68b;v^=v>>16;return(v&0xffffff)/16777216d;}
 readonly record struct Star(double Depth,double Phase,double Offset,double X,double Y,double Radius);
 static readonly Star[] stars=Enumerable.Range(0,400).Select(i=>{
  uint n=(uint)i;
  return new Star(.55+Seed(n,0xa12c)*1.1,Seed(n,0xb45d)*Math.PI*2,(Seed(n,0xc78e)-.5)*.85,
   Seed(n,0x1234abcd),Seed(n,0xbadf00d),1.5+Seed(n,0xabcdef01)*2);
 }).ToArray();
 public static double Radius(int index)=>stars[index].Radius;
 // Project overlapping circular bounds apart, carrying offsets into the next frame.
 public void Separate(int count,double width,double height,double scale,double size){
  Span<(double X,double Y)> points=stackalloc (double,double)[count];
  for(int i=0;i<count;i++){
   points[i]=CatPosition(i,width,height,size);
   for(int j=0;j<i;j++){
    double dx=points[i].X-points[j].X, limit=scale*(Radius(i)+Radius(j));
    if(Math.Abs(dx)>=limit)continue;
    double dy=points[i].Y-points[j].Y,d2=dx*dx+dy*dy;
    if(d2>=limit*limit)continue;
    double distance=Math.Sqrt(d2),push=(limit-distance)*.5;
    double a=distance>0?dx/distance*push:push,b=distance>0?dy/distance*push:0;
    x[i]+=a;y[i]+=b;x[j]-=a;y[j]-=b;
    points[i].X+=a;points[i].Y+=b;points[j].X-=a;points[j].Y-=b;
   }
  }
 }
 public void Advance(int count,double dt,double speed,double direction,bool paused){
  if(paused)return;
  dt=Math.Clamp(dt,0,.1);time+=dt;
  if(speed==0 || dt==0)return;
  double angle=direction*Math.PI/180;
  for(int i=0;i<Math.Min(count,x.Length);i++){
   ref readonly var star=ref stars[i];
   double heading=angle+star.Offset+Math.Sin(time*(.22+star.Depth*.2)+star.Phase)*.22;
   x[i]+=Math.Cos(heading)*speed*star.Depth*dt;
   y[i]+=Math.Sin(heading)*speed*star.Depth*dt;
  }
 }
 // Fixed half-diagonal at maximum pulse keeps the wrap period independent of beat and spin.
 public (double X,double Y) CatPosition(int index,double width,double height,double size){
  double margin=Radius(index)*size*6.825*1.5*Math.Sqrt(2);
  return (SpaceBackground.Wrap(stars[index].X*width+x[index]+margin,width+2*margin)-margin,
          SpaceBackground.Wrap(stars[index].Y*height+y[index]+margin,height+2*margin)-margin);
 }
 public (double X,double Y) Position(int index,double width,double height)=>
  (SpaceBackground.Wrap(stars[index].X*width+x[index],width),SpaceBackground.Wrap(stars[index].Y*height+y[index],height));
}
