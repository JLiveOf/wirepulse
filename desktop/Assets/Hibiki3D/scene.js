"use strict";
const canvas=document.querySelector("canvas");
async function start(){
  const gl=canvas.getContext("webgl",{alpha:false,antialias:true});
  if(!gl) throw Error("WebGL");
  const program=gl.createProgram();
  function shader(type,source){
    const s=gl.createShader(type);
    gl.shaderSource(s,source);
    gl.compileShader(s);
    if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));
    gl.attachShader(program,s);
  }
  shader(gl.VERTEX_SHADER,`
    attribute vec3 position;
    attribute vec2 uv;
    uniform vec4 body;
    uniform vec2 angleAspect;
    varying vec2 coord;
    varying float light;
    void main(){
      float c=cos(angleAspect.x),s=sin(angleAspect.x);
      vec3 p=mat3(c,0.,-s,0.,1.,0.,s,0.,c)*position;
      light=.22+.78*max(0.,dot(normalize(p),normalize(vec3(-1.,.55,.65))));
      vec3 v=p*body.w+body.xyz;
      gl_Position=vec4(v.x*angleAspect.y,v.y,-v.z*.5,1.);
      coord=uv;
    }`);
  shader(gl.FRAGMENT_SHADER,`
    precision mediump float;
    varying vec2 coord;
    varying float light;
    uniform sampler2D surface;
    void main(){gl_FragColor=vec4(texture2D(surface,coord).rgb*light,1.);}
  `);
  gl.linkProgram(program);
  if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  gl.enable(gl.DEPTH_TEST);
  const body=gl.getUniformLocation(program,"body"),angle=gl.getUniformLocation(program,"angleAspect");
  async function model([radius,xyz,uv,indices,png]){
    function upload(encoded,target){
      const bytes=Uint8Array.from(atob(encoded),ch=>ch.charCodeAt(0));
      const buffer=gl.createBuffer();
      gl.bindBuffer(target,buffer);
      gl.bufferData(target,bytes,gl.STATIC_DRAW);
      return buffer;
    }
    const vertices=upload(xyz,gl.ARRAY_BUFFER),coords=upload(uv,gl.ARRAY_BUFFER);
    const elements=upload(indices,gl.ELEMENT_ARRAY_BUFFER);
    const count=gl.getBufferParameter(gl.ELEMENT_ARRAY_BUFFER,gl.BUFFER_SIZE)/2;
    const image=new Image();
    image.src="data:image/png;base64,"+png;
    await image.decode();
    const texture=gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D,texture);
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);
    for(const axis of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,axis,gl.CLAMP_TO_EDGE);
    function attribute(name,buffer,size){
      const id=gl.getAttribLocation(program,name);
      gl.enableVertexAttribArray(id);
      gl.bindBuffer(gl.ARRAY_BUFFER,buffer);
      gl.vertexAttribPointer(id,size,gl.FLOAT,false,0,0);
    }
    return (x,y,z,r,yaw)=>{
      attribute("position",vertices,3);
      attribute("uv",coords,2);
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,elements);
      gl.bindTexture(gl.TEXTURE_2D,texture);
      gl.uniform4f(body,x,y,z,r/radius);
      gl.uniform2f(angle,yaw,canvas.height/canvas.width);
      gl.drawElements(gl.TRIANGLES,count,gl.UNSIGNED_SHORT,0);
    };
  }
  const [earth,moon]=await Promise.all([model(earthData),model(moonData)]);
  function resize(){
    canvas.width=Math.max(1,Math.round(innerWidth*devicePixelRatio));
    canvas.height=Math.max(1,Math.round(innerHeight*devicePixelRatio));
    gl.viewport(0,0,canvas.width,canvas.height);
  }
  resize();
  addEventListener("resize",resize);
  function frame(ms){
    if(window.wirePaused){requestAnimationFrame(frame);return;}
    const t=ms*.001,k=Math.min(1,canvas.width/canvas.height),a=t*.09;
    gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);
    earth(0,0,0,.58*k,t*.044);
    moon(.83*k*Math.cos(a),.24*k*Math.sin(a),.79*k*Math.sin(a),.158*k,a);
    window.wirePresent?.(gl);
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
}
start().catch(error=>{document.body.textContent="Gaia ? "+error.message;});
