import {bakePoses} from "./poses.js";
import {choreography} from "./motion.js";
import * as T from "three";
import {GLTFLoader} from "three/addons/loaders/GLTFLoader.js";
import {FFL,CharModel,FFLCharModelDescDefault,makeExpressionFlag} from "ffl-local";
import Material from "ffl-material";
window.showBody=async (encoded,character)=>{
 const resources=encoded;
 if(character)encoded=window.privateRig;
 const bytes=Uint8Array.from(atob(encoded),c=>c.charCodeAt(0));
 const {scene:model}=await new GLTFLoader().parseAsync(bytes.buffer,"");
 const renderer=new T.WebGLRenderer({alpha:true,antialias:true});

 let face;
 if(character){
  const decode=s=>Uint8Array.from(atob(s),c=>c.charCodeAt(0));
  const ffl=await FFL.initWithResource(decode(resources),window.ModuleFFL);
  face=new CharModel(ffl,decode(character),{...FFLCharModelDescDefault,allExpressionFlag:makeExpressionFlag([0,1,3,4,5,7,31])},Material);
  face.initTextures(renderer,Material);
  const base=face.getBodyScale(64,111),body=face.getBodyScale();
  const sx=body.x/base.x,sy=body.y/base.y;
  model.scale.set(sx,sy,sx);
  const neck=model.getObjectByName("Head");
  const head=face.meshes;
  head.rotation.z=-Math.PI/2;
  head.scale.set(.014/sy,.014/sx,.014/sx);
  neck.add(head);
  const color=face.favoriteColor;
  model.getObjectByName("bodyModelBody").material.color.setRGB(color.r,color.g,color.b,T.SRGBColorSpace);
  model.updateMatrixWorld(true);
 }
 const scene=new T.Scene(),camera=new T.PerspectiveCamera(28,1,.01,100);
 const box=new T.Box3().setFromObject(model,true),size=box.getSize(new T.Vector3());
 const pivot=new T.Group();
 model.position.sub(box.getCenter(new T.Vector3()));
 pivot.add(model);pivot.scale.setScalar(2/size.y);
 // Bake model-space vertex clips once. No rendered frames are exported.
 camera.aspect=1;
 const animate=choreography(T,model,pivot,camera,size);
 const meshes=[];
 model.traverse(n=>{if(n.isMesh&&n.visible)meshes.push(n)});
 meshes.sort((a,b)=>a.renderOrder-b.renderOrder);
 let count=0;
 const parts=[];
 const put=a=>parts.push(new Uint8Array(a.buffer,a.byteOffset,a.byteLength));
 const header=(...v)=>put(new Uint32Array(v));
 const metadata=new Uint32Array([0x33425057,meshes.length,0]);
 put(metadata);
 // FFL uses the face color directly in the linear render target. Avoid
 // applying an extra sRGB conversion to the nose and forehead.
 const skinRGB=face?.facelineColor.getHex(T.LinearSRGBColorSpace);
 const skinMeshes=[];
 for(const m of meshes){
  const g=m.geometry,mat=m.material,n=g.attributes.position.count;
  count+=n;
  if(count>24000||Array.isArray(mat))throw Error("Unsupported mesh");
  const ix=g.index?new Uint32Array(g.index.array):Uint32Array.from({length:n},(_,i)=>i);
  const target=mat.modulateType===0?face?._facelineTarget:mat.modulateType===6?face?._maskTargets[0]:null;
  const textures=target?(mat.modulateType===6?[target,face._maskTargets[31],face._maskTargets[5]]:[target]):[];
  const pixels=[];
  let w=0,h=0;
  if(mat.modulateType===7 && mat.map?.image?.data){
   // FFL nose outline is a single-channel coverage mask.
   const image=mat.map.image;
   w=image.width;h=image.height;
   if(image.data.length!==w*h)throw Error("Unsupported nose mask");
   const rgba=new Uint8Array(w*h*4);
   for(let j=0;j<w*h;j++)rgba[4*j+3]=image.data[j];
   pixels.push(rgba);
  }else if(textures.length){
   w=target.width;h=target.height;
   for(const t of textures){
    const rgba=new Uint8Array(w*h*4);
    renderer.readRenderTargetPixels(t,0,0,w,h,rgba);
    pixels.push(rgba);
   }
  }else if(mat.map?.image && !mat.map.isRenderTargetTexture){
   const image=mat.map.image,canvas=document.createElement("canvas");
   w=canvas.width=Math.min(1024,image.width);h=canvas.height=Math.min(1024,image.height);
   const ctx=canvas.getContext("2d");ctx.drawImage(image,0,0,w,h);
   pixels.push(ctx.getImageData(0,0,w,h).data);
  }
  const skin=!!face && [0,2,3].includes(mat.modulateType);
  skinMeshes.push(Number(skin));
  const rgb=skin?skinRGB:mat.modulateType===4?0x191819:mat.color?.getHex()??0xffffff;
  header(n,ix.length,rgb,w,h,pixels.length);
  put(ix);
  const uv=new Float32Array(2*n);
  if(g.attributes.uv)for(let i=0;i<n;i++){uv[i*2]=g.attributes.uv.getX(i);uv[i*2+1]=g.attributes.uv.getY(i)}
  put(uv);pixels.forEach(put);
 }
 // Keep the transfer within the importer's existing memory budget.
 const available=48000000-4-meshes.length-parts.reduce((sum,p)=>sum+p.length,0);
 const capacity=Math.floor((available-4)/(count*12));
 const flare=capacity>=103+98*3+66 && model.getObjectByName("Arm_1_L") && model.getObjectByName("Leg_1_R");
 const levels=Math.min(8,Math.floor((capacity-103-(flare?66:0))/(flare?98:19)));
 if(levels<1)throw Error("Avatar too large");
 if(flare)metadata[0]=0x34425057; // WPB4 uses 60 poses for the first loop.
 metadata[2]=103+(flare?60:19)*levels;
 const seated=flare && capacity>=103+levels*98+66+364;
 const bakeFlare=bakePoses(T,pivot,meshes,animate,count,levels,put,flare?60:19,seated);
 // Optional SKIN trailer keeps the vertex clip readable by older builds.
 if(face||flare){
  header(0x4e494b53);
  put(Uint8Array.from(skinMeshes));
 }
 if(flare){header(0x31434e44);bakeFlare()}
 const blob=new Blob(parts);
 renderer.dispose();
 if(blob.size>48000000)throw Error("Avatar too large");
 return await new Promise((resolve,reject)=>{
  const reader=new FileReader();
  reader.onload=()=>resolve(reader.result.split(",")[1]);
  reader.onerror=reject;reader.readAsDataURL(blob);
 });
};
