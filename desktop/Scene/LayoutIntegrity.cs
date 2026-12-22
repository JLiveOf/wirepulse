using System.Security.Cryptography;
using System.Text.Json;
namespace WirePulse;

internal static class LayoutIntegrity
{
    public static void ValidateMedia(string file,bool widget){
        var ext=Path.GetExtension(file).ToLowerInvariant();
        if(widget){
            if(ext is not (".html" or ".htm"))throw new InvalidDataException("El widget necesita una página HTML.");
            return;
        }
        using var input=File.OpenRead(file);
        Span<byte> bytes=stackalloc byte[16];input.ReadExactly(bytes);
        bool iso=bytes[4..8].SequenceEqual("ftyp"u8);
        bool valid=ext switch{
            ".png" or ".apng"=>bytes[0]==137&&bytes[1..4].SequenceEqual("PNG"u8),
            ".jpg" or ".jpeg" or ".jfif"=>bytes[0]==255&&bytes[1]==216&&bytes[2]==255,
            ".gif"=>bytes[..6].SequenceEqual("GIF87a"u8)||bytes[..6].SequenceEqual("GIF89a"u8),
            ".webp"=>bytes[8..12].SequenceEqual("WEBP"u8),
            ".bmp"=>bytes[..2].SequenceEqual("BM"u8),
            ".tif" or ".tiff"=>bytes[..2].SequenceEqual("II"u8)||bytes[..2].SequenceEqual("MM"u8),
            ".mp4" or ".m4v" or ".heic" or ".heif" or ".avif"=>iso,
            ".mov"=>iso||bytes[4..8].SequenceEqual("moov"u8)||bytes[4..8].SequenceEqual("mdat"u8),
            ".avi"=>bytes[8..12].SequenceEqual("AVI "u8),
            ".webm" or ".mkv"=>bytes[0]==26&&bytes[1]==69&&bytes[2]==223&&bytes[3]==163,
            ".wmv"=>bytes[0]==48&&bytes[1]==38&&bytes[2]==178&&bytes[3]==117,
            _=>false
        };
        if(!valid)throw new InvalidDataException("Tipo de recurso no admitido o contenido incompatible. "+ext);
    }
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
