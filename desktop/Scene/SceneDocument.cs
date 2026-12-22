using Avalonia;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace WirePulse;

public sealed class SceneItem {
 public string Id{get;set;}=Guid.NewGuid().ToString("N");public string Kind{get;set;}="orb";public string Name{get;set;}="Orbe";
 public double X{get;set;}=.35;public double Y{get;set;}=.3;public double Width{get;set;}=.3;public double Height{get;set;}=.4;
 public string BackgroundMode { get; set; } = "stars";
 internal static readonly string[] Materials=["stars","neko","mesh","aurora"];
 internal static readonly string[] DialKeys=["bgbpm","bgreact","bgcollision","bgopacity","bgsize","bgspin","bgwave","bgcurtain","bgdensity","bgspacing","bgline","bgspeed","bgdirection","bgboost"];
 internal static readonly HashSet<string> StoredKeys=Materials.Append("particles").SelectMany(m=>DialKeys.Append("saved").Select(k=>m+"."+k)).ToHashSet();
 internal static readonly HashSet<string> PaletteKeys =
     new[]{"stars","mesh","neko","aurora"}.SelectMany(mode=>new[]{mode+".bgbase",mode+".bgcolor"}).ToHashSet();
 public void SelectBackground(string mode)
 {
     if(mode==BackgroundMode)return;
     bool first=mode=="aurora"&&!Style.ContainsKey("aurora.saved")&&!Style.ContainsKey("aurora.bgcolor")&&!Gradients.ContainsKey("aurora.bgcolor");
     // Keep the active palette in the original fields for Kaito layouts.
     if(BackgroundMode is "stars" or "mesh" or "neko" or "aurora"){
         foreach(var key in new[]{"bgbase","bgcolor"}){
             var slot=BackgroundMode+"."+key;
             Style.Remove(slot);
             if(Style.Remove(key,out var value))Style[slot]=value;
         }
         foreach(var key in new[]{"bgbase","bgcolor"}){
             Gradients.Remove(BackgroundMode+"."+key);
             if(Gradients.Remove(key,out var gradient))Gradients[BackgroundMode+"."+key]=gradient;
         }
     }
     if(mode is "stars" or "mesh" or "neko" or "aurora"){
         foreach(var key in new[]{"bgbase","bgcolor"}){
             if(Style.Remove(mode+"."+key,out var value) && value is JsonValue scalar &&
                scalar.TryGetValue<string>(out var hex) && Avalonia.Media.Color.TryParse(hex,out _))Style[key]=hex;
         }
         if(mode=="neko")Style.TryAdd("bgbase","#005DFF");
         foreach(var key in new[]{"bgbase","bgcolor"})
             if(Gradients.Remove(mode+"."+key,out var saved))Gradients[key]=saved;
     }
     // Legacy Aurora layouts kept the previous particle values under particles.*.
     if(Materials.Contains(BackgroundMode)){
         Style[BackgroundMode+".saved"]=true;
         foreach(var k in DialKeys){
             var slot=BackgroundMode+"."+k;
             Style.Remove(slot);
             if(Style.Remove(k,out var v))Style[slot]=v;
         }
     }
     BackgroundMode=mode;
     if(Materials.Contains(mode)){
         foreach(var k in DialKeys){
             Style.Remove(k);
             Style.Remove(mode+"."+k,out var savedValue);
             JsonNode? legacy=null;
             if(mode!="aurora")Style.Remove("particles."+k,out legacy);
             Style[k]=savedValue ?? legacy ?? Settings.ControlSpecs.First(s=>s.Key==k).Value?.DeepClone();
         }
     }
     if(!first)return;
     AuroraDials();
     Style["bgreact"]=true;
     Style["bgcolor"]="#FFFFFF";
     Gradients["bgcolor"]=new(true,"#007AFF",171){
         Animated=true,LinearMotion=true,Speed=1,
         Stops=[new(0,"#FFFFFF"),new(71d/72,"#00F8FF")]
     };
 }
 void AuroraDials(){
     Style["bgopacity"]=.5;Style["bgwave"]=1.35;Style["bgcurtain"]=.35;
     Style["bgspeed"]=28d;Style["bgboost"]=8d;
 }
 public string SpectrumMode { get; set; } = "original";
 public string OrbMode { get; set; } = "original";
 public string AudioChannel { get; set; } = "both";
 public bool SoundBasedPulse { get; set; }
 [System.Text.Json.Serialization.JsonIgnore]
 public bool SupportsPulse => Kind is "orb" or "background" or "stars" or "mesh" or "widget";
 public bool MediaPulse { get; set; }
 public double MediaPulseIntensity { get; set; } = 45;
 public double MediaDim { get; set; }
 public double CoverBrightness { get; set; } = 80;
 public double GradientSpeed { get; set; } = 1;

