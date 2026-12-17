// Deltas in the rest pose's world axes, converted once into each joint's local frame.
export function choreography(T,model,pivot,camera,size){
 const joints=new Map();
 model.updateWorldMatrix(true,true);
 for(const name of ["Head","Spine_1","Spine_2","Arm_1_L","Arm_2_L","Arm_1_R","Arm_2_R","Leg_1_L","Leg_2_L","Leg_1_R","Leg_2_R","Ankle_L","Ankle_R"]){
  const bone=model.getObjectByName(name);
  if(!bone)continue;
  const world=bone.getWorldQuaternion(new T.Quaternion());
  joints.set(name,{bone,rest:bone.quaternion.clone(),world,inverse:world.clone().invert()});
 }
 const delta=new T.Quaternion(),euler=new T.Euler();
 function pose(name,x,y,z){
  const joint=joints.get(name);
  if(!joint)return;
  delta.setFromEuler(euler.set(x,y,z));
  joint.bone.quaternion.copy(joint.rest).multiply(joint.inverse).multiply(delta).multiply(joint.world);
 }
 const smooth=x=>{x=Math.max(0,Math.min(1,x));return x*x*(3-2*x)};
 const damp=(a,b,k,dt)=>a+(b-a)*(1-Math.exp(-k*dt));
 const scale=2/size.y;
 let last=0,time=0,silence=0,phase=0,tempo=110,dance=0,seat=0,sleep=0,accent=0;
 let lastAudio=null,age=1;
 return (t,audio)=>{
  const dt=Math.max(0,Math.min(.08,(t-last)/1000));
  last=t;time+=dt;
  if(audio!==lastAudio){age=0;lastAudio=audio;}else age+=dt;
  const active=age<.8&&audio?.playing&&audio.bands?.some(v=>v>.012);
  silence=active?0:silence+dt;
  if(active&&audio.bpm>=45&&audio.bpm<=240)tempo=damp(tempo,audio.bpm,4,dt);
  phase=(phase+Math.PI*dt*tempo/60)%(8*Math.PI);
  accent=damp(accent,active?Math.min(1,Math.max(0,audio.beat||0)):0,12,dt);
  // Reverse in stages so a resumed song first wakes the avatar, then lifts it.
  sleep=damp(sleep,smooth((silence-22)/2),active?7:4,dt);
  seat=damp(seat,Math.max(sleep,smooth((silence-7)/1.2)),5,dt);
  dance=damp(dance,(active||silence<.65&&dance>.5)?1-seat:0,5,dt);
  const sway=Math.sin(phase),down=.5+.5*Math.cos(2*phase),breath=Math.sin(time*2.15);
  const upright=1-sleep,rest=1-dance,twist=dance*.23*sway;
  const lean=rest*.018*breath-dance*.11*sway;
  pose("Spine_1",-.19*seat+.14*sleep+.05*dance*down,twist,lean);
  pose("Spine_2",.025*breath,-twist*.4,lean*.4);
  pose("Head",.11*seat+.10*sleep+.08*dance*down,.12*dance*Math.sin(phase-.4),-.07*dance*sway+.035*breath+.45*sleep);
  for(const side of [1,-1]){
   const suffix=side===1?"_L":"_R";
   const lift=dance*(.5+.5*side*sway),bend=dance*(.19+.23*down+.08*accent);
   pose("Arm_1"+suffix,-.58*dance-.26*lift+.37*seat-(side===1?1.9:-.73)*sleep,0,side*(.35*dance+.32*lift+.13*seat+(side===1?.24:-.7)*sleep));
   pose("Arm_2"+suffix,-.87*dance-.36*lift-(side===1?1.68:-.55)*sleep,0,-side*.18*dance);
   pose("Leg_1"+suffix,-bend-.21*lift-1.42*seat+(.89+.16*side)*sleep,0,side*(.11*dance+.14*seat-.15*sleep));
   pose("Leg_2"+suffix,2*bend+.29*lift+.13*seat-.2*sleep+(.72-.22*side)*sleep,0,0);
   pose("Ankle"+suffix,-bend-.18*lift,0,0);
  }
  pivot.rotation.set(0,-.47*seat+.83*sleep,-1.52*sleep,"ZXY");
  // Fit the horizontal sleeping pose inside narrow portrait layers.
  const fit=Math.min(1,camera.aspect*size.y/size.x);
  const lie=Math.min(1,camera.aspect);
  const factor=fit*(1-seat)+seat*(upright*Math.min(fit,camera.aspect*1.35)+sleep*lie);
  pivot.scale.setScalar(scale*factor);
  pivot.position.set(.056*dance*sway*factor,
    -1+factor*(1-.46*seat-.035*sleep-.045*down*dance+.008*rest*breath),0);
  return sleep>.56;
 };
}
