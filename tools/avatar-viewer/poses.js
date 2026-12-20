// 103 rest frames, then 19 phases for each increasing dance intensity.
// Interpolate local joint rotations BEFORE skinning so the wrists move in arcs.
export function bakePoses(T,pivot,meshes,animate,count,levels,put){
 const v=new T.Vector3();
 const hinges=prepareHinges(T,pivot,meshes);
 const rotation=new T.Quaternion();
 let t=0;
 function step(mode){
  animate(t,{style:{aState:mode,aRandom:false},playing:mode===5,bpm:120,bands:mode===5?[.85,.7,.5]:[]});
  t+=mode===5?1000/19:50;
 }
 function record(floor=0){
  pivot.updateMatrixWorld(true);
  const positions=new Float32Array(count*3);
  let index=0;
  for(const m of meshes){
   for(let j=0;j<m.geometry.attributes.position.count;j++){
    const hinge=hinges.get(m)?.[j];
    if(hinge){
     // Rotate about the joint, preserving radius instead of averaging
     // two transformed positions along a chord through the limb.
     const {joint,rest,offset,weight}=hinge;
     rotation.slerpQuaternions(rest,joint.quaternion,weight);
     v.copy(offset).multiply(joint.scale).applyQuaternion(rotation)
      .add(joint.position).applyMatrix4(joint.parent.matrixWorld);
    }else m.getVertexPosition(j,v).applyMatrix4(m.matrixWorld);
    positions[index++]=v.x;positions[index++]=v.y;positions[index++]=v.z;
   }
  }
  if(floor){
   let bottom=Infinity;
   for(let i=1;i<positions.length;i+=3)bottom=Math.min(bottom,positions[i]);
   for(let i=1;i<positions.length;i+=3)positions[i]-=(1+bottom)*floor;
  }
  put(positions);
 }
 step(1);record();
 const joints=[];
 pivot.traverse(node=>{if(node.isBone||node===pivot)joints.push(node)});
 const snapshot=()=>joints.map(j=>({q:j.quaternion.clone(),p:j.position.clone(),s:j.scale.clone()}));
 const standing=snapshot();
 for(let i=0;i<38;i++){step(2);record()}
 for(let i=0;i<64;i++){step(8);record()}
 for(let i=0;i<100;i++)step(5);
 const cycle=Array.from({length:19},()=>{step(5);return snapshot()});
 for(let level=1;level<=levels;level++){
  const amount=level/levels;
  for(const frame of cycle){
   for(let i=0;i<joints.length;i++){
    const bone=joints[i],a=standing[i],b=frame[i];
    bone.quaternion.slerpQuaternions(a.q,b.q,amount);
    bone.position.lerpVectors(a.p,b.p,amount);
    bone.scale.lerpVectors(a.s,b.s,amount);
   }
   record();
  }
 }
 return ()=>{
  // 16 samples into the floor pose, 40 unique samples per revolution.
  for(let i=1;i<=16;i++){
   const t=i/16,amount=t*t*(3-2*t);
   animate.flare(0,amount);record(amount);
  }
  for(let i=0;i<40;i++){animate.flare(i/40,1);record(1)}
 };
}
// Spread the bend across several rings at the elbows and knees. Hard weight
// changes across tiny edges fold the inside of a joint even at modest angles.
function prepareHinges(T,pivot,meshes){
 const hinges=new Map();
 pivot.updateMatrixWorld(true);
 for(const m of meshes){
  if(!m.isSkinnedMesh)continue;
  const limb=m.name==="bodyModelLegs"?"Leg":m.name==="bodyModelBody"?"Arm":null;
  if(!limb)continue;
  const {skinIndex:ids,skinWeight:weights}=m.geometry.attributes;
  const bones=m.skeleton.bones;
  const vertices=[];
  hinges.set(m,vertices);
  for(const suffix of ["_L","_R"]){
   const a=bones.findIndex(b=>b.name===limb+"_1"+suffix);
   const b=bones.findIndex(b=>b.name===limb+"_2"+suffix);
   if(a<0||b<0||bones[b].parent!==bones[a])continue;
   const inverse=bones[b].matrixWorld.clone().invert();
   const rest=bones[b].quaternion.clone();
   const joint=bones[b].getWorldPosition(new T.Vector3());
   const axis=bones[a].getWorldPosition(new T.Vector3()).sub(joint);
   const length=axis.length();
   if(length<1e-5)continue;
   axis.normalize();
   const v=new T.Vector3();
   for(let i=0;i<ids.count;i++){
    const first=ids.getX(i),second=ids.getY(i);
    if((first!==a&&first!==b)||weights.getZ(i)||weights.getW(i))continue;
    if(weights.getY(i)&&second!==a&&second!==b)continue;
    m.getVertexPosition(i,v).applyMatrix4(m.matrixWorld);
    const t=.5+(v.dot(axis)-joint.dot(axis))/(.84*length);
    if(t<=0||t>=1)continue;
    vertices[i]={joint:bones[b],rest,offset:v.clone().applyMatrix4(inverse),weight:1-t*t*(3-2*t)};
   }
  }
 }
 return hinges;
}
