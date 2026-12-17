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
 document.body.appendChild(renderer.domElement);
 let face;
 if(character){
  const decode=s=>Uint8Array.from(atob(s),c=>c.charCodeAt(0));
  const ffl=await FFL.initWithResource(decode(resources),window.ModuleFFL);
  face=new CharModel(ffl,decode(character),{...FFLCharModelDescDefault,allExpressionFlag:makeExpressionFlag([0,5,31])},Material);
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
 const key=new T.DirectionalLight(0xffffff,2.1);
 key.position.set(3,5,6);
 scene.add(pivot,key,new T.HemisphereLight(0xffffff,0xddddff,1.9));
 function resize(){
  camera.aspect=innerWidth/Math.max(1,innerHeight);
  camera.position.z=4.8;
  camera.updateProjectionMatrix();
  renderer.setSize(innerWidth,innerHeight);
 }
 resize();addEventListener("resize",resize);
 const animate=choreography(T,model,pivot,camera,size);
 function frame(t){
  if(!window.wirePaused){
   const sleeping=animate(t,window.wirepulseAudio);
   if(face&&face.expression!==(sleeping?31:0))face.setExpression(sleeping?31:0);
   renderer.render(scene,camera);
   window.wirePresent?.(renderer.getContext());
  }
  requestAnimationFrame(frame);
 }
 frame(0);
 return size.toArray();
};
