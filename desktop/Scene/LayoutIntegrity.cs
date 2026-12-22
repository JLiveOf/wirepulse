using System.Security.Cryptography;
using System.Text.Json;
namespace WirePulse;

internal static class LayoutIntegrity
{
    static Dictionary<string,string> Index(string folder)
    {
        var index=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var file in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories)){
            var name=Path.GetRelativePath(folder,file).Replace(Path.DirectorySeparatorChar,'/');
            if(name=="integrity.json")continue;
            if(name!="layout.json"&&!name.StartsWith("assets/",StringComparison.Ordinal))
                throw new InvalidDataException("Entrada ajena al diseño.");
            if(name=="layout.json"&&new FileInfo(file).Length>2097152)throw new InvalidDataException("Manifiesto excesivo.");
            using var stream=File.OpenRead(file);
            index.Add(name,Convert.ToHexStringLower(SHA256.HashData(stream)));
        }
        return index;
    }
    public static void Seal(string folder){
        var bytes=JsonSerializer.SerializeToUtf8Bytes(Index(folder));
        if(bytes.Length>2097152)throw new InvalidDataException("Índice excesivo.");
        File.WriteAllBytes(Path.Combine(folder,"integrity.json"),bytes);
    }
    public static void Verify(string folder){
        var path=Path.Combine(folder,"integrity.json");
        if(!File.Exists(path)||new FileInfo(path).Length>2097152)throw new InvalidDataException("Índice de integridad no válido.");
        var expected=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllBytes(path));
        var actual=Index(folder);
        if(expected==null||expected.Count!=actual.Count||actual.Any(p=>expected.GetValueOrDefault(p.Key)!=p.Value))
            throw new InvalidDataException("El diseño está dañado o incompleto.");
    }
}
