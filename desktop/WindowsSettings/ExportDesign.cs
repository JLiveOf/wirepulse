using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Playback;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WirePulse.WindowsSettings;

sealed partial class SettingsWindow {
 static string SuggestedName(string title){
  string stem=Regex.Replace(title.Trim(),@"(?i)(\.wirepulse)+$","");
  stem=Regex.Replace(stem,@"[\s\\/:*?""<>|\p{Cc}]+","-").Trim('-','.');
  if(Regex.IsMatch(stem,@"(?i)^(con|prn|aux|nul|com\d|lpt\d)(\.|$)"))stem="_"+stem;
  return stem.Length==0?"WirePulse":stem;
 }
 bool exporting;
 async Task ExportDesign(){
  if(exporting)return;
  exporting=true;
  string? folder=null;
  try{
   await sliderWrites;await FlushSliders();
   var source=await Request(Command("layout-snapshot"));
   var purpose=new ComboBox{ItemsSource=new[]{"Uso personal","Comunidad"},SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch};
   var name=new TextBox{Header="Nombre del diseño",Text=source["title"]?.ToString()??"",MaxLength=100,PlaceholderText="NekoRain With Mii"};
   var description=new TextBox{Header="Descripción",Text=source["description"]?.ToString()??"",MaxLength=600};
   var tags=new TextBox{Header="Etiquetas separadas por comas",Text=source["tags"]?.ToString()??"",MaxLength=180};
   var mode=new ComboBox{Header="Vista previa",ItemsSource=new[]{"Solo diseño","Captura PNG","GIF · 3 s","Vídeo MP4 · 3 s"},SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch};
   var details=new TextBlock{TextWrapping=TextWrapping.Wrap};
   var consent=new CheckBox{Content="He revisado los recursos y tengo permiso para compartirlos."};
   var stack=new StackPanel{Spacing=12};
   var items=new List<(string id,string kind,CheckBox box)>();
   var choices=new StackPanel();
   var character=new CheckBox{Content="Incluir mi personaje .ffsd (puede contener datos personales)",IsChecked=false};
   var controls=new StackPanel{Orientation=Orientation.Horizontal,Spacing=8};
   foreach(bool all in new[]{true,false}){
    var button=new Button{Content=all?"Seleccionar todo":"Desmarcar todo"};
    button.Click+=(_,_)=>{foreach(var item in items)if(item.box.IsEnabled)item.box.IsChecked=all;};
    controls.Children.Add(button);
   }
   foreach(var row in source["scene"]!["items"]!.AsArray()){
    string kind=row!["kind"]!.ToString(),id=row["id"]!.ToString();
    var box=new CheckBox{Content=row["name"]?.ToString() is {Length:>0} label?label:kind,IsChecked=true,Tag=row["backgroundMode"]?.ToString()};
    items.Add((id,kind,box));choices.Children.Add(box);
   }
   foreach(var child in new UIElement[]{purpose,name,description,tags,controls,choices,character,mode,details,consent})stack.Children.Add(child);
   var dialog=new ContentDialog{Title="Exportar diseño",XamlRoot=Content.XamlRoot,Content=new ScrollViewer{Content=stack},PrimaryButtonText="Continuar",CloseButtonText="Cancelar"};
   void Update(){
    bool shared=purpose.SelectedIndex==1;
    consent.Visibility=mode.Visibility=shared?Visibility.Visible:Visibility.Collapsed;
    character.IsEnabled=state["avatarMii"]?.ToString()=="Personaje añadido y verificado"&&items.Any(t=>t.kind=="avatar"&&t.box.IsChecked==true);
    if(!character.IsEnabled)character.IsChecked=false;
    dialog.IsPrimaryButtonEnabled=items.Any(t=>t.box.IsChecked==true)&&(!shared||consent.IsChecked==true);
    details.Text=shared?"El paquete excluye textos, widgets, fondo del sistema, ubicación de Gaia y datos .dat. Los medios conservan sus metadatos. La captura muestra los elementos marcados y puede revelar datos privados.":"El diseño incluye los medios y las carpetas de widgets. El personaje .ffsd solo se incluye si lo marcas.";
   }
   foreach(var item in items){
    item.box.Checked+=(_,_)=>{consent.IsChecked=false;Update();};
    item.box.Unchecked+=(_,_)=>{consent.IsChecked=false;Update();};
   }
   purpose.SelectionChanged+=(_,_)=>{
    foreach(var item in items){
     bool allowed=purpose.SelectedIndex==0||!(item.kind is "widget" or "text" || item.kind=="background"&&item.box.Tag?.ToString()=="desktop");
     item.box.IsEnabled=allowed;if(!allowed)item.box.IsChecked=false;
    }
    consent.IsChecked=false;Update();
   };
   consent.Checked+=(_,_)=>Update();consent.Unchecked+=(_,_)=>Update();mode.SelectionChanged+=(_,_)=>consent.IsChecked=false;
   Update();
   if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
   bool community=purpose.SelectedIndex==1;
   JsonArray Selection()=>new(items.Where(t=>t.box.IsChecked==true).Select(t=>(JsonNode?)JsonValue.Create(t.id)).ToArray());
   string? preview=null;
   if(community&&mode.SelectedIndex>0){
    var progress=new TextBlock{Text=mode.SelectedIndex==2?"Capturando y generando GIF…":"Capturando escritorio…",HorizontalAlignment=HorizontalAlignment.Center};
    var busy=new ContentDialog{XamlRoot=Content.XamlRoot,Content=new StackPanel{Spacing=18,Children={new ProgressRing{IsActive=true},progress}}};
    busy.Closing+=(_,e)=>{if(progress.Tag==null)e.Cancel=true;};
    var showing=busy.ShowAsync();
    try{
     var capture=Command("layout-capture");capture["gif"]=mode.SelectedIndex==2;capture["motion"]=mode.SelectedIndex>1;capture["items"]=Selection();
     var result=await Request(capture);
     folder=result["folder"]!.GetValue<string>();
     progress.Text=mode.SelectedIndex switch{3=>"Preparando vídeo…",2=>"Generando GIF…",_=>"Preparando imagen…"};
     preview=await EncodePreview(folder,mode.SelectedIndex,result["width"]!.GetValue<int>(),result["height"]!.GetValue<int>());
    }finally{progress.Tag=true;busy.Hide();await showing;}
    using var player=new MediaPlayer{IsLoopingEnabled=true};
    var review=new ContentDialog{XamlRoot=Content.XamlRoot,Title="Revisa lo que vas a compartir",PrimaryButtonText="Guardar…",CloseButtonText="Cancelar"};
    if(mode.SelectedIndex==3){
     player.Source=Windows.Media.Core.MediaSource.CreateFromUri(new Uri(preview));
     var video=new MediaPlayerElement{Height=260,AreTransportControlsEnabled=true};video.SetMediaPlayer(player);
     review.Content=video;player.Play();
    }else review.Content=new Image{Source=new BitmapImage(new Uri(preview)),Height=260};
    if(await review.ShowAsync()!=ContentDialogResult.Primary)return;
   }
   var picker=new FileSavePicker{SuggestedFileName=SuggestedName(name.Text)};
   picker.FileTypeChoices.Add("Diseño de WirePulse",new List<string>{".wirepulse"});
   InitializeWithWindow.Initialize(picker,WindowNative.GetWindowHandle(this));
   var file=await picker.PickSaveFileAsync();if(file==null)return;
   var request=Command("layout-export",value:JsonValue.Create(file.Path));
   request["items"]=Selection();request["character"]=character.IsChecked==true;
   request["title"]=name.Text.Trim();request["description"]=description.Text;request["tags"]=tags.Text;request["community"]=community;
   await Request(request);
   if(preview!=null){
    string target=Path.ChangeExtension(file.Path,Path.GetExtension(preview));
    for(int i=2;File.Exists(target);i++)target=Path.Combine(Path.GetDirectoryName(file.Path)!,Path.GetFileNameWithoutExtension(file.Path)+"-"+i+Path.GetExtension(preview));
    File.Copy(preview,target,false);
   }
   System.Diagnostics.Process.Start("explorer.exe","/select,\""+file.Path+"\"");
  }catch(Exception e){Error(e.Message);message.Title="No se pudo exportar el diseño";}
  finally{
   exporting=false;
   if(folder!=null)try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 static async Task<string> EncodePreview(string folder,int mode,int width,int height){
  if(mode==1)return Directory.GetFiles(folder,"*.png").Single();
  var paths=Directory.GetFiles(folder,"*.jpg").Order().ToArray();
  var dir=await StorageFolder.GetFolderFromPathAsync(folder);
  if(mode==2)return Path.Combine(folder,"preview.gif");
  var output=await dir.CreateFileAsync("preview.mp4");
  var composition=new MediaComposition();
  int Time(int index)=>index==paths.Length?3000:int.Parse(Path.GetFileNameWithoutExtension(paths[index]));
  for(int i=0;i<paths.Length;i++){
   var frame=await StorageFile.GetFileFromPathAsync(paths[i]);
   composition.Clips.Add(await MediaClip.CreateFromImageFileAsync(frame,TimeSpan.FromMilliseconds(Time(i+1)-Time(i))));
  }
  {
   var profile=MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
   profile.Video.Width=(uint)(width&~1);profile.Video.Height=(uint)(height&~1);
   profile.Video.Bitrate=(uint)Math.Clamp((long)width*height*7,6000000,55000000);
   profile.Audio=null;
   var status=await composition.RenderToFileAsync(output,MediaTrimmingPreference.Precise,profile);
   if(status!=TranscodeFailureReason.None)throw new IOException("No se pudo crear el vídeo MP4. "+status);
  }
  return output.Path;
 }
}
