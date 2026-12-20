// Deltas in the rest pose's world axes, converted once into each joint's local frame.
export function choreography(T,model,pivot,camera,size){
 let strength=1;
 const joints=new Map();
 model.updateWorldMatrix(true,true);
 for(const name of ["Waist","Wrist_L","Wrist_R","Head","Spine_1","Spine_2","Arm_1_L","Arm_2_L","Arm_1_R","Arm_2_R","Leg_1_L","Leg_2_L","Leg_1_R","Leg_2_R","Ankle_L","Ankle_R"]){
  const bone=model.getObjectByName(name);
  if(!bone)continue;
  const world=bone.getWorldQuaternion(new T.Quaternion());
  joints.set(name,{bone,rest:bone.quaternion.clone(),world,inverse:world.clone().invert()});
 }
 const delta=new T.Quaternion(),euler=new T.Euler();
 function pose(name,x,y,z){
  const joint=joints.get(name);
  if(!joint)return;
  delta.setFromEuler(euler.set(x*strength,y*strength,z*strength));
  joint.bone.quaternion.copy(joint.rest).multiply(joint.inverse).multiply(delta).multiply(joint.world);
 }
 // Two-bone reach in the rig's world space. Keep the elbow below the palm.
 const shoulder=new T.Vector3(),elbowPos=new T.Vector3(),wrist=new T.Vector3();
 function support(side,amount){
  if(amount<=.001)return;
  const suffix=side===1?"_L":"_R";
  const upper=joints.get("Arm_1"+suffix)?.bone,lower=joints.get("Arm_2"+suffix)?.bone,hand=joints.get("Wrist"+suffix)?.bone;
  if(!upper||!lower||!hand)return;
  upper.getWorldPosition(shoulder);lower.getWorldPosition(elbowPos);hand.getWorldPosition(wrist);
  const a=shoulder.distanceTo(elbowPos),b=elbowPos.distanceTo(wrist);
  const goal=shoulder.clone().add(new T.Vector3(side===1?-.075:.12,side===1?.26:.23,side===1?.365:-.29));
  const axis=goal.clone().sub(shoulder),length=Math.min(a+b-.002,axis.length());
  if(length<=0)return;
  axis.normalize();
  const along=(a*a-b*b+length*length)/(2*length);
  const pole=new T.Vector3(side*.4,-1,side===1?.45:-.45);
  pole.addScaledVector(axis,-pole.dot(axis)).normalize();
  const bend=axis.clone().multiplyScalar(along).addScaledVector(pole,Math.sqrt(Math.max(0,a*a-along*along)));
  function point(bone,from,to){
   const q=bone.parent.getWorldQuaternion(new T.Quaternion()).invert();
   from.applyQuaternion(q).normalize();to.applyQuaternion(q).normalize();
   const target=new T.Quaternion().setFromUnitVectors(from,to).multiply(bone.quaternion);
   bone.quaternion.slerp(target,amount);
  }
  point(upper,elbowPos.sub(shoulder),bend.clone());
  lower.getWorldPosition(elbowPos);hand.getWorldPosition(wrist);
  point(lower,wrist.sub(elbowPos),axis.multiplyScalar(length).sub(bend));
 }
 const morphs=[],springs=[];
 model.traverse(node=>{
  if(node.isBone&&/^(hair|skirt|ribbon|spring)/i.test(node.name))springs.push([node,node.quaternion.clone()]);
  if(node.morphTargetDictionary)for(const [name,id] of Object.entries(node.morphTargetDictionary)){
   const key=/blink|eyeclose/i.test(name)?5:/smile|happy/i.test(name)?1:/surpris/i.test(name)?4:/browup/i.test(name)?7:0;
   if(key)morphs.push([node.morphTargetInfluences,id,key]);
  }
 });
 let gaze=0,look=0,nextLook=0,blink=2,blinkEnd=0,double=false,stretchAt=12;
 let low=0,mid=0,high=0,lag=0,mode=1,expression=0,hold=0,oldBeat=0;
 const smooth=x=>{x=Math.max(0,Math.min(1,x));return x*x*(3-2*x)};
 const damp=(a,b,k,dt)=>a+(b-a)*(1-Math.exp(-k*dt));
 const scale=2/size.y;
 let last=0,time=0,silence=0,phase=0,tempo=110,dance=0,seat=0,sleep=0,accent=0;
 let sitTime=0,bedTime=0;
 let lastAudio=null,age=1;
 return (t,audio)=>{
  const dt=Math.max(0,Math.min(.08,(t-last)/1000));
  last=t;
  const o=audio?.style||{},enabled=o.aOn??true;
  if(!enabled)return expression;
  const speed=o.aSpeed??1,amount=o.aAmount??1;
  strength=damp(strength,amount,7,dt);
  time+=dt*speed;
  if(audio!==lastAudio){age=0;lastAudio=audio;}else age+=dt;
  const bands=audio?.bands||[],gain=o.aGain??1;
  const peak=(lo,hi)=>{
   let v=0;
   for(let i=Math.floor(lo*bands.length);i<hi*bands.length;i++)v=Math.max(v,bands[i]||0);
   return Math.min(1,v*gain);
  };
  const audible=age<.8&&audio?.playing&&(o.aMusic??true);
  low=damp(low,audible?peak(0,.18):0,7,dt);
  mid=damp(mid,audible?peak(.18,.62):0,5,dt);
  high=damp(high,audible?peak(.62,1):0,9,dt);
  const energy=low*.46+mid*.36+high*.18,active=energy>.014;
  silence=active?0:silence+dt;
  const forced=Math.round(o.aState||0);
  mode=forced||(active?(sleep>.15?9:energy>.68?5:energy>.42?6:energy>.15?4:3):
    silence>22?8:silence>15?7:silence>7?2:1);
  if(active&&audio.bpm>=45&&audio.bpm<=240)tempo=damp(tempo,audio.bpm,4,dt);
  const beat=active?Math.min(1,audio.beat||0):0;
  let step=dt*Math.PI*Math.min(182,Math.max(62,tempo))/60;
  if(active&&audio.position>0){
   const target=(audio.position+age)*tempo*Math.PI/60;
   step+=Math.sin(2*(target-phase))*dt*.65;
  }
  if(beat>.65&&oldBeat<.65)step-=.085*Math.sin(2*phase);
  oldBeat=beat;
  phase=(phase+step)%(8*Math.PI);
  accent=damp(accent,beat,12,dt);
  const musical=mode>=3&&mode<=6;
  // Sit down in stages. The feet stay low until the hands take the weight.
  // Keep the hips seated while waking, then transfer weight onto the feet.
  const resting=[2,7,8].includes(mode);
  const stepTime=dt*speed;
  bedTime=Math.max(0,Math.min(3.2,bedTime+stepTime*(mode===8&&sitTime>=1.8?1:-2.7)));
  sitTime=Math.max(0,Math.min(1.9,sitTime+stepTime*(resting?1:bedTime>0?0:-1.6)));
  const ramp=(t,a,b)=>smooth((t-a)/(b-a));
  const gesture=(t,a,b,c)=>ramp(t,a,b)*(1-ramp(t,b,c));
  const crouch=gesture(sitTime,.05,.79,1.52);
  const brace=ramp(sitTime,.48,1.03)*(1-ramp(sitTime,1.32,1.86));
  const balance=gesture(sitTime,0,.32,.78);
  const extend=ramp(sitTime,.84,1.68);
  seat=ramp(sitTime,.15,1.34);
  // A pair of sleepy nods, an elbow plant, then roll and tuck.
  const nod=gesture(bedTime,0,.38,.72)+.8*gesture(bedTime,.74,1.05,1.47);
  const elbow=gesture(bedTime,.76,1.68,2.52);
  const tuck=ramp(bedTime,1.52,2.8);
  const pillow=ramp(bedTime,1.08,2.45);
  sleep=ramp(bedTime,1.22,2.96);
  const settle=gesture(bedTime,2.42,2.79,3.2);
  const style=o.aStyle||({3:5,4:2,5:4,6:3}[mode]||1);
  const drive=[0,.34,.57,.79,.96,.2][style]||.3;
  dance=damp(dance,musical?(1-seat)*drive:0,4,dt);
  const random=o.aRandom??true;
  if(time>nextLook){look=(Math.random()-.5)*.49;nextLook=time+2+Math.random()*5;}
  gaze=damp(gaze,random?look*(1-sleep):0,4,dt);
  if(time>stretchAt+3)stretchAt=time+10+Math.random()*23;
  const stretch=random?smooth((time-stretchAt)*1.5)*smooth((stretchAt+3-time)*1.4)*(1-seat)*(1-dance):0;
  const breath=Math.sin(time*1.72+.24*Math.sin(time*.4));
  const sway=Math.sin(phase+.13*Math.cos(phase*.5)),down=.5+.5*Math.cos(2*phase);
  const weight=dance*sway+.18*Math.sin(time*.88)*(1-seat);
  lag=damp(lag,weight,6,dt);
  const secondary=(o.aPhysics??true)?Math.min(.11,Math.max(-.11,(weight-lag)*.18)):0;
  springs.forEach(([bone,q],i)=>bone.quaternion.copy(q).multiply(delta.setFromEuler(euler.set(secondary/(1+i*.25),0,0))));
  if(time>blink){
   blinkEnd=time+.13;
   double=!double&&random&&Math.random()<.19;
   blink=time+(double?.28:random?2.3+Math.random()*4:4);
  }
  if(time>hold){
   expression=mode===5?7:mode===7?3:mode===9?4:musical&&(energy>.3||random&&Math.random()<.3)?1:0;
   hold=time+1.6+(random?Math.random()*2:0);
  }
  const face=!(o.aFace??true)?0:bedTime>1.15||nod>.67?31:(o.aBlink??true)&&time<blinkEnd?5:expression;
  for(const [values,id,key] of morphs)values[id]=damp(values[id],face===key||face===31&&key===5?1:0,key===5?38:7,dt);
  const rhythm=style===3?Math.tanh(2.4*Math.cos(phase*2)):Math.sin(phase-.42);
  const upright=1-sleep,rest=1-dance,twist=dance*.23*sway;
  const lean=rest*.018*breath-dance*.11*sway;
  pose("Waist",0,-twist*.42,-.038*weight);
  pose("Spine_1",-.19*seat+.14*sleep+.38*crouch+.1*nod+.11*brace+.05*dance*down,twist,lean-.29*elbow);
  pose("Spine_2",.025*breath,-twist*.4,lean*.4);
  pose("Head",.11*seat+.10*sleep+.23*nod-.2*crouch+.08*dance*down+.11*accent+.04*low,gaze+.12*dance*Math.sin(phase-.4),-.07*dance*sway+.035*breath+.33*sleep+.08*settle);
  for(const side of [1,-1]){
   const suffix=side===1?"_L":"_R";
   const lift=dance*(.5+.5*side*sway),bend=dance*(.19+.23*down+.08*accent);
   const reach=stretch*(side===1?1:.79)+dance*.048*(1+side*rhythm);
   pose("Wrist"+suffix,.14*high+.1*Math.sin(time+side),.25*lag,side*.16*accent);
   pose("Arm_1"+suffix,-.32*dance-.15*lift+.37*seat+.44*brace-.76*balance-(side===1?2.08*pillow:-.73*sleep)-.24*elbow,0,side*(2.33*reach+.41*(1-seat)+.02*dance+.14*lift+.13*seat+.19*brace+(side===1?.24:-.7)*sleep));
   pose("Arm_2"+suffix,-.43*dance-.10*mid-.11*side*dance*rhythm-.16*lift-(side===1?1.82*pillow:-.55*sleep),0,-side*.08*dance);
   pose("Leg_1"+suffix,-bend-.21*lift-1.42*seat-.47*crouch+(.84+.19*side)*tuck,0,side*(.11*dance+.14*seat-.15*sleep));
   pose("Leg_2"+suffix,2*bend+.29*lift+.13*seat+1.23*crouch+.52*(seat-extend)+(.64+.30*side)*tuck,0,0);
   pose("Ankle"+suffix,-.28*bend-.04*lift-.52*crouch+.16*extend,0,0);
  }
  pivot.rotation.set(0,0,0);
  pivot.position.set(0,0,0);pivot.scale.setScalar(scale);
  support(1,pillow);support(-1,ramp(bedTime,.98,2.1));
  pivot.rotation.set(0,(o.aYaw||0)*Math.PI/180-.47*seat+.83*sleep,-1.52*sleep-.04*settle,"ZXY");
  // Fit the horizontal sleeping pose inside narrow portrait layers.
  const fit=Math.min(1,camera.aspect*size.y/size.x);
  const lie=Math.min(1,camera.aspect);
  const seated=Math.min(fit,camera.aspect*1.35);
  const factor=fit*(1-seat)+seat*(seated+(lie-seated)*ramp(bedTime,1.02,2.15));
  pivot.scale.setScalar(scale*factor);
  pivot.position.set(.043*weight*factor,
    -1+factor*(1-.22*seat-.25*sleep+.065*elbow-.02*settle-.045*down*dance+.008*rest*breath),0);
  return face;
 };
}
