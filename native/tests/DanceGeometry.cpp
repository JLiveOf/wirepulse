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
 // Older clips ignore the cue. A sustained cue keeps looping until the track changes.
 o[6]=1;o[13]=3;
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
 assert(starts==1&&s.flareTime>0);
 o[13]=0;for(int i=0;i<220;i++)s.pose(.01f,o);
 o[13]=3;o[4]=2;s.pose(.01f,o);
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
 // Verify the source cadence and exact return to frame zero at 60 Hz.
 Scene clip;
 clip.prepare(2);clip.weld={0,1};clip.width=clip.height=128;
 clip.firstFrames=60;clip.secondBase=163;clip.flareBase=201;
 clip.turnFrames=50;clip.seatedBase=267;
 clip.xyz.resize((267+364)*2);
 for(int i=0;i<631;i++)clip.xyz[2*i+1]={0,0,float(i)};
 for(int style:{1,2,3,4}){
  int frames=style==1?60:style==2?38:style==3?50:364;
  int base=style==1?103:style==2?163:style==3?217:267;
  o[13]=style==4?0:float(style);o[4]=style==4?2:5;
  clip.style=style==2?2:1;clip.cycle=0;clip.dance=style<3?1:0;
  clip.flareTime=style==3?1.05f:-1;
  clip.rest=style==4?38:0;clip.seatedWeight=style==4?1:0;
  for(int k=0;k<=frames;k++){
   clip.pose(k?1.f/60:0,o);
   assert(fabsf(clip.posed[1].z-(base+k%frames))<.03f);
  }
 }
 // The floor follows the lowest projected point at every viewing angle.
 Scene floor;
 floor.prepare(3);floor.weld={0,1,2};
 floor.xyz.resize(122*3);
 floor.meshes.resize(1);floor.meshes[0].uv.resize(3);
 for(int i=0;i<122;i++){
  floor.xyz[3*i]={-.4f,-.8f,.3f};
  floor.xyz[3*i+1]={.6f,-.9f,-.4f};
  floor.xyz[3*i+2]={0,1,0};
 }
 for(int w:{52,160,480}){
  floor.width=w;floor.height=270;
  for(int yaw=0;yaw<360;yaw+=5){
   o[7]=float(yaw);floor.pose(.016f,o);
   float bottom=0;
   for(auto p:floor.screen){
    assert(p.x>=1.99f && p.x<=w-1.99f && p.y>=1.99f);
    bottom=max(bottom,p.y);
   }
   assert(fabsf(bottom-268)<.001f);
  }
 }
}
