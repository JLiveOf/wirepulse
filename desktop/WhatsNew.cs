using System.Text.Json;
namespace WirePulse;
public sealed record WhatsNewFeature(string Icon,string Title,string Description,int? Checkpoint=null,string? Release=null)
{
 public string? HistoryVersion=>Release ?? (Checkpoint is int build ? $"5.3.0-exp.{build:000}" : null);
}
public sealed record WhatsNewContent(string Version,WhatsNewFeature[] Features)
{
 static readonly JsonSerializerOptions NoteOptions=new(){PropertyNameCaseInsensitive=true};
 static readonly string Assets=Path.Combine(AppContext.BaseDirectory,"Assets");
 public static WhatsNewContent Current{get;}=Load();
 public static IReadOnlyList<WhatsNewFeature> Entries { get; } = [.. Current.Features, .. LoadHistory()];

 static WhatsNewFeature[] LoadHistory()
 {
  try {
   var history=JsonSerializer.Deserialize<WhatsNewFeature[]>(File.ReadAllText(Path.Combine(Assets,"whats-new-history.json")),NoteOptions);
   return history?.Where(x=>(x.Checkpoint>0 || (x.Release!=null && x.Release!=Current.Version)) && !string.IsNullOrWhiteSpace(x.Title) && !string.IsNullOrWhiteSpace(x.Description))
    .ToArray() ?? [];
  } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return []; }
 }

 static WhatsNewContent Load(){try{var notes=JsonSerializer.Deserialize<WhatsNewContent>(File.ReadAllText(Path.Combine(Assets,"whats-new.json")),NoteOptions);if(notes?.Features is{Length:>0 and <=8}&&notes.Features.All(x=>!string.IsNullOrWhiteSpace(x.Title)&&!string.IsNullOrWhiteSpace(x.Description)))return notes;}catch{}return new(UpdateService.BuildVersion,[new("sparkles","Novedades de WirePulse","Consulta las notas de esta versión en GitHub.")]);}
}
