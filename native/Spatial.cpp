// WirePulse scene rasterizer. All geometry is in memory, no files or scripting.
#include <vector>
#include <map>
#include <array>
#include <algorithm>
#include <cmath>
#include <chrono>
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
 bool facialSkin=false;
 U base=0,color=0xffffff,w=0,h=0,variants=0;
 vector<UV> uv;
 vector<U> indices,pixels;
};
struct Scene{
 bool avatar=false;
 vector<Mesh> meshes;
 vector<V> xyz,posed,normals;
 vector<U> weld;
 vector<Point> screen;
 vector<float> depth;
 vector<U> samples;
 int flareBase=0;
 float flareTime=-1;
 int seatedBase=0;
 float seatedFrame=0,seatedWeight=0;
 int firstFrames=19,secondBase=0,turnFrames=40,style=1;
 int danceLevels=1;
 int vertices=0,width=0,height=0;
 float floorMargin=2;
 U* output=nullptr;
 bool regional=false;
 float latitude=0,longitude=0;
 double solarPhase=0,lunarPhase=0;
 float tablet=0;
 float rest=0,quiet=0,dance=0,t=0,cycle=0,travel=0,spin=0;
 float danceTempo=0,missingTempo=0,accent=0;
 void advanceDance(float dt,float bpm,float pulse){
  // The baked clip contains a left AND a right step, with two downbeats.
  // Preserve phase when the source changes or briefly loses the track tempo.
  bool valid=bpm>=40 && bpm<=400;
  missingTempo=valid?0.f:missingTempo+dt;
  float target=valid?bpm:(missingTempo<1.5f && danceTempo>0?danceTempo:110.f);
  if(target>200)target*=.5f;
  danceTempo=danceTempo>0?danceTempo+(target-danceTempo)*(1-expf(-3.f*dt)):target;
  cycle=fmodf(cycle+dt*danceTempo/120.f,1.f);
  accent+=(clamp(pulse,0.f,1.f)-accent)*(1-expf(-12.f*dt));
 }
 void prepare(int n){
  vertices=n;posed.resize(n);normals.resize(n);screen.resize(n);
 }
 void load(Reader r){
  const U version=r.number(~0u);
  if(version==0x34425057)firstFrames=60;
  else if(version!=0x33425057)throw invalid_argument("version");
  auto count=r.number(256),frames=r.number(103+firstFrames*8);
  if(frames<U(103+firstFrames)||(frames-103)%firstFrames||!count)throw invalid_argument("frames");
  danceLevels=(frames-103)/firstFrames; // Legacy 122-frame clips have one level.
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
  if(vertices*frames>r.left/sizeof(V))throw invalid_argument("truncated clip");
  xyz.resize(vertices*frames);r.read(xyz.data(),xyz.size());
  for(auto p:xyz)if(!(p.dot(p)<10000))throw invalid_argument("nonfinite vertex");
  // Imported face and forehead share boundary vertices but separate materials.
  // Never weld the hair, eyebrows or expression masks into the skin.
  if(r.left>=sizeof(U)+count && r.number(~0u)==0x4e494b53){
   for(auto& m:meshes){
    uint8_t flag;r.read(&flag,1);m.facialSkin=flag==1;
   }
  }
  // BRK1 holds 16 lowering poses and 40 phases of a seamless flare.
  // DNC1 prepends the second routine and samples every flare frame.
  const U trailer=r.left>=sizeof(U)?r.number(~0u):0;
  if(firstFrames==60 && trailer!=0x31434e44)throw invalid_argument("missing dances");
  if(trailer==0x314b5242 || trailer==0x31434e44){
   int extra=0;
   if(trailer==0x31434e44){
    secondBase=int(frames);extra=38*danceLevels;turnFrames=50;
   }
   size_t n=size_t(vertices)*(extra+16+turnFrames);
   if(secondBase && r.left==(n+364u*vertices)*sizeof(V)){
    seatedBase=int(frames)+extra+16+turnFrames;
    n+=364u*vertices;
   }
   if(r.left!=n*sizeof(V))throw invalid_argument("flare length");
   flareBase=int(frames)+extra;
   auto start=xyz.size();
   xyz.resize(start+n);r.read(xyz.data()+start,n);
   for(size_t i=start;i<xyz.size();i++)if(!(xyz[i].dot(xyz[i])<10000))throw invalid_argument("flare vertex");
  }
  map<array<int,3>,U> skinGroups;
  weld.resize(vertices);
  for(const auto& m:meshes){
   map<array<int,3>,U> localGroups;
   auto& groups=m.facialSkin?skinGroups:localGroups;
   for(U j=0;j<m.uv.size();j++){
    U i=m.base+j;auto p=xyz[i]*10000.f;
    array<int,3> key={int(roundf(p.x)),int(roundf(p.y)),int(roundf(p.z))};
    weld[i]=groups.emplace(key,i).first->second;
   }
  }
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
   if(det>0 && (earth || (avatar && m.variants)))continue;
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
     U rgb=m.color;float coverage=1;
     if(m.variants){
      float tx=u.u*k+v.u*f+w.u*g,ty=u.v*k+v.v*f+w.v*g;
      U col=U(min(float(m.w-1),max(0.f,tx*m.w)));
      U row=U(min(float(m.h-1),max(0.f,ty*m.h)));
      U pixel=m.pixels[(min(U(face),m.variants-1)*m.h+row)*m.w+col];
      if(avatar && (m.variants>1 || (m.color==0 && m.variants))){
       // Filter the facial mask in premultiplied space over the underlying skin.
       float px=clamp(tx*m.w-.5f,0.f,float(m.w-1)),py=clamp(ty*m.h-.5f,0.f,float(m.h-1));
       U x0=U(px),x1=min(x0+1,m.w-1),y0=U(py),y1=min(y0+1,m.h-1);
       const U* layer=m.pixels.data()+min(U(face),m.variants-1)*m.h*m.w;
       float dx=px-x0,dy=py-y0;
       U colors[]={layer[y0*m.w+x0],layer[y0*m.w+x1],layer[y1*m.w+x0],layer[y1*m.w+x1]};
       if(((colors[0]|colors[1]|colors[2]|colors[3])>>24)==0)continue;
       float weights[]={(1-dx)*(1-dy),dx*(1-dy),(1-dx)*dy,dx*dy};
       float r=0,g=0,b=0;coverage=0;
       for(int j=0;j<4;j++){
        U c=colors[j];float a=weights[j]*(c>>24)/255.f;
        coverage+=a;r+=(c&255)*a;g+=((c>>8)&255)*a;b+=((c>>16)&255)*a;
       }
       if(coverage<.002f)continue;
       pixel=channel(r/coverage)|(channel(g/coverage)<<8)|(channel(b/coverage)<<16);
      }else if(pixel<0x60000000u)continue;
      rgb=((pixel&255)<<16)|(pixel&0xff00)|((pixel>>16)&255);
     }
     depth[idx]=z;
     float light=A.shade*k+B.shade*f+C.shade*g;
     float edge=A.rim*k+B.rim*f+C.rim*g;
     U red=channel((rgb>>16)*light+edge*(avatar?1.f:.35f));
     U green=channel(((rgb>>8)&255)*light+edge*(avatar?1.f:.72f));
     U blue=channel((rgb&255)*light+edge);
     if(coverage<1){
      U under=output[idx];
      red=channel(red*coverage+((under>>16)&255)*(1-coverage));
      green=channel(green*coverage+((under>>8)&255)*(1-coverage));
      blue=channel(blue*coverage+(under&255)*(1-coverage));
     }
     output[idx]=0xff000000u|(red<<16)|(green<<8)|blue;
    }
   }
  }
 }
 void pose(float dt,const float* o){
  bool active=(o[0]>.014f || (secondBase && o[13]>0)) && o[6]>0;
  quiet=active?0:quiet+dt;
  int mode=int(o[4]);
  bool musical=mode==0||(mode>=3&&mode<=6);
  // Explicit previews override the automatic draw without changing it.
  bool preview=mode>=10 && mode<=12;
  bool requested=flareBase && o[5]>0 && (mode==12 || (o[13]==3 && musical && o[6]>0));
  constexpr float lead=.4f,lower=.65f,turns=50.f/60,total=lead+2*lower+turns;
  if(requested && rest==0 && flareTime<0)flareTime=0;
  if(flareTime>=0){
   if(!requested && flareTime<lead+lower)flareTime=total-flareTime;
   flareTime+=dt;
   if(requested && flareTime>=lead+lower+turns && flareTime-dt<lead+lower+turns)
    flareTime-=turns;
   if(flareTime>=total)flareTime=-1;
  }
  int desired=secondBase && (preview?mode==11:o[13]==2)?2:1;
  if(dance==0 && style!=desired){style=desired;cycle=0;}
  bool performing=flareTime>=0;
  bool bed=mode==8||(!mode&&quiet>=22);
  bool watching=mode==13;
  tablet=clamp(tablet+dt*(watching&&rest==38?1.7f:-2.2f),0.f,1.f);
  bool sit=watching||tablet>0||bed||mode==2||mode==7||(!mode&&quiet>=7);
  float target=bed?102.f:sit?38.f:0.f;
  // Finish lowering the arms before starting the separate sitting clip.
  if(!watching && !tablet && seatedBase && rest==38 && target==38){
   seatedFrame=fmodf(seatedFrame+60*dt,364.f);
   seatedWeight=min(1.f,seatedWeight+dt*6);
  }else{
   seatedWeight=max(0.f,seatedWeight-dt*4);
   if(!seatedWeight)seatedFrame=0;
  }
  if(!performing&&seatedWeight==0&&(!sit||dance==0))rest+=clamp(target-rest,-dt*33,dt*20);
  float drive=0;
  if(!performing && !sit && rest==0 && style==desired){
   if(preview)drive=1;
   else if(mode>=3 && mode<=6)drive=mode==3?.28f:mode==4?.55f:mode==5?1.f:.8f;
   else if(!mode && active)drive=secondBase && o[13]>0?1.f:min(1.f,o[0]*1.3f);
  }
  dance+=(drive-dance)*(1-expf(-(performing?18.f:sit||style!=desired?12.f:5.f)*dt));
  if(drive==0 && dance<.001f)dance=0;
  const int stride=style==2?38:firstFrames;
  if(secondBase)cycle=fmodf(cycle+dt*(style==2?60.f/38:1.f),1.f);
  else advanceDance(dt,o[1],o[2]);
  float phase=stride*cycle;
  int left=min(stride-1,int(phase)),right=(left+1)%stride;
  // Only blend adjacent amplitudes. Direct rest-to-peak XYZ blending
  // compresses limbs when the rotations differ by nearly half a turn.
  float amount=clamp(dance*o[5],0.f,1.f)*danceLevels;
  int band=min(danceLevels-1,int(amount));
  int next=(style==2?secondBase:103)+stride*band;
  int s=int(rest),s2=min(102,s+1);
  auto sample=[&](int i,int j,int id,float f){return xyz[i*vertices+id]*(1-f)+xyz[j*vertices+id]*f;};
  float blend=rest-s;
  if(seatedWeight>0){
   s=seatedBase+int(seatedFrame);
   s2=seatedBase+(int(seatedFrame)+1)%364;
   blend=seatedFrame-int(seatedFrame);
  }
  if(flareTime>=lead){
   float elapsed=flareTime-lead;
   if(elapsed<lower || elapsed>=lower+turns){
    float frame=16*clamp(min(elapsed,total-flareTime)/lower,0.f,1.f);
    int index=int(frame);
    s=index?flareBase+index-1:0;
    s2=flareBase+index;
    blend=frame-index;
   }else{
    float frame=fmodf((elapsed-lower)*turnFrames/turns,float(turnFrames));
    int index=int(frame);
    s=flareBase+16+index;s2=flareBase+16+(index+1)%turnFrames;
    blend=frame-index;
   }
  }
  float fit=min(1.f,float(width)/height*1.72f);
  float lieFit=clamp((rest-59)/21.f,0.f,1.f);
  float scale=fit+(min(1.f,float(width)/height)-fit)*lieFit;
  if(performing){
   float floorPose=clamp(min(flareTime-lead,total-flareTime)/lower,0.f,1.f);
   scale+=(min(scale,float(width)/height*1.05f)-scale)*floorPose;
  }
  float zoom=1/tanf(o[8]*.008726646f);
  float wave=sinf(t*1.55f);
  // Change the viewing angle rigidly, preserving all joint distances.
  auto ease=[](float x){x=clamp(x,0.f,1.f);return x*x*(3-2*x);};
  float seated=ease((rest-15)/23.f),lying=ease((rest-49)/49.f);
  float pitch=-.22f*seated-.68f*lying, yaw=-.22f*seated+.27f*lying;
  float cs=cosf(-.08f*lying),sn=sinf(-.08f*lying);
  float lift=ease(tablet);
  for(int i=0;i<vertices;i++){
   V p=band?sample(next-stride+left,next-stride+right,i,phase-left):sample(s,s2,i,blend);
   if(seatedWeight>0 && seatedWeight<1){
    V centre=xyz[38*vertices+i];
    p=centre+(p-centre)*seatedWeight;
   }
   if(amount>0){
    V q=sample(next+left,next+right,i,phase-left);
    p=p+(q-p)*(amount-band);
   }
   if(lift>0){
    // Use the standing bind pose for segmentation, independent of the sitting clip.
    V bind=xyz[i];
    float arm=ease((fabsf(bind.x)-.16f)/.075f)*ease((.08f-bind.y)/.09f)*ease((bind.y+.59f)/.07f);
    V shoulder={copysignf(.20f,bind.x),-.14f,0};
    p=shoulder+(p-shoulder).tilt(-1.12f*lift*arm);
    float nod=lift*ease((bind.y+.095f)/.15f)*(.23f+.028f*sinf(t*2.1f));
    p=p.tilt(nod);
   }
   if(seated>0){
    // Roll onto the side. Heel, pelvis and supporting arm share the baseline.
    // Breathing expands the upper rib cage only, away from contact points.
    p=p.tilt(pitch).turn(yaw);
    p={cs*p.x+sn*p.y,cs*p.y-sn*p.x,p.z};
    float chest=clamp(1-fabsf(p.x)*4,0.f,1.f);
    p.z+=.006f*lying*wave*chest*chest;
   }
   p=p.turn(o[7]*.017453293f);
   p.y+=(performing?0.f:.007f)*(1-lying)*wave*(p.y+1)*(1-min(1.f,amount))+.016f*dance*accent;
   p=p*scale;p.y+=scale-1;
   posed[i]=p;normals[i]={};
  }
  for(auto& m:meshes){
   for(size_t j=0;j<m.indices.size();j+=3){
    U a=m.base+m.indices[j],b=m.base+m.indices[j+1],c=m.base+m.indices[j+2];
    V n=(posed[b]-posed[a]).cross(posed[c]-posed[a]);
    for(U ix:{a,b,c})normals[weld[ix]]=normals[weld[ix]]+n;
   }
  }
  // Key direction, ambient, diffuse, highlight, gloss and rim, in editor order.
  struct Light {V key;float ambient,diffuse,specular,gloss,rim;};
  static const Light lights[]={
   {{0,0,1},1,0,0,1,0},                    // Unlit
   {{.42f,.46f,.78f},.84f,.36f,92,24,24}, // Canal Mii
   {{-.12f,.86f,.5f},.39f,.79f,36,32,0},  // Wii Play
   {{-.48f,.65f,.59f},.66f,.55f,49,32,3}, // Resort
   {{.24f,.45f,.86f},.82f,.29f,48,13,6},  // Wii Room
   {{.65f,.62f,.44f},.64f,.52f,0,1,0},    // Simple
   {{-.62f,.54f,.57f},.88f,.24f,102,17,7},// 3DS
   {{-.72f,.42f,.55f},.6f,.63f,54,23,54}, // Wii U
   {{-.18f,.55f,.81f},.78f,.29f,12,8,2}   // Switch
  };
  const int style=clamp(int(o[12]),0,8);
  const Light light=lights[style];
  V halfVector=(light.key+V{0,0,1}).norm();
  for(const auto& m:meshes){
   bool mask=m.variants>1 || (m.color==0 && m.variants);
   bool hair=!m.facialSkin && !m.variants && max({m.color>>16,(m.color>>8)&255,m.color&255})<48;
   bool skin=m.facialSkin || m.variants==1 || (!m.variants && (m.color>>16)>170 && (m.color&255)<(m.color>>16));
   for(U i=m.base;i<m.base+m.uv.size();i++){
    V p=posed[i],n=normals[weld[i]].norm();
    float z=1.197f*zoom-p.z;
    float factor=height*.5f*zoom/max(.1f,z);
    float diffuse=max(0.f,n.dot(light.key));
    float lum=light.ambient+light.diffuse*diffuse;
    float rim=1-clamp(n.z,0.f,1.f);
    float shine=light.specular*powf(max(0.f,n.dot(halfVector)),light.gloss)+light.rim*rim*rim;
    if(style==2 && skin)lum+=.17f;
    if(style==5)lum=min(1.f,.68f+.7f*diffuse);
    if(hair){
     lum=style==8?.92f:style==4?.52f:.14f;
     if(style==7){
      float stripe=(n.y-.55f)*7;
      shine=46*expf(-stripe*stripe)+68*rim*rim;
     }
    }else if(mask){
     lum=1;shine*=style==1||style==6?.3f:0;
    }else if(skin){
     shine*=.35f;
     if(style==8)lum=min(1.05f,.88f+.22f*diffuse);
    }
    screen[i]={width*.5f+p.x*factor,height*.5f-p.y*factor,1/max(.1f,z),lum*o[9],shine*o[9]};
   }
  }
  auto originalCount=screen.size();
  if(tablet>0){
   // A rigid slab rises from the lap and tilts toward the eyes.
   auto corner=[&](float x,float y,float z){
    V q=V{x,y,z}.tilt(.97f-.52f*lift).turn(1.48f*(1-lift));
    q=q+V{.22f*(1-lift),-.61f+.34f*lift,-.31f+.79f*lift};
    q=q.tilt(pitch).turn(yaw).turn(o[7]*.017453293f)*scale;
    q.y+=scale-1;
    float depth=max(.1f,1.197f*zoom-q.z),f=height*.5f*zoom/depth;
    screen.push_back({width*.5f+q.x*f,height*.5f-q.y*f,1/depth,o[9],0});
   };
   for(float z:{-.017f,.017f})for(float y:{-.145f,.145f})for(float x:{-.235f,.235f})
    corner(x,y,z);
  }
  // Anchor the projected silhouette, including toes and hands in a flare.
  // A single uniform scale preserves proportions at narrow aspect ratios.
  if(!screen.empty() && width>4 && height>4){
   float bottom=screen.front().y,top=bottom,halfSpan=0;
   for(const auto& v:screen){
    bottom=max(bottom,v.y);top=min(top,v.y);
    halfSpan=max(halfSpan,fabsf(v.x-width*.5f));
   }
   const float pad=min(floorMargin,.2f*min(width,height));
   const float fitX=(width*.5f-pad)/max(1.f,halfSpan);
   const float fitY=(height-2*pad)/max(1.f,bottom-top);
   const float factor=clamp(min(fitX,fitY),.0f,1.f);
   for(auto& v:screen){
    v.x=width*.5f+(v.x-width*.5f)*factor;
    v.y=height-pad-(bottom-v.y)*factor;
   }
  }
  int face=o[10]?(rest>91||(rest>46&&rest<49)?1:o[11]&&fmodf(t,4.6f)>4.47f?2:0):0;
  for(auto& m:meshes)draw(m,face,false);
  if(tablet>0){
   Mesh pad;pad.base=U(originalCount);pad.uv.resize(8);
   pad.color=0x9bdcff;pad.indices={0,1,2,2,1,3};draw(pad,0,false);
   pad.color=0x313947;pad.indices={4,5,6,6,5,7};draw(pad,0,false);
   pad.color=0x717e93;pad.indices={0,1,4,4,1,5,2,3,6,6,3,7,0,2,4,4,2,6,1,3,5,5,3,7};draw(pad,0,false);
   screen.resize(originalCount);
  }
  // Hair and face cards can extend beyond their opaque texels. Anchor the
  // last covered sample, keeping the same margin before multisample resolve.
  if(rest>0 && width>4 && height>4){
   int last=height*width-1;
   while(last>=0 && !(output[last]>>24))--last;
   if(last>=0){
    int gap=height-1-int(floorMargin)-last/width;
    if(gap>0){
     memmove(output+gap*width,output,sizeof(U)*width*(height-gap));
     fill_n(output,gap*width,0u);
    }
   }
  }
 }
 void gaia(float dt,const float* o){
  // Latitude, longitude and orbital distance. The Earth atlas has its
  // prime meridian on -Z. Work in geographic coordinates before rotation.
  static constexpr float shots[][3]={
   {23,13,3.7f},{-24,134,1.84f},{42,-103,1.52f},{64,101,2.78f},
   {-11,-56,3},{29,79,1.76f},{-19,23,1.95f},{53,-110,7.8f},
   {47,98,3.3f},{-30,-64,2.65f}};
  constexpr float pi=3.14159265f,rad=pi/180;
  spin+=o[4]*dt;travel+=dt*o[5];
  float step=travel/max(2.f,o[6]);
  int current=clamp(int(o[7]),0,9),next=current;
  int pass=0,nextPass=0;
  float blend=0;
  if(o[8]){
   int enabled[20],n=0;
   for(int i=0;i<10;i++)if(o[18+i]){
    enabled[n++]=i;
    if(n%4==3 && meshes.size()>1)enabled[n++]=10;
   }
   if(n && enabled[n-1]!=10 && meshes.size()>1)enabled[n++]=10;
   if(n){pass=int(step)/n;nextPass=(int(step)+1)/n;current=enabled[int(step)%n];next=enabled[(int(step)+1)%n];}
   blend=clamp(1-(1-(step-floorf(step)))*o[6]/max(.1f,o[9]),0.f,1.f);
   blend=blend*blend*(3-2*blend);
  }
  const float lunar=(current==10?1-blend:0)+(next==10?blend:0);
  // Zoom out in transit so the entire path between the bodies is visible.
  float bridge=4*lunar*(1-lunar);
  auto distance=[&](int i){return i==10?.89f:clamp(shots[i][2],max(1.15f,o[28]),max({1.15f,o[28],o[29]}));};
  float dist=distance(current)*(1-blend)+distance(next)*blend+3.75f*bridge;
  // Apparent solar longitude, obliquity and Greenwich sidereal angle (UTC).
  // Convert the subsolar point to the same Earth-fixed frame as the atlas.
  double days=chrono::duration<double>(chrono::system_clock::now().time_since_epoch()).count()/86400.-10957.5;
  constexpr double deg=3.141592653589793/180.;
  double mean=(357.5291+.98560028*days)*deg;
  double lambda=(280.459+.98564736*days+1.915*sin(mean)+.020*sin(2*mean))*deg;
  double eps=(23.4393-.0000003563*days)*deg;
  double ra=atan2(cos(eps)*sin(lambda),cos(lambda));
  float subLon=float(remainder(ra-(280.46061837+360.98564736629*days)*deg,360*deg));
  float subLat=float(asin(sin(eps)*sin(lambda)));
  V solar=V{0,0,1}.tilt(-subLat).turn(pi+subLon);
  V sun=solar.turn(spin).tilt(o[17]);
  auto direction=[&](int i,int cycle){
   if(i==5 || i==6){
    V north=(V{0,1,0}-solar*solar.y).norm();
    float limb=asinf(1/distance(i))+.09f*sinf(.19f*t)*(i==5?1:-1);
    return north*sinf(limb)-solar*cosf(limb);
   }
   static constexpr float route[][2]={
    {40.42f,-3.70f},{36.39f,139.06f},{42,-103},{64,101},{-11,-56},
    {29,79},{-19,23},{53,-110},{47,98},{-30,-64},
    {23,13},{-24,134},{48.86f,2.35f},{52.52f,13.4f},{19.43f,-99.13f},
    {4.71f,-74.07f},{-1.29f,36.82f},{39.9f,116.4f},{39.93f,32.86f},{46.95f,7.45f},
    {41.65f,-.89f},{35.01f,135.77f},{-15.79f,-47.88f},{50.08f,14.44f},{52.23f,21.01f},
    {13.76f,100.5f},{-25.75f,28.19f},{33.57f,-7.55f},{28.61f,77.21f},{48.21f,16.37f}};
   // The regional view uses the closest inland landmark, never a GPS pin.
   if(i==0 && regional){
    static constexpr float inland[][2]={
     {40,-4},{42,1},{19,-99},{-35,-60},{5,-74},{36,139},{-33,149},{52,-1},{41,-75},
     {48,3},{52,13},{56,38},{64,101},{42,-103},{53,-110},{-24,134},{-11,-56},
     {23,13},{29,79},{-19,23},{47,98},{-30,-64},{32,105},{10,8},{-6,35}};
    float best=-2;V target{};
    for(auto& site:inland){
     float lat=site[0]*rad,lon=site[1]*rad;
     float score=sinf(lat)*sinf(latitude)+cosf(lat)*cosf(latitude)*cosf(lon-longitude);
     if(score>best){best=score;target=V{0,0,1}.tilt(-lat).turn(pi+lon);}
    }
    return target;
   }
   if(o[8]){
    const auto& site=route[10*(cycle%3)+i];
    return V{0,0,1}.tilt(-site[0]*rad).turn(pi+site[1]*rad);
   }
   return V{0,0,1}.tilt(-shots[i][0]*rad).turn(pi+shots[i][1]*rad);
  };
  V from=direction(current==10?0:current,pass),to=direction(next==10?0:next,nextPass);
  V anchor=(from*(1-blend)+to*blend).norm().turn(spin).tilt(o[17]);
  float yaw=atan2f(anchor.x,anchor.z),tilt=asinf(clamp(anchor.y,-1.f,1.f));
  // Orbit gently between arrivals. At each endpoint the target is centred.
  if(!o[8] && !(regional && current==0))yaw-=spin;
  float arc=sinf(pi*blend)*o[30];
  yaw+=.16f*arc;tilt+=.06f*arc;
  auto frame=[&](int i,int cycle)->V{
   if(i==5||i==6)return {0,.37f,1};
   if(i==9 || (o[8]&&i==7)){
    static constexpr V sides[]={{.34f,0,0},{-.34f,0,0},{-.32f,-.29f,0},{.32f,-.29f,0},{.32f,.29f,0},{-.32f,.29f,0}};
    return sides[(cycle+(i==7?3:0))%6];
   }
   return {};
  };
  V offset=frame(current,pass)*(1-blend)+frame(next,nextPass)*blend;
  float cx=width*(.5f+offset.x+(o[8]?0:.5f*o[10])),cy=height*(.5f+offset.y-(o[8]?0:.5f*o[11]));
  // The target stays inside the regional frame while the texture drifts.
  if(o[8]||regional)yaw+=(1-offset.z)*(.026f*sinf(spin*3)+.19f*arc);
  if(offset.z>0){
   float az=atan2f(-sun.x,-sun.z);
   yaw+=offset.z*atan2f(sinf(az-yaw),cosf(az-yaw));
   tilt+=offset.z*(asinf(sun.y)+asinf(1/max(1.01f,dist))+.095f*sinf(.22f*t)-tilt);
  }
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
  float moon=t*.021f;
  lunarPhase=fmod(lunarPhase+dt*(.021+.14*lunar+.85*bridge),2*pi);
  V satellite={4.2f*cosf(.28f*sinf(moon)),1.16f*sinf(moon),0};
  // Project a distant solar disc and its corona before depth-tested bodies.
  // Independent of camera speed and planet rotation, even on a static shot.
  solarPhase=fmod(solarPhase+dt*.038,6.283185307179586);
  float azimuth=o[16]+float(solarPhase);
  float sx=cx+min(.54f*height,.43f*width)*cosf(azimuth),sy=cy-.39f*height*sinf(azimuth)-.055f*height;
  if(offset.z>0){
   float horizon=focal/sqrtf(max(.01f,dist*dist-1));
   sx+=(cx+.06f*width*sinf(t*.054f)-sx)*offset.z;
   sy+=(cy-horizon+.065f*height*sinf(.22f*t)-sy)*offset.z;
  }
  float radius=max(1.f,.026f*height),extent=radius*7;
  for(int y=max(0,int(sy-extent));y<min(height,int(sy+extent)+1);y++)
   for(int x=max(0,int(sx-extent));x<min(width,int(sx+extent)+1);x++){
    float dx=x-sx,dy=y-sy,r=sqrtf(dx*dx+dy*dy)/radius;
    float disk=clamp((1-r)*radius+.5f,0.f,1.f);
    float glow=expf(-1.25f*max(0.f,r-1))+.1f*expf(-.12f*r*r);
    U& px=output[y*width+x];
    px=0xff000000u|(channel(((px>>16)&255)+255*disk+170*glow)<<16)|
     (channel(((px>>8)&255)+239*disk+88*glow)<<8)|channel((px&255)+196*disk+31*glow);
   }

  for(size_t j=0;j<meshes.size();j++){
   auto& m=meshes[j];
   V center=satellite*((j?1.f:0.f)-lunar);
   for(size_t i=m.base;i<m.base+m.uv.size();i++){
    V n=xyz[i].turn(j?float(lunarPhase)+yaw:spin).tilt(j?0:o[17]);
    V p=center+n.turn(-yaw).tilt(j?0:tilt);
    V normal=n.norm();
    float mu=normal.turn(-yaw).tilt(j?0:tilt).dot(V{-p.x,-p.y,dist-p.z}.norm());
    float day=clamp(normal.dot(j?sun.turn(-yaw).tilt(tilt).turn(yaw):sun),0.f,1.f);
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
API void wp_observer(Scene* s,float lat,float lon){
 if(!s)return;
 s->regional=fabsf(lat)<=90 && fabsf(lon)<=180;
 s->latitude=s->regional?lat*.017453293f:0;
 s->longitude=s->regional?lon*.017453293f:0;
}
API void wp_draw(Scene* s,U* dest,int w,int h,float dt,const float* o){
 if(!s||!dest||!o||w<=0||h<=0||w>4096||h>4096)return;
 try{
  if(!isfinite(dt))return;
  for(int i=0;i<36;i++)if(!isfinite(o[i])||fabsf(o[i])>(i==3||i==33?16777215.f:100000.f))return;
  if(o[3]<0||o[33]<0||o[1]<0||(s->avatar&&(o[8]<1||o[8]>175)))return;
  bool aa=s->avatar&&max(w,h)<=800;
  s->floorMargin=aa?4.f:2.f;
  if(aa)s->samples.resize(4*w*h);
  s->width=aa?w*2:w;s->height=aa?h*2:h;s->output=aa?s->samples.data():dest;
  s->depth.assign(s->width*s->height,0.f);
  fill_n(s->output,s->depth.size(),s->avatar?0u:0xff000000u|U(o[3]));
  dt=clamp(dt,0.f,.1f);s->t+=dt;
  if(s->avatar)s->pose(dt,o);else s->gaia(dt,o);
  // Resolve four samples to premultiplied BGRA, including transparent edges.
  if(aa)for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   const U* p=&s->samples[4*w*y+2*x];
   U a=p[0],b=p[1],c=p[2*w],d=p[2*w+1];
   auto average=[](U a,U b,U c,U d){
    constexpr U mask=0x00ff00ff;
    return ((((a&mask)+(b&mask)+(c&mask)+(d&mask)+0x20002)>>2)&mask);
   };
   dest[y*w+x]=average(a,b,c,d)|(average(a>>8,b>>8,c>>8,d>>8)<<8);
  }
 }catch(...){}
}
API void wp_free(Scene* s){delete s;}