 internal void RestoreDials(IEnumerable<ControlSpec> sliders)
 {
  var defaults = new SceneItem();
  foreach (var slider in sliders) Style[slider.Key] = slider.Value?.DeepClone();
  Opacity = defaults.Opacity;
  Rotation = defaults.Rotation;
  TextSize = defaults.TextSize;
  TextSpeed = defaults.TextSpeed;
  TextDistance = defaults.TextDistance;
  MediaDim = defaults.MediaDim;
  MediaPulseIntensity = defaults.MediaPulseIntensity;
  CoverBrightness = defaults.CoverBrightness;
  GradientSpeed = defaults.GradientSpeed;
  Gradients = Gradients.ToDictionary(pair => pair.Key, pair => pair.Key.Contains('.') ? pair.Value : pair.Value with { Angle = BackgroundMode=="aurora" && pair.Key=="bgcolor"?171:0, Speed = 1 });
  if(IsBackground && BackgroundMode=="aurora")AuroraDials();
 }
 public bool ShowsStyle(string key) => Kind switch
 {
     "background" when BackgroundMode=="gaia"=>key.StartsWith("g"),
     "background" when BackgroundMode is "cover" or "custom" or "media" or "desktop" => false,
     "background" when key=="bgcollision" => BackgroundMode=="neko",
     "background" when key is "bgwave" or "bgcurtain" => BackgroundMode=="aurora",
     "background" when BackgroundMode=="aurora" => key is not ("bgdensity" or "bgspacing" or "bgsize" or "bgspin" or "bgdirection" or "bgline"),
     "background" when BackgroundMode == "mesh" && key is "bgsize" or "bgspin" => false,
     "background" when BackgroundMode == "mesh" => key != "bgdensity",
     "background" or "stars" => key != "bgspacing",
     "mesh" => key != "bgdensity",
     "spectrum" when SpectrumMode == "minimal" => key != "segmented",
     "orb" when OrbMode == "image" => key is "pulse" or "rotation",
     _ => true
 };
 public bool HideMissingLyrics { get; set; }
 [System.Text.Json.Serialization.JsonIgnore]
 public bool IsBackground => Kind == "background";
 public bool FlipX { get; set; }
 public bool FlipY { get; set; }
 public double Rotation{get;set;}
 public bool Visible{get;set;}=true;public bool Locked{get;set;}public bool KeepAspect{get;set;}=true;public double Opacity{get;set;}=1;
 public string Asset{get;set;}="";public string Text{get;set;}="Tu texto";public string Font{get;set;}="System";public string Color{get;set;}="#ffffff";
 public Dictionary<string,GradientSpec> Gradients{get;set;}=[];
 public double TextSize{get;set;}=0;public bool TextBold{get;set;}public bool TextItalic{get;set;}public string TextAlign{get;set;}="center";public string TextAnimation{get;set;}="none";public double TextSpeed{get;set;}=1;public double TextDistance{get;set;}=12;
 public Dictionary<string,JsonNode?> Style{get;set;}=[];
 public Rect Bounds(Size viewport)=>IsBackground ? new Rect(viewport) : new(X*viewport.Width,Y*viewport.Height,Width*viewport.Width,Height*viewport.Height);
 public void SetBounds(Rect rect,Size viewport){if(IsBackground){X=Y=0;Width=Height=1;return;}X=rect.X/viewport.Width;Y=rect.Y/viewport.Height;Width=rect.Width/viewport.Width;Height=rect.Height/viewport.Height;}
 public SceneItem Clone()=>JsonSerializer.Deserialize<SceneItem>(JsonSerializer.Serialize(this))!;
}
public sealed class SceneDocument {
 public int Version{get;set;}=1;public List<SceneItem> Items{get;set;}=[];
 public static SceneDocument StartingLayout(bool clean){
  var layout=CreateDefault();
  if(clean)layout.Items.RemoveAll(item=>item.Kind is not ("background" or "spectrum"));
  return layout;
 }
 public static SceneDocument CreateDefault(){
  using var data=typeof(SceneDocument).Assembly.GetManifestResourceStream("WirePulse.Assets.default-scene.json")
   ?? throw new InvalidOperationException("Missing default scene.");
  var scene=JsonSerializer.Deserialize<SceneDocument>(data,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
  scene.Sanitize();
  return scene;
 }
 public SceneDocument Clone()=>JsonSerializer.Deserialize<SceneDocument>(JsonSerializer.Serialize(this))!;
 public void Sanitize(){Items=Items.Where(x=>SceneKinds.Contains(x.Kind)).Take(256).ToList();var ids=new HashSet<string>();foreach(var x in Items){
 if(x.Kind is "stars" or "mesh" && Math.Abs(x.X)<.001 && Math.Abs(x.Y)<.001 &&
    Math.Abs(x.Width-1)<.001 && Math.Abs(x.Height-1)<.001 && Math.Abs(x.Rotation)<.001){
     x.BackgroundMode=x.Kind;x.Kind="background";x.Name=L10n.Text("Fondo");
 }
 x.GradientSpeed=Finite(x.GradientSpeed,.1,3,1);
 x.CoverBrightness=Finite(x.CoverBrightness,0,100,80);
 if(x.IsBackground){x.X=x.Y=x.Rotation=0;x.Width=x.Height=1;x.MediaDim=Finite(x.MediaDim,0,100,0);x.MediaPulseIntensity=Finite(x.MediaPulseIntensity,0,100,45);}
 if(x.BackgroundMode is not ("stars" or "mesh" or "neko" or "aurora" or "gaia" or "cover" or "custom" or "media" or "desktop"))x.BackgroundMode="stars";
 if(x.SpectrumMode is not ("original" or "minimal"))x.SpectrumMode="original";
 if(x.OrbMode is not ("original" or "image"))x.OrbMode="original";
 if(x.AudioChannel is not ("both" or "left" or "right"))x.AudioChannel="both";
 if(string.IsNullOrEmpty(x.Id)||!ids.Add(x.Id)){x.Id=Guid.NewGuid().ToString("N");ids.Add(x.Id);}x.X=Finite(x.X,-4,4,.35);x.Y=Finite(x.Y,-4,4,.3);x.Width=Finite(x.Width,.005,5,.3);x.Height=Finite(x.Height,.005,5,.3);x.Opacity=Finite(x.Opacity,0,1,1);x.Rotation=Finite(x.Rotation,-360000,360000,0)%360;x.Gradients=(x.Gradients??[]).Take(32).ToDictionary(p=>p.Key,p=>p.Value?.Clean()??new());x.TextSize=Finite(x.TextSize,0,512,0);x.TextSpeed=Finite(x.TextSpeed,.1,5,1);x.TextDistance=Finite(x.TextDistance,0,200,12);if(!TextMotion.Modes.Contains(x.TextAnimation))x.TextAnimation="none";if(x.TextAlign is not("left" or "center" or "right"))x.TextAlign="center";if(!Avalonia.Media.Color.TryParse(x.Color,out _))x.Color="#ffffff";}
 var background=Items.LastOrDefault(x=>x.IsBackground&&x.Visible&&x.Opacity>0)
     ?? Items.LastOrDefault(x=>x.IsBackground);
 Items.RemoveAll(x=>x.IsBackground&&x!=background);
 Items=Items.OrderBy(x=>!x.IsBackground).ToList();}
 static double Finite(double n,double lo,double hi,double fallback)=>double.IsFinite(n)?Math.Clamp(n,lo,hi):fallback;
 public static readonly string[] SceneKinds=["orb","spectrum","card","clock","background","lyrics","stars","mesh","image","text","avatar","widget"];
 public static readonly Dictionary<string,string> Names=new(){["orb"]="Orbe",["spectrum"]="Espectro",["card"]="Tarjeta musical",["clock"]="Reloj",["background"]="Fondo",["lyrics"]="Letras",["image"]="Imagen / GIF",["text"]="Texto",["avatar"]="Avatar 3D",["widget"]="Widget HTML"};
 public static SceneItem New(string kind,Size size,Settings settings){double height=kind switch{"orb"=>size.Height*.32,"spectrum"=>size.Height*.6,"card"=>size.Height*.18,"clock" or "text"=>size.Height*.08,_=>size.Height*.35};double width=kind switch{"orb"=>height,"spectrum"=>size.Width*.15,"card"=>size.Width*.4,"clock" or "text"=>size.Width*.3,_=>size.Width*.35};var item=new SceneItem{Kind=kind,Name=L10n.Text(Names.GetValueOrDefault(kind,kind=="mesh"?"Malla animada":"Estrellas")),Text=L10n.Text("Tu texto"),Gradients=settings.Gradients.ToDictionary(p=>p.Key,p=>p.Value with{}),Font=settings.ClockFont,Color=settings.Text(kind=="clock"?"clockcolor":"wirecolor"),Style=settings.Values.ToDictionary(x=>x.Key,x=>x.Value?.DeepClone())};item.SetBounds(new Rect((size.Width-width)/2,(size.Height-height)/2,width,height),size);return item;}
 internal void MigrateLegacyBackdrop(Settings settings,bool clearLegacy=true){
  string path=settings.Text("backgroundimage");
  if(string.IsNullOrWhiteSpace(path))return;
  if(!Items.Any(i=>i.IsBackground&&i.BackgroundMode=="media")){
   Items.RemoveAll(i=>i.IsBackground);
   Items.Insert(0,new SceneItem{Kind="background",Name=L10n.Text("Foto/Video"),BackgroundMode="media",Asset=path,MediaDim=settings.N("dim"),X=0,Y=0,Width=1,Height=1});
  }
  if(clearLegacy)settings.Values["backgroundimage"]=JsonValue.Create("");
 }
 public static SceneDocument Migrate(Settings s,Size size){var scene=new SceneDocument();void Add(string kind,Rect rect,bool visible){var item=New(kind,size,s);item.SetBounds(rect,size);item.Visible=visible;scene.Items.Add(item);}
  double w=size.Width,h=size.Height,r=h*s.N("radius")/100,scale=s.N("cardscale"),cw=Math.Min(850,Math.Max(260,w*.44))*scale,ch=Math.Max(130,h*.21)*scale;
  Add("background",new Rect(0,0,w,h),s.On("bgshow")); scene.Items[0].BackgroundMode=s.BackgroundStyle switch{"Malla"=>"mesh","Neko Rain"=>"neko","Aurora"=>"aurora",_=>"stars"};
  Add("orb",new Rect(w*s.N("sphereX")/100-r,h*s.N("sphereY")/100-r,r*2,r*2),s.On("sphere"));
  Add("spectrum",new Rect(w*s.N("spectrumX")/100,h*s.N("spectrumY")/100,w*s.N("spectrumWidth")/100,h*s.N("spectrumHeight")/100),s.On("spectrum"));
  Add("card",new Rect(s.TopCentered?(w-cw)/2:w*s.N("cardX")/100,s.TopCentered?h*s.TopMargin/100:h-h*s.N("cardY")/100-ch,cw,ch),s.On("card"));
  double cs=s.N("clocksize");Add("clock",new Rect(Math.Clamp(w*s.N("clockX")/100-cs*1.8,0,Math.Max(0,w-cs*3.6)),Math.Clamp(h*s.N("clockY")/100-cs*.7,0,Math.Max(0,h-cs*1.4)),cs*3.6,cs*1.4),s.On("clockshow"));scene.MigrateLegacyBackdrop(s,false);return scene;
 }
}
public readonly record struct SnapResult(Rect Rect,double? Vertical,double? Horizontal);
public static class SceneGeometry {
 public static SnapResult Move(Rect original,Vector delta,Size viewport,IEnumerable<Rect> others,bool snap,Rect? movementArea=null,Rect? workArea=null){var rect=original.Translate(delta);double? vx=null,hy=null;
  if(snap){var xs=new List<double>{0,viewport.Width/2,viewport.Width};var ys=new List<double>{0,viewport.Height/2,viewport.Height};
   if(workArea is {} work){xs.AddRange([work.Left,work.Right]);ys.AddRange([work.Top,work.Bottom]);}
   foreach(var box in others){xs.AddRange([box.Left,box.Center.X,box.Right]);ys.AddRange([box.Top,box.Center.Y,box.Bottom]);}var sx=Nearest([rect.Left,rect.Center.X,rect.Right],xs);var sy=Nearest([rect.Top,rect.Center.Y,rect.Bottom],ys);rect=rect.Translate(new Vector(sx.Offset,sy.Offset));vx=sx.Guide;hy=sy.Guide;}
  if(movementArea is {} area){
   double keepX=Math.Min(12,Math.Min(rect.Width,area.Width)/2),keepY=Math.Min(12,Math.Min(rect.Height,area.Height)/2);
   var boundedX=Math.Clamp(rect.X,area.Left+keepX-rect.Width,area.Right-keepX);
   var boundedY=Math.Clamp(rect.Y,area.Top+keepY-rect.Height,area.Bottom-keepY);
   return new(new Rect(boundedX,boundedY,rect.Width,rect.Height),boundedX==rect.X?vx:null,boundedY==rect.Y?hy:null);
  }
  double x=Math.Clamp(rect.X,Math.Min(0,24-rect.Width),Math.Max(0,viewport.Width-24)),y=Math.Clamp(rect.Y,Math.Min(0,24-rect.Height),Math.Max(0,viewport.Height-24));return new(new Rect(x,y,rect.Width,rect.Height),vx,hy);
 }
 static (double Offset,double? Guide) Nearest(double[] edges,List<double> targets){double best=8,offset=0;double? guide=null;foreach(double target in targets)foreach(double edge in edges){double distance=Math.Abs(target-edge);if(distance<best){best=distance;offset=target-edge;guide=target;}}return(offset,guide);}
 public static Rect Resize(Rect original,Vector delta,int handle,bool aspect){double left=original.Left,top=original.Top,right=original.Right,bottom=original.Bottom;if(handle is 0 or 6 or 7)left+=delta.X;if(handle is 2 or 3 or 4)right+=delta.X;if(handle is 0 or 1 or 2)top+=delta.Y;if(handle is 4 or 5 or 6)bottom+=delta.Y;double w=Math.Max(16,right-left),h=Math.Max(16,bottom-top);if(aspect){double ratio=original.Width/original.Height;if(Math.Abs(delta.X/original.Width)>Math.Abs(delta.Y/original.Height))h=w/ratio;else w=h*ratio;if(handle is 0 or 6 or 7)left=original.Right-w;if(handle is 0 or 1 or 2)top=original.Bottom-h;}return new Rect(left,top,w,h);}
 public static Point Rotate(Point p,Point center,double degrees){double a=degrees*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a),x=p.X-center.X,y=p.Y-center.Y;return new(center.X+x*c-y*s,center.Y+x*s+y*c);}
 public static Rect WorldBounds(Rect r,double angle){var points=Handles(r).Select(p=>Rotate(p,r.Center,angle)).ToArray();return new Rect(new Point(points.Min(p=>p.X),points.Min(p=>p.Y)),new Point(points.Max(p=>p.X),points.Max(p=>p.Y)));}
 public static bool Contains(Rect r,double angle,Point p)=>r.Contains(Rotate(p,r.Center,-angle));
 public static Rect ResizeRotated(Rect r,Vector delta,int handle,bool aspect,double angle){var origin=Rotate(new Point(delta.X,delta.Y),default,-angle);var resized=Resize(r,new Vector(origin.X,origin.Y),handle,aspect);var anchor=Rotate(Handles(r)[(handle+4)%8],r.Center,angle);var other=Rotate(Handles(resized)[(handle+4)%8],resized.Center,angle);return resized.Translate(anchor-other);}
 public static Point[] Handles(Rect r)=>[r.TopLeft,new(r.Center.X,r.Top),r.TopRight,new(r.Right,r.Center.Y),r.BottomRight,new(r.Center.X,r.Bottom),r.BottomLeft,new(r.Left,r.Center.Y)];
}

