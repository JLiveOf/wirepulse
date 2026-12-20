// Standalone C++17 regression test. No model or audio files required.
#include "../Spatial.cpp"
#include <cassert>
#include <cstdio>
int main(){
 for(int fps: {30,60,120,165}) {
  Scene s;
  float total=0;
  for(int f=0;f<fps*60;f++){
   auto last=s.cycle;s.advanceDance(1.f/fps,174,0);
   total+=s.cycle-last+(s.cycle<last);
  }
  printf("%d fps %.3f cycles/min\n",fps,total);
  assert(fabsf(total-87)<.1f);
  for(int f=0;f<fps;f++)s.advanceDance(1.f/fps,0,0);
  assert(s.danceTempo==174);
  float last=s.cycle;s.advanceDance(0,86,0);assert(s.cycle==last);
 }
}