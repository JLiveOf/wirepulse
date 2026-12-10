using System.IO.Compression;
namespace WirePulse;

public static class AssetStore {
 public static string Root=>Path.Combine(Settings.Folder,"Assets");
 public static async Task<string> ImportMediaAsync(string path){
  if(!BackdropMedia.IsVideo(path))return await Task.Run(()=>Import(path));
  string folder=Path.Combine(Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);string target=Path.Combine(folder,Path.GetFileName(path));
  try{await using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,true);await using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None,1024*1024,true);await input.CopyToAsync(output);return target;}catch{Directory.Delete(folder,true);throw;}
 }
 public static string Import(string path,bool widget=false){Directory.CreateDirectory(Root);string folder=Path.Combine(Root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{
  const long limit=128L*1024*1024;
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("No se admiten enlaces.");
  if(Directory.Exists(path)){
   long remaining=limit;int count=0;
   void Walk(string directory){
    foreach(var entry in Directory.EnumerateFileSystemEntries(directory)){
     var attrs=File.GetAttributes(entry);
     if((attrs&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("No se admiten enlaces.");
     if(++count>2048)throw new InvalidDataException("Demasiados archivos en el widget.");
     if((attrs&FileAttributes.Directory)!=0){Walk(entry);continue;}
     string target=Path.Combine(folder,Path.GetRelativePath(path,entry));
     Directory.CreateDirectory(Path.GetDirectoryName(target)!);
     using var input=File.OpenRead(entry);
     using var output=new FileStream(target,FileMode.CreateNew);
     remaining-=BoundedCopy.Copy(input,output,remaining);
    }
   }
   Walk(path);
   return Entry(folder);
  }
  if(Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase)){using var zip=ZipFile.OpenRead(path);long remaining=limit;if(zip.Entries.Count>2048)throw new InvalidDataException("Demasiados archivos en el widget.");foreach(var entry in zip.Entries){string name=entry.FullName.Replace('\\','/');if(name.Contains(':')||name.TrimEnd('/').Split('/').Any(part=>part.Length==0||part.EndsWith('.')||part.EndsWith(' ')))throw new InvalidDataException("Ruta no válida en el paquete.");string output=Path.GetFullPath(Path.Combine(folder,name));if(!output.StartsWith(folder+Path.DirectorySeparatorChar,StringComparison.Ordinal)||((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("Ruta no válida en el paquete.");if(name.EndsWith('/'))Directory.CreateDirectory(output);else{Directory.CreateDirectory(Path.GetDirectoryName(output)!);using var input=entry.Open();using var destination=new FileStream(output,FileMode.CreateNew);remaining-=BoundedCopy.Copy(input,destination,remaining);}}return Entry(folder);}
  if(new FileInfo(path).Length>128*1024*1024)throw new InvalidDataException("El archivo es demasiado grande.");string target=Path.Combine(folder,Path.GetFileName(path));using var source=File.OpenRead(path);using var dest=new FileStream(target,FileMode.CreateNew);BoundedCopy.Copy(source,dest,limit);return target;
 }catch{Directory.Delete(folder,true);throw;}}
 static string Entry(string folder){string? entry=Directory.EnumerateFiles(folder,"index.html",SearchOption.AllDirectories).OrderBy(p=>p.Length).FirstOrDefault()??Directory.EnumerateFiles(folder,"*.html",SearchOption.AllDirectories).FirstOrDefault();return entry??throw new InvalidDataException("El widget necesita un archivo index.html.");}
}