internal static class LocalAvatar {
 static readonly string Root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".wirepulse-avatar");
 public static readonly string Page=System.IO.Path.Combine(Root,
   System.IO.File.Exists(System.IO.Path.Combine(Root,"import16.html")) &&
   System.IO.File.Exists(System.IO.Path.Combine(Root,"import16.js")) ? "import16.html" :
   System.IO.File.Exists(System.IO.Path.Combine(Root,"import15.html")) &&
   System.IO.File.Exists(System.IO.Path.Combine(Root,"import15.js")) ? "import15.html" : "import14.html");
 static string Model=>System.IO.File.ReadAllText(System.IO.Path.Combine(Root,"body.path")).Trim();
 static readonly string Disabled=System.IO.Path.Combine(Root,"disabled");
 public static int Revision{get;private set;}
 public static bool Enabled=>!System.IO.File.Exists(Disabled);
 public static void Enable(bool value){
  System.IO.Directory.CreateDirectory(Root);
  if(value)System.IO.File.Delete(Disabled);else System.IO.File.WriteAllText(Disabled,"");
  Revision++;
 }
 public static string Status(string key){
  var reference=System.IO.Path.Combine(Root,key+".path");
  if(!System.IO.File.Exists(reference))return "";
  try{
   var path=InputPath(key);
   if(!System.IO.File.Exists(path))return "Archivo no disponible";
   if(Validate(path)!=key)return "Archivo no válido";
   return key switch{
    "resource"=>"Datos añadidos y verificados",
    "character"=>"Personaje añadido y verificado",
    _=>"Modelo añadido y verificado"
   };
  }catch(InvalidDataException){return "Archivo no válido";}
   catch(IOException){return "Archivo no disponible";}
   catch(UnauthorizedAccessException){return "Archivo no disponible";}
 }
 public static void Clear(string ext){
  var key=ext switch{".glb"=>"body",".dat"=>"resource",".ffsd"=>"character",_=>throw new ArgumentException(nameof(ext))};
  // Remove only the local path reference, never its target.
  System.IO.File.Delete(System.IO.Path.Combine(Root,key+".path"));
  if(key=="body")System.IO.File.Delete(System.IO.Path.Combine(Root,"source12"));
  Revision++;
 }
 internal static string CharacterFile(){
  var path=InputPath("character");CheckCharacter(path);return path;
 }
 internal static void CheckCharacter(string path){
  if(Validate(path)!="character")throw new InvalidDataException("Personaje Mii no válido.");
 }
 static string Validate(string path){
  var ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
  using var f=System.IO.File.OpenRead(path);
  using var r=new System.IO.BinaryReader(f);
  return ext switch{
   ".glb" when f.Length is >20 and <=33554432 && r.ReadUInt32()==0x46546C67 && r.ReadUInt32()==2 && r.ReadUInt32()==f.Length=>"body",
   ".dat" when f.Length is >64 and <=33554432 && r.ReadUInt32()==0x41524646=>"resource",
   ".ffsd" when f.Length==96 && ValidCharacter(r.ReadBytes(96))=>"character",
   _=>throw new InvalidDataException(L10n.Text("Datos de avatar no válidos"))
  };
 }
 public static void Select(string path){
  var key=Validate(path);
  System.IO.Directory.CreateDirectory(Root);
  System.IO.File.WriteAllText(System.IO.Path.Combine(Root,key+".path"),path);
  System.IO.File.WriteAllText(System.IO.Path.Combine(Root,"source12"),key=="body"?"glb":"mii");
  Revision++;
 }
 static bool ValidCharacter(byte[] bytes){
  int crc=0;
  foreach(byte b in bytes){
   crc^=b<<8;
   for(int i=0;i<8;i++)crc=((crc<<1)^((crc&32768)!=0?0x1021:0))&65535;
  }
  return crc==0&&bytes.Any(b=>b!=0);
 }
 static string InputPath(string key)=>System.IO.File.ReadAllText(System.IO.Path.Combine(Root,key+".path")).Trim();
 static bool UseMii{
  get{
   var preference=System.IO.Path.Combine(Root,"source12");
   if(System.IO.File.Exists(preference)&&System.IO.File.ReadAllText(preference)=="glb")return false;
   try{return new System.IO.FileInfo(InputPath("character")).Length==96 &&
     new System.IO.FileInfo(InputPath("resource")).Length is >64 and <=33554432 &&
     System.IO.File.Exists(System.IO.Path.Combine(Root,"rig.js"))&&System.IO.File.Exists(System.IO.Path.Combine(Root,"module.js"));}
   catch{return false;}
  }
 }
 public static bool Ready {
  get{
   try{
    if(!Enabled||!System.IO.File.Exists(Page)||!System.IO.File.Exists(System.IO.Path.ChangeExtension(Page,".js")))return false;
    if(UseMii)return true;
    using var file=System.IO.File.OpenRead(Model);
    using var reader=new System.IO.BinaryReader(file);
    return file.Length is >20 and <=33554432 && reader.ReadUInt32()==0x46546C67 &&
      reader.ReadUInt32()==2 && reader.ReadUInt32()==file.Length;
   }catch{return false;}
  }
 }
 public static string? Script(){
  if(!Ready)return null;
  if(UseMii){
   var character=System.IO.File.ReadAllBytes(InputPath("character"));
   var data=System.IO.File.ReadAllBytes(InputPath("resource"));
   if(!ValidCharacter(character)||!data.AsSpan().StartsWith("FFRA"u8))return null;
   return $"window.showBody('{Convert.ToBase64String(data)}','{Convert.ToBase64String(character)}')";
  }
  var bytes=System.IO.File.ReadAllBytes(Model);
  return $"window.showBody('{Convert.ToBase64String(bytes)}')";
 }
}
