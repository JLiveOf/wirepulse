#if WINDOWS
using Microsoft.Win32;
using Windows.Media.Control;
using Windows.Storage.Streams;
namespace WirePulse;
public static class WindowsMedia {
 static GlobalSystemMediaTransportControlsSessionManager? manager;
 sealed record Artwork(byte[]? Bytes,DateTimeOffset ReadAt);
 static readonly Dictionary<string,Artwork> art=[];
 static readonly Lazy<HashSet<string>> firefoxIds=new(ReadFirefoxIds);

 static HashSet<string> ReadFirefoxIds(){
  var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
  foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
   try{
    using var root=RegistryKey.OpenBaseKey(hive,view);
    using var installs=root.OpenSubKey(@"SOFTWARE\Mozilla\Firefox\TaskBarIDs");
    if(installs==null)continue;
    foreach(var entry in installs.GetValueNames())
     if(installs.GetValue(entry) is string id&&MediaService.IsOpaqueProvider(id))ids.Add(id);
   }catch(Exception error) when(error is UnauthorizedAccessException or System.Security.SecurityException or IOException){}
  }
  return ids;
 }
 static string SourceName(string id)=>MediaService.IsOpaqueProvider(id)&&firefoxIds.Value.Contains(id)
  ?"Firefox":MediaService.Provider(id);
 internal static (string Artist, string Album) NormalizeArtistAlbum(string provider, string artist, string album)
 {
  if (provider != "Apple Music" || !string.IsNullOrWhiteSpace(album)) return (artist, album);
  // Apple Music for Windows publishes "Artist  Album" in Artist and leaves AlbumTitle blank.
  const string separator = " \u2014 ";
  int index = artist.IndexOf(separator, StringComparison.Ordinal);
  if (index <= 0 || index + separator.Length >= artist.Length) return (artist, album);
  return (artist[..index].Trim(), artist[(index + separator.Length)..].Trim());
 }
 internal static double LyricsLead(string provider, double sourcePosition, bool playing) =>
  // The Windows Apple Music session exposes floor-quantized whole-second positions.
  provider == "Apple Music" && playing && sourcePosition > 0 && sourcePosition == Math.Truncate(sourcePosition) ? .5 : 0;

 public static async Task<Track?> Read(string selected){
  if(selected=="Ninguno")return null;
  manager??=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();Track? paused=null;
  foreach(var session in manager.GetSessions()){
   var data=await session.TryGetMediaPropertiesAsync();if(string.IsNullOrWhiteSpace(data.Title))continue;var provider=SourceName(session.SourceAppUserModelId);
   if(selected!="Automático"&&!provider.Contains(selected,StringComparison.OrdinalIgnoreCase))continue;
   var timeline=session.GetTimelineProperties();bool playing=session.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   string key=string.Join('|',session.SourceAppUserModelId,data.Title,data.Artist,data.AlbumTitle);byte[]? bytes=null;
   if(art.TryGetValue(key,out var cached))bytes=cached.Bytes;
   if(bytes==null&&(cached==null||(DateTimeOffset.UtcNow-cached.ReadAt).TotalSeconds>=5)){
    try{if(data.Thumbnail!=null){using var image=await data.Thumbnail.OpenReadAsync();ulong size=image.Size;if(size>0&&size<=20*1024*1024){using var reader=new DataReader(image.GetInputStreamAt(0));if(await reader.LoadAsync((uint)size)==size){bytes=new byte[(int)size];reader.ReadBytes(bytes);}}}}catch{bytes=null;}
    if(art.Count>8)art.Clear();art[key]=new(bytes,DateTimeOffset.UtcNow);
   }
   double duration=Math.Max(0,(timeline.EndTime-timeline.StartTime).TotalSeconds),position=Math.Max(0,(timeline.Position-timeline.StartTime).TotalSeconds);
   // SMTC position may be unchanged between events; never reset elapsed time back every poll.
   if(playing&&timeline.LastUpdatedTime> DateTimeOffset.UnixEpoch)position+=Math.Max(0,(DateTimeOffset.UtcNow-timeline.LastUpdatedTime).TotalSeconds);
   var (artist,album)=NormalizeArtistAlbum(provider,data.Artist,data.AlbumTitle);
   var track=new Track(provider,data.Title,artist,album,duration,Math.Min(duration,position),playing,ImageBytes:bytes)
    { LyricsLeadSeconds=LyricsLead(provider,timeline.Position.TotalSeconds,playing) };if(playing)return track;paused??=track;
  }return paused;
 }
}
#endif
