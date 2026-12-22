using System.IO.Compression;
using System.Text.Json;
using Avalonia;
namespace WirePulse;

/// Portable ZIP with a versioned, camelCase manifest. Never exports credentials or platform preferences.
public sealed class LayoutPackage {
 public string Format{get;set;}="wirepulse-layout";public int Version{get;set;}=2;
 [System.Text.Json.Serialization.JsonIgnore] internal string? CharacterPath;
 public string? Title{get;set;}
 public string? Description{get;set;}
 public string? Tags{get;set;}
 public SceneDocument Scene{get;set;}=new();public bool Snap{get;set;}=true;
 public BackgroundLayout Background{get;set;}=new();
 public sealed class BackgroundLayout{public string Color{get;set;}="#000000";public string Asset{get;set;}="";public double Dim{get;set;}public GradientSpec? Gradient{get;set;}}
 public static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true};
 const long Limit=2L*1024*1024*1024;const int FileLimit=2048;
 public void Apply(Settings settings){settings.DesignTitle=Title??"";settings.Scene=Scene.Clone();settings.Gradients=Background.Gradient is{} g?new(){["backgroundcolor"]=g.Clean()}:[];settings.EditorSnap=Snap;settings.Values["backgroundcolor"]=System.Text.Json.Nodes.JsonValue.Create(Background.Color);settings.Values["backgroundimage"]=System.Text.Json.Nodes.JsonValue.Create(Background.Asset);settings.Values["dim"]=System.Text.Json.Nodes.JsonValue.Create(Background.Dim);settings.Scene.MigrateLegacyBackdrop(settings);settings.Save();}
 static string Relative(string name){if(name.Length>1024||name.Any(char.IsControl)||string.IsNullOrWhiteSpace(name)||name.Contains('\\')||name.Contains(':')||name.StartsWith('/')||name.TrimEnd('/').Split('/').Any(p=>p.Length==0||p.EndsWith('.')||p.EndsWith(' ')))throw new InvalidDataException("Ruta no válida en el layout.");return name;}
 static string AssetRoot(string path){var file=Path.GetFullPath(path);var root=Path.GetFullPath(AssetStore.Root)+Path.DirectorySeparatorChar;if(file.StartsWith(root,StringComparison.Ordinal)){var parts=Path.GetRelativePath(root,file).Split(Path.DirectorySeparatorChar);int nested=Array.FindLastIndex(parts,p=>p=="assets");return Path.Combine(root,Path.Combine(parts.Take(nested>=0?nested+2:1).ToArray()));}return Path.GetDirectoryName(file)!;}
 public static LayoutPackage Create(Settings settings,Size viewport)=>new(){Title=settings.DesignTitle,Scene=settings.Scene?.Clone()??SceneDocument.Migrate(settings,viewport),Snap=settings.EditorSnap,Background=new(){Color=settings.Text("backgroundcolor"),Dim=settings.N("dim"),Gradient=settings.Gradient("backgroundcolor")}};
 public static void Export(string target,Settings settings,Size viewport)=>Export(target,Create(settings,viewport));
 public static void Export(string target,LayoutPackage package,bool community=false,bool character=false){package=JsonSerializer.Deserialize<LayoutPackage>(JsonSerializer.Serialize(package,Json),Json)!;var stage=Path.Combine(Path.GetTempPath(),"wirepulse-layout-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);string temporary=Path.GetFullPath(target)+".tmp-"+Guid.NewGuid().ToString("N");try{if(package.Scene.Items.Count>256)throw new InvalidDataException("Demasiados objetos.");
  var specs=new Settings("layout-export").Specs;foreach(var item in package.Scene.Items){string group=item.Kind switch{"avatar"=>"Avatar 3D","background" when item.BackgroundMode=="gaia"=>"Gaia","orb"=>"Orbe","spectrum"=>"Espectro","card"=>"Tarjeta","clock"=>"Reloj","background" or "stars" or "mesh"=>"Fondo animado",_=>""};var keys=specs.Where(s=>s.Group==group&&!EditorWindow.LayoutKeys.Contains(s.Key)&&s.Kind is not("image" or "file")).Select(s=>s.Key).ToHashSet();item.Style=item.Style.Where(p=>keys.Contains(p.Key)||(item.IsBackground&&SceneItem.StoredKeys.Contains(p.Key))||(item.IsBackground&&SceneItem.PaletteKeys.Contains(p.Key)&&p.Value is System.Text.Json.Nodes.JsonValue colorValue&&colorValue.TryGetValue<string>(out var hex)&&Avalonia.Media.Color.TryParse(hex,out _))).ToDictionary(p=>p.Key,p=>p.Value);}
  var imported=new Dictionary<string,string>();long total=0;int count=0;
  string Include(string source,bool widget=false){if(string.IsNullOrWhiteSpace(source))return "";source=Path.GetFullPath(source);if(imported.TryGetValue(source,out var existing))return existing;LayoutIntegrity.ValidateMedia(source,widget);string asset="assets/"+Guid.NewGuid().ToString("N")+"/";
   void Copy(string file,string name){Relative(name);var info=new FileInfo(file);if((info.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("El layout contiene enlaces.");total+=info.Length;if(total>Limit||++count>FileLimit)throw new InvalidDataException("Layout demasiado grande (máximo 2 GB / 2048 archivos).");string dest=Path.Combine(stage,name.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest);}
   string result;if(widget){string root=AssetRoot(source);void Walk(string directory){foreach(var entry in Directory.EnumerateFileSystemEntries(directory)){var attributes=File.GetAttributes(entry);if((attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("El widget contiene enlaces.");if((attributes&FileAttributes.Directory)!=0)Walk(entry);else Copy(entry,asset+Path.GetRelativePath(root,entry).Replace('\\','/'));}}Walk(root);result=asset+Path.GetRelativePath(root,source).Replace('\\','/');}else{result=asset+(community?"media"+Path.GetExtension(source).ToLowerInvariant():Path.GetFileName(source));Copy(source,result);}imported[source]=result;return result;}
  foreach(var item in package.Scene.Items){if(item.Kind is "image" or "widget" or "orb" || item is {IsBackground:true,BackgroundMode:"media"})item.Asset=Include(item.Asset,item.Kind=="widget");else item.Asset="";}
  if(character && package.Scene.Items.Any(i=>i.Kind=="avatar")){
   var destination=Path.Combine(stage,"assets","character.ffsd");
   Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
   File.Copy(LocalAvatar.CharacterFile(),destination);
   LocalAvatar.CheckCharacter(destination);
  }
  package.Version=2;package.Background.Asset=Include(package.Background.Asset);File.WriteAllText(Path.Combine(stage,"layout.json"),JsonSerializer.Serialize(package,Json));LayoutIntegrity.Seal(stage);ZipFile.CreateFromDirectory(stage,temporary,CompressionLevel.Fastest,false);using(var check=ZipFile.OpenRead(temporary)){if(check.Entries.Count>FileLimit)throw new InvalidDataException("Demasiadas entradas en el layout.");}File.Move(temporary,target,true);
 }finally{Directory.Delete(stage,true);if(File.Exists(temporary))File.Delete(temporary);}}
 public static LayoutPackage Import(string source,string? destinationRoot=null){string folder=Path.Combine(destinationRoot??AssetStore.Root,"layout-"+Guid.NewGuid().ToString("N"));try{using var zip=ZipFile.OpenRead(source);if(new FileInfo(source).Length>Limit||zip.Entries.Count>FileLimit)throw new InvalidDataException("Demasiados archivos en el layout.");long total=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var entry in zip.Entries){string name=Relative(entry.FullName);if(!names.Add(name)||((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("Layout con rutas duplicadas o enlaces.");if(entry.Length>Limit-total||entry.Length>1024*1024*16&&entry.CompressedLength<entry.Length/500)throw new InvalidDataException("Recurso excesivo.");total+=entry.Length;if(total>Limit)throw new InvalidDataException("El layout supera 2 GB.");}
  var manifest=zip.GetEntry("layout.json")??throw new InvalidDataException("Falta layout.json.");if(manifest.Length>2*1024*1024)throw new InvalidDataException("Manifiesto demasiado grande.");LayoutPackage package;using(var stream=manifest.Open())using(var bytes=new MemoryStream()){BoundedCopy.Copy(stream,bytes,2*1024*1024);bytes.Position=0;
  using var doc=JsonDocument.Parse(bytes.ToArray());
  var root=doc.RootElement;
  int version=root.GetProperty("version").GetInt32();
  if(version>2)throw new InvalidDataException("Este diseño requiere una versión más reciente de WirePulse.");
  if(version is not (1 or 2)||root.GetProperty("format").GetString()!="wirepulse-layout"||root.GetProperty("scene").GetProperty("items").ValueKind!=JsonValueKind.Array||root.GetProperty("background").ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Manifiesto no válido.");
  package=JsonSerializer.Deserialize<LayoutPackage>(bytes,Json)??throw new InvalidDataException("Layout vacío.");}if(package.Format!="wirepulse-layout"||package.Version is not (1 or 2)||package.Scene?.Items==null||package.Background==null)throw new InvalidDataException("Versión de layout no compatible.");if(package.Scene.Items.Count>256||package.Scene.Items.Any(i=>i==null||!SceneDocument.SceneKinds.Contains(i.Kind)||new[]{i.X,i.Y,i.Width,i.Height,i.Rotation,i.Opacity}.Any(n=>!double.IsFinite(n))))throw new InvalidDataException("Objeto de layout inválido.");if(package.Version==2 && (package.Title?.Length>100||package.Description?.Length>600||package.Tags?.Length>180||package.Scene.Items.Select(i=>i.Id).Distinct().Count()!=package.Scene.Items.Count || package.Scene.Items.Any(i=>string.IsNullOrWhiteSpace(i.Id)||Math.Abs(i.X)>4||Math.Abs(i.Y)>4||i.Width is <=0 or >5||i.Height is <=0 or >5||i.Opacity is <0 or >1)||package.Background.Dim is <0 or >100))throw new InvalidDataException("Geometría o identificador no válido.");
  package.Scene.Sanitize();if(!Avalonia.Media.Color.TryParse(package.Background.Color,out _))throw new InvalidDataException("Color de fondo no válido.");package.Background.Dim=double.IsFinite(package.Background.Dim)?Math.Clamp(package.Background.Dim,0,100):0;
  var specs=new Settings("layout-validation").Specs;foreach(var item in package.Scene.Items){foreach(var key in item.Style.Keys.ToArray()){
   var id=SceneItem.StoredKeys.Contains(key)?key.Split('.')[1]:key;
   var spec=specs.FirstOrDefault(x=>x.Key==id);
   if(spec==null)continue;
   var value=item.Style[key];
   if(spec.Kind=="slider"){if(value is not System.Text.Json.Nodes.JsonValue n||!n.TryGetValue<double>(out var number)||!double.IsFinite(number))throw new InvalidDataException("Propiedad numérica inválida.");item.Style[key]=System.Text.Json.Nodes.JsonValue.Create(Math.Clamp(number,spec.Min,spec.Max));}else if(spec.Kind=="color"&&!Avalonia.Media.Color.TryParse(value?.ToString(),out _))throw new InvalidDataException("Color de objeto inválido.");}}
  Directory.CreateDirectory(folder);
  long remaining=Limit;
  foreach(var entry in zip.Entries){
   string target=Path.Combine(folder,Relative(entry.FullName));
   if(entry.FullName.EndsWith('/')){Directory.CreateDirectory(target);continue;}
   Directory.CreateDirectory(Path.GetDirectoryName(target)!);
   using var input=entry.Open();
   using var output=new FileStream(target,FileMode.CreateNew);
   remaining-=BoundedCopy.Copy(input,output,remaining);
  }
  if(package.Version==2)LayoutIntegrity.Verify(folder);
  else if(File.Exists(Path.Combine(folder,"integrity.json")))throw new InvalidDataException("Versión incoherente.");
  string Resolve(string asset){if(asset.Length==0)return "";Relative(asset);if(!asset.StartsWith("assets/",StringComparison.Ordinal))throw new InvalidDataException("Recurso fuera de assets/.");string result=Path.GetFullPath(Path.Combine(folder,asset.Replace('/',Path.DirectorySeparatorChar)));if(!result.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.Ordinal)||!File.Exists(result))throw new InvalidDataException("Recurso ausente en el layout.");return result;}
  foreach(var item in package.Scene.Items)item.Asset=item.Kind is "image" or "widget" or "orb" || item is {IsBackground:true,BackgroundMode:"media"}?Resolve(item.Asset):"";package.Background.Asset=Resolve(package.Background.Asset);
  foreach(var item in package.Scene.Items)if(item.Asset.Length>0)LayoutIntegrity.ValidateMedia(item.Asset,item.Kind=="widget");
  if(package.Background.Asset.Length>0)LayoutIntegrity.ValidateMedia(package.Background.Asset,false);
  if(package.Version==2&&package.Scene.Items.Any(i=>i.Kind=="avatar")&&File.Exists(Path.Combine(folder,"assets","character.ffsd"))){
   package.CharacterPath=Resolve("assets/character.ffsd");LocalAvatar.CheckCharacter(package.CharacterPath);
  }
  return package;
 }catch{if(Directory.Exists(folder))Directory.Delete(folder,true);throw;}}
}
