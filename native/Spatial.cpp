// WirePulse scene rasterizer. All geometry is in memory, no files or scripting.
#include <vector>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <cstdint>
#include <memory>
#include <stdexcept>
#ifdef _WIN32
#define API extern "C" __declspec(dllexport)
#else
#define API extern "C"
#endif
using namespace std;
using U=uint32_t;
struct V {
 float x,y,z;
 V operator+(V b)const{return {x+b.x,y+b.y,z+b.z};}
 V operator-(V b)const{return {x-b.x,y-b.y,z-b.z};}
 V operator*(float a)const{return {x*a,y*a,z*a};}
 float dot(V b)const{return x*b.x+y*b.y+z*b.z;}
 V norm()const{return *this*(1.f/sqrtf(max(1.e-10f,dot(*this))));}
 V cross(V b)const{return {y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x};}
 V turn(float a)const{return {x*cosf(a)+z*sinf(a),y,z*cosf(a)-x*sinf(a)};}
 V tilt(float a)const{return {x,y*cosf(a)-z*sinf(a),z*cosf(a)+y*sinf(a)};}
};
struct UV {float u,v;};
struct Point {float x,y,z,shade,rim;};
struct Reader{
 const uint8_t* data;
 size_t left;
 template<class T> void read(T* dst,size_t count){
  if(count>left/sizeof(T))throw invalid_argument("truncated");
  if(count)memcpy(dst,data,count*sizeof(T));
  data+=count*sizeof(T);left-=count*sizeof(T);
 }
 U number(U limit){
  U n;read(&n,1);
  if(n>limit)throw invalid_argument("invalid length");
  return n;
 }
};
struct Mesh{
 U base=0,color=0xffffff,w=0,h=0,variants=0;
 vector<UV> uv;
 vector<U> indices,pixels;
};
struct Scene{
 bool avatar=false;
 vector<Mesh> meshes;
 vector<V> xyz,posed,normals;
 vector<Point> screen;
 vector<float> depth;
 int vertices=0,width=0,height=0;
 U* output=nullptr;
 float rest=0,quiet=0,dance=0,t=0,cycle=0,travel=0,spin=0;
 void prepare(int n){
  vertices=n;posed.resize(n);normals.resize(n);screen.resize(n);
 }
 void load(Reader r){
  if(r.number(~0u)!=0x33425057)throw invalid_argument("version");
  auto count=r.number(256),frames=r.number(122);
  if(frames!=122||!count)throw invalid_argument("frames");
  meshes.resize(count);
  for(auto& m:meshes){
   U n=r.number(24000),indices=r.number(300000);
   if(!n||n+vertices>24000||indices%3)throw invalid_argument("geometry");
   m.base=vertices;vertices+=n;
   m.color=r.number(0xffffff);m.w=r.number(1024);m.h=r.number(1024);m.variants=r.number(3);
   if(m.variants&&(!m.w||!m.h))throw invalid_argument("texture");
   m.indices.resize(indices);r.read(m.indices.data(),indices);
   for(auto& i:m.indices)if(i>=n)throw invalid_argument("index");
   m.uv.resize(n);r.read(m.uv.data(),n);
   m.pixels.resize(m.w*m.h*m.variants);r.read(m.pixels.data(),m.pixels.size());
  }
  xyz.resize(vertices*frames);r.read(xyz.data(),xyz.size());
  for(auto p:xyz)if(!(p.dot(p)<10000))throw invalid_argument("nonfinite vertex");
  prepare(vertices);avatar=true;
 }
 static U channel(float x){return U(min(255.f,max(0.f,x)));}
 void draw(const Mesh& m,int face,bool earth){
  const Point* pts=screen.data()+m.base;
  for(size_t i=0;i<m.indices.size();i+=3){
   auto a=m.indices[i],b=m.indices[i+1],c=m.indices[i+2];
   Point A=pts[a],B=pts[b],C=pts[c];
   if(A.z<=0||B.z<=0||C.z<=0)continue;
   float x1=B.x-A.x,y1=B.y-A.y,x2=C.x-A.x,y2=C.y-A.y;
   float det=x1*y2-x2*y1;
   if(!isfinite(det)||abs(det)<.001f)continue;
   if(earth && det>0)continue;
   int x0=int(max(0.f,min({A.x,B.x,C.x}))),y0=int(max(0.f,min({A.y,B.y,C.y})));
   int xe=int(min(float(width-1),max({A.x,B.x,C.x}))),ye=int(min(float(height-1),max({A.y,B.y,C.y})));
   if(x0>xe||y0>ye)continue;
   UV u=m.uv[a],v=m.uv[b],w=m.uv[c];
   float inv=1/det;
   for(int y=y0;y<=ye;y++){
    float dy=y+.5f-A.y;
    for(int x=x0;x<=xe;x++){
     float dx=x+.5f-A.x;
     float f=(dx*y2-dy*x2)*inv,g=(dy*x1-dx*y1)*inv,k=1-f-g;
     if(min({k,f,g})<-.00001f)continue;
     int idx=y*width+x;
     float z=A.z*k+B.z*f+C.z*g;
     if(z<depth[idx])continue;
     U rgb=m.color;
     if(m.variants){
      float tx=u.u*k+v.u*f+w.u*g,ty=u.v*k+v.v*f+w.v*g;
      U col=U(min(float(m.w-1),max(0.f,tx*m.w)));
      U row=U(min(float(m.h-1),max(0.f,ty*m.h)));
      U pixel=m.pixels[(min(U(face),m.variants-1)*m.h+row)*m.w+col];
      if(pixel<0x60000000u)continue;
      rgb=((pixel&255)<<16)|(pixel&0xff00)|((pixel>>16)&255);
     }
     depth[idx]=z;
     float light=A.shade*k+B.shade*f+C.shade*g;
     float edge=A.rim*k+B.rim*f+C.rim*g;
     U red=channel((rgb>>16)*light+edge*.35f);
     U green=channel(((rgb>>8)&255)*light+edge*.72f);
     U blue=channel((rgb&255)*light+edge);
     output[idx]=0xff000000u|(red<<16)|(green<<8)|blue;
    }
   }
  }
 }
 void pose(float dt,const float* o){
  bool active=o[0]>.014f&&o[6]>0;
  quiet=active?0:quiet+dt;
  int mode=int(o[4]);
  bool bed=mode==8||(!mode&&quiet>=22);
  bool sit=bed||mode==2||mode==7||(!mode&&quiet>=7);
  float target=bed?102.f:sit?38.f:0.f;
  rest+=clamp(target-rest,-dt*33,dt*20);
  float drive=rest>1?0.f:(mode>=3&&mode<=6)?(mode==3?.28f:mode==4?.55f:mode==5?1.f:.8f):!mode&&active?min(1.f,o[0]*1.3f):0.f;
  dance+=(drive-dance)*(1-expf(-5*dt));
  cycle=fmodf(cycle+dt*(o[1]>40?o[1]:110)/60,1.f);
  float phase=103+19*cycle;
  int left=min(121,int(phase)),right=left==121?103:left+1;
  int s=int(rest),s2=min(102,s+1);
  auto sample=[&](int i,int j,int id,float f){return xyz[i*vertices+id]*(1-f)+xyz[j*vertices+id]*f;};
  float fit=min(1.f,float(width)/height*1.72f);
  float lying=clamp((rest-59)/21.f,0.f,1.f);
  float scale=fit+(min(1.f,float(width)/height)-fit)*lying;
  float zoom=1/tanf(o[8]*.008726646f);
  float wave=sinf(t*1.55f);
  for(int i=0;i<vertices;i++){
   V p=sample(s,s2,i,rest-s),q=sample(left,right,i,phase-left);
   p=p+(q-p)*min(1.f,dance*o[5]);
   p=p.turn(o[7]*.017453293f);
   p.y+=.007f*wave*(p.y+1)+.022f*dance*o[2];
   p=p*scale;p.y+=scale-1;
   posed[i]=p;normals[i]={};
  }
  for(auto& m:meshes){
   for(size_t j=0;j<m.indices.size();j+=3){
    U a=m.base+m.indices[j],b=m.base+m.indices[j+1],c=m.base+m.indices[j+2];
    V n=(posed[b]-posed[a]).cross(posed[c]-posed[a]);
    for(U ix:{a,b,c})normals[ix]=normals[ix]+n;
   }
  }
  for(int i=0;i<vertices;i++){
   V p=posed[i],n=normals[i].norm();
   float z=1.197f*zoom-p.z;
   float factor=height*.5f*zoom/max(.1f,z);
   float lum=(.71f+.33f*max(0.f,n.dot({.4f,.55f,.73f})))*o[9];
   screen[i]={width*.5f+p.x*factor,height*.5f-p.y*factor,1/max(.1f,z),lum,0};
  }
  int face=o[10]?(rest>91||(rest>46&&rest<49)?1:o[11]&&fmodf(t,4.6f)>4.47f?2:0):0;
  for(auto& m:meshes)draw(m,face,false);
 }
 void gaia(float dt,const float* o){
  static const float shots[][5]={{3.7f,.1f,0,0,0},{1.84f,.23f,.7f,.56f,-.52f},{1.52f,-.18f,1.15f,0,-1.59f},
    {2.78f,1.32f,1.9f,-.35f,.2f},{3,.08f,3.55f,.14f,0},{1.76f,.34f,4.52f,0,-1.03f},
    {1.95f,-.31f,1.91f,-.76f,.55f},{7.8f,.11f,1,0,.1f},{3.3f,-.88f,2.4f,.51f,-.22f},{2.65f,.42f,.3f,-.85f,.1f}};
  spin+=o[4]*dt;travel+=dt*o[5];
  float step=travel/max(2.f,o[6]);
  int current=clamp(int(o[7]),0,9),next=current;
  float blend=0;
  if(o[8]){
   int enabled[10],n=0;
   for(int i=0;i<10;i++)if(o[18+i])enabled[n++]=i;
   if(n){current=enabled[int(step)%n];next=enabled[(int(step)+1)%n];}
   blend=clamp(1-(1-(step-floorf(step)))*o[6]/max(.1f,o[9]),0.f,1.f);
   blend=blend*blend*(3-2*blend);
  }
  auto shot=[&](int i){return shots[current][i]*(1-blend)+shots[next][i]*blend;};
  float dist=clamp(shot(0),max(1.15f,o[28]),max({1.15f,o[28],o[29]}));
  float yaw=shot(2)+travel*.035f*o[30],tilt=shot(1)+.09f*sinf(.05f*travel)*o[30];
  float cx=width*(.5f+.5f*(shot(3)+o[10])),cy=height*(.5f-.5f*(shot(4)+o[11]));
  float focal=height*1.065f*o[12]*(1+o[13]*.025f*o[0]);
  U random=91873;
  auto rnd=[&](){random=1664525u*random+1013904223u;return (random>>8)/16777216.f;};
  for(int j=0;j<min(100000,int(o[14]));j++){
   float depth=.2f+rnd()*.8f;
   float x=rnd()+.07f*yaw*depth*o[31],y=rnd()+.12f*tilt*depth*o[31];
   float value=depth*depth*o[15]*(o[32]?.8f+.2f*sinf(t*2+j):1.f);
   U rgb=U(o[33]);
   output[int((y-floorf(y))*height)*width+int((x-floorf(x))*width)]=0xff000000u|(channel((rgb>>16)*value)<<16)|(channel(((rgb>>8)&255)*value)<<8)|channel((rgb&255)*value);
  }
  for(size_t j=0;j<meshes.size();j++){
   auto& m=meshes[j];
   float moon=t*.021f;
   V center=j?V{4.2f*cosf(moon),.74f*sinf(moon),4.2f*sinf(moon)}:V{};
   V sun={sinf(o[16]),.29f,cosf(o[16])};
   for(size_t i=m.base;i<m.base+m.uv.size();i++){
    V n=xyz[i].turn(j?moon:spin).tilt(j?0:o[17]);
    V p=(center+n).turn(-yaw).tilt(tilt);
    V normal=n.norm();
    float mu=normal.turn(-yaw).tilt(tilt).dot(V{-p.x,-p.y,dist-p.z}.norm());
    float day=clamp(normal.dot(sun),0.f,1.f);
    float edge=1-clamp(mu,0.f,1.f);
    float z=dist-p.z,ratio=focal/max(.1f,z);
    screen[i]={cx+p.x*ratio,cy-p.y*ratio,z>.1f?1/z:0,.085f+o[34]*(.15f+.86f*sqrtf(day)),j?0.f:o[35]*edge*edge*edge*(39+150*day)};
   }
   draw(m,0,true);
  }
 }
};
API Scene* wp_new(const uint8_t* bytes,int size){
 try{
  auto s=make_unique<Scene>();
  if(bytes && size>0)s->load({bytes,size_t(size)});
  return s.release();
 }catch(...){return nullptr;}
}
API int wp_planet(Scene* s,const uint8_t* data,int len,const U* pixels,int w,int h){
 if(!s||!data||len<16||!pixels||w<=0||h<=0||w>8192||h>8192)return 0;
 try{
  Reader r{data,size_t(len)};
  U n=r.number(65536),count=r.number(300000);float scale;r.read(&scale,1);
  if(!n||count%3)return 0;
  Mesh m;m.base=s->vertices;m.w=w;m.h=h;m.variants=1;
  s->xyz.resize(m.base+n);r.read(s->xyz.data()+m.base,n);
  for(U i=m.base;i<m.base+n;i++)s->xyz[i]=s->xyz[i]*scale;
  m.uv.resize(n);r.read(m.uv.data(),n);
  vector<uint16_t> indices(count);r.read(indices.data(),count);
  for(auto index:indices){if(index>=n)return 0;m.indices.push_back(index);}
  m.pixels.assign(pixels,pixels+w*h);
  s->prepare(m.base+n);s->meshes.push_back(move(m));return 1;
 }catch(...){return 0;}
}
API void wp_draw(Scene* s,U* dest,int w,int h,float dt,const float* o){
 if(!s||!dest||!o||w<=0||h<=0||w>4096||h>4096)return;
 try{
  if(!isfinite(dt))return;
  for(int i=0;i<36;i++)if(!isfinite(o[i])||fabsf(o[i])>(i==3||i==33?16777215.f:100000.f))return;
  if(o[3]<0||o[33]<0||o[1]<0||(s->avatar&&(o[8]<1||o[8]>175)))return;
  s->width=w;s->height=h;s->output=dest;s->depth.assign(w*h,0.f);
  fill_n(dest,w*h,s->avatar?0u:0xff000000u|U(o[3]));
  dt=clamp(dt,0.f,.1f);s->t+=dt;
  if(s->avatar)s->pose(dt,o);else s->gaia(dt,o);
 }catch(...){}
}
API void wp_free(Scene* s){delete s;}
