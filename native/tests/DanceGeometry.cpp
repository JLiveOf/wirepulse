// Standalone C++17 regression. Synthetic rigid segment, no avatar resources.
#include "../Spatial.cpp"
#include <cassert>

int main(){
 Scene s;
 s.prepare(2);
 s.width=s.height=128;
 s.weld={0,1};
 s.danceLevels=8;
 s.xyz.resize(255*2);
 for(int i=0;i<255;i++){
  int band=i<103?0:1+(i-103)/19;
  float angle=band*2.4f/8;
  s.xyz[i*2+1]={cosf(angle),sinf(angle),0};
 }
 float o[36]={};
 o[5]=1;o[8]=28;
 for(int k=0;k<=256;k++){
  s.dance=k/256.f;
  for(float phase:{0.f,.5f,.99999f}){
   s.cycle=phase;
   s.pose(0,o);
   auto v=s.posed[1]-s.posed[0];
   assert(v.dot(v)>.977f && v.dot(v)<1.001f);
   float angle=atan2f(v.y,v.x);
   assert(fabsf(angle-s.dance*2.4f)<.001f);
  }
 }
 // Older clips ignore the cue. A sustained cue must start only one flare.
 o[6]=1;o[13]=1;
 s.pose(.01f,o);assert(s.flareTime<0);
 s.flareBase=255;
 s.xyz.resize((255+56)*2);
 for(int i=0;i<56;i++)s.xyz[(255+i)*2+1]={0,0,1};
 int starts=0;
 for(int k=0;k<600;k++){
  bool idle=s.flareTime<0;
  s.pose(.01f,o);
  if(idle&&s.flareTime>=0)starts++;
  if(k==145)assert(s.posed[1].z>.99f);
 }
 assert(starts==1&&s.flareTime<0);
 o[13]=0;s.pose(.01f,o);
 o[13]=1;o[4]=2;s.pose(.01f,o);
 assert(s.flareTime<0);
 o[13]=0;
 // Stop dancing before sitting, then stand before resuming.
 for(int mode:{2,5}){
  o[4]=float(mode);
  for(int i=0;i<200;i++){
   s.pose(1.f/60,o);
   assert(!s.rest||!s.dance);
  }
  if(mode==2)assert(s.rest==38);
  else assert(s.dance>.99f);
 }
}
