using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Media.Imaging;

namespace WirePulse;

// Local editor history references the same managed assets as the desktop.
internal static class TimePulse {
    internal static string LegacyTitle(string? value){
        if(!Guid.TryParse(value,out var id))return "";
        try{return JsonNode.Parse(File.ReadAllBytes(Path.Combine(Settings.Folder,"Designs",id+".json")))?["Name"]?.ToString()??"";}
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return "";}
    }
    record Version(DateTimeOffset Date,SceneDocument Scene,string? Image);
    static string FileOf(Settings profile)=>Path.Combine(profile.TimePulseFolder,"history.json");
    static List<Version> Read(Settings profile){
        string path=FileOf(profile);
        return File.Exists(path)?JsonSerializer.Deserialize<List<Version>>(File.ReadAllBytes(path))??[]:[];
    }
    internal static string? Thumbnail(WallpaperView? live){
        if(live==null||live.Bounds.Width<=0||live.Bounds.Height<=0)return null;
        try{
            double scale=Math.Min(1,800/live.Bounds.Width);
            using var image=new RenderTargetBitmap(PixelSize.FromSize(live.Bounds.Size,scale),new Vector(96*scale,96*scale));
            image.Render(live);
            using var stream=new MemoryStream();
            image.Save(stream);
            return Convert.ToBase64String(stream.ToArray());
        }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);return null;}
    }
    internal static void Record(Settings profile,SceneDocument previous,SceneDocument next,string? image){
        if(JsonSerializer.Serialize(previous)==JsonSerializer.Serialize(next))return;
        try{
            var list=Read(profile);
            list.Insert(0,new(DateTimeOffset.Now,previous,image));
            Directory.CreateDirectory(profile.TimePulseFolder);
            var path=FileOf(profile);
            var temp=path+".tmp";
            try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(list.Take(5)));File.Move(temp,path,true);}
            finally{File.Delete(temp);}
        }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
    }
    internal static JsonObject List(Settings profile)=>new(){
        ["history"]=JsonSerializer.SerializeToNode(Read(profile).Select(v=>new{date=v.Date.LocalDateTime.ToString("g"),image=v.Image,count=v.Scene.Items.Count}))
    };
    internal static SceneDocument Load(Settings profile,int index)=>Read(profile)[index].Scene;
}
