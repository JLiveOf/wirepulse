using System.Globalization;
using System.Text.Json.Nodes;
namespace WirePulse;

public static class PlaybackTempo {
 static readonly string[] Minor=["G♯","D♯","B♭","F","C","G","D","A","E","B","F♯","C♯"];
 static readonly string[] Major=["B","F♯","D♭","A♭","E♭","B♭","F","C","G","D","A","E"];
 internal static string Key(string? raw)
 {
     string code=raw?.Trim().ToUpperInvariant()??"";
     if(code.Length is <2 or >3 || code[^1] is not ('A' or 'B') || code[0]=='0' ||
        !int.TryParse(code.AsSpan(0,code.Length-1),NumberStyles.None,CultureInfo.InvariantCulture,out int index) ||
        index is <1 or >12)return "";
     string note=code[^1]=='A'?Minor[index-1]+"m":Major[index-1];
     return $"{note} · Camelot {code}";
 }
 public static double Valid(double value)=>double.IsFinite(value)&&value>=20&&value<=400?value:0;
 public static double Read(JsonNode? info){if(info is not JsonObject obj)return 0;foreach(var node in new[]{obj,obj["attributes"] as JsonObject,obj["audioFeatures"] as JsonObject,obj["audioAnalysis"] as JsonObject}){if(node==null)continue;foreach(string key in new[]{"bpm","tempo"})if(node[key] is JsonValue value){double number=0;if(value.TryGetValue<double>(out var numeric))number=numeric;else if(value.TryGetValue<string>(out var text))double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out number);if(Valid(number)>0)return number;}}return 0;}
 public static double FromCider(Track track)=>track.Provider=="Cider"&&track.Title.Length>0&&track.Playing&&(DateTimeOffset.UtcNow-track.Updated).TotalSeconds<6?Valid(track.Bpm*track.Rate):0;
 public static double Resolve(Track track,double detected){double bpm=FromCider(track);return bpm>0?bpm:detected;}
}
