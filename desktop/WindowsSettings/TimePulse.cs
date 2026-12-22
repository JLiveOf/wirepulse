using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Text.Json.Nodes;
namespace WirePulse.WindowsSettings;

sealed partial class NativeEditorShell {
 readonly StackPanel timePanel=new(){Padding=new Thickness(20),Spacing=16,Visibility=Visibility.Collapsed,RequestedTheme=ElementTheme.Dark};
 async Task BrowseHistory(){
  if(timePanel.Visibility==Visibility.Visible)return;
  try{
   var versions=(await Request(Command("editor-timeline")))["history"]!.AsArray();
   ShowProperties();
   timePanel.Children.Clear();timePanel.Background=Brush("#202023");
   timePanel.Children.Add(new TextBlock{Text="TimePulse",FontSize=26,Foreground=Brush("#FFD75F")});
   var label=new TextBlock{FontSize=18,TextWrapping=TextWrapping.Wrap};
   timePanel.Children.Add(label);
   var info=Label(versions.Count==0?"Guarda un cambio para crear tu primera instantánea.":"Recorre las versiones con la rueda. El diseño no cambia hasta que lo guardes.",true);
   timePanel.Children.Add(info);
   Button Add(string name){var b=new Button{Content=name,HorizontalAlignment=HorizontalAlignment.Stretch};timePanel.Children.Add(b);return b;}
   var up=Add("↑ Más reciente");var down=Add("↓ Anterior");
   var motion=new ToggleSwitch{Header="Animar los escritorios",IsOn=true};
   timePanel.Children.Add(motion);
   var restore=Add("Restaurar en el editor");var cancel=Add("Volver al diseño actual");
   var ring=new ProgressRing{Visibility=Visibility.Collapsed};timePanel.Children.Add(ring);
   int index=-1;bool working=false;
   void Update(){
    label.Text=index<0?"Escritorio actual":$"{index+1} de {versions.Count}   ·   {versions[index]!["date"]}";
    up.IsEnabled=restore.IsEnabled=index>=0;down.IsEnabled=index+1<versions.Count;
   }
   async Task Move(int next){
    if(working||next< -1||next>=versions.Count)return;
    working=true;ring.Visibility=Visibility.Visible;ring.IsActive=true;label.Text="Cargando escritorio…";
    try{
     var request=Command("editor-time-preview",value:JsonValue.Create(next));request["animate"]=motion.IsOn;
     await Request(request);index=next;await Task.Delay(420);
     for(int i=0;i<35;i++){
      if((await Request(Command("editor-get")))["timeReady"]?.GetValue<bool>()!=false)break;
      await Task.Delay(140);
     }
    }catch(Exception e){info.Text=e.Message;}
    finally{working=false;ring.IsActive=false;ring.Visibility=Visibility.Collapsed;Update();}
   }
   async Task Swap(bool enter){
    var outgoing=enter?(FrameworkElement)panelRoot:timePanel;
    var incoming=enter?(FrameworkElement)timePanel:panelRoot;
    var duration=TimeSpan.FromMilliseconds(motion.IsOn?260:1);
    incoming.Visibility=Visibility.Visible;
    incoming.TranslationTransition=null;incoming.OpacityTransition=null;
    incoming.Translation=new(enter?90:-90,0,0);incoming.Opacity=0;
    await Task.Delay(20);
    foreach(var item in new[]{incoming,outgoing}){
     item.TranslationTransition=new(){Duration=duration};item.OpacityTransition=new(){Duration=duration};
    }
    incoming.Translation=new();incoming.Opacity=1;outgoing.Opacity=0;outgoing.Translation=new(enter?-90:90,0,0);
    await Task.Delay(duration);outgoing.Visibility=Visibility.Collapsed;
   }
   async Task Exit(bool accept){
    if(working)return;
    working=true;
    try{Apply(await Request(Command("editor-time-exit",value:JsonValue.Create(accept))));await Swap(false);commands.IsEnabled=true;}
    catch(Exception e){info.Text=e.Message;working=false;}
   }
   up.Click+=async(_,_)=>await Move(index-1);down.Click+=async(_,_)=>await Move(index+1);
   cancel.Click+=async(_,_)=>await Exit(false);restore.Click+=async(_,_)=>await Exit(true);
   timePanel.PointerWheelChanged-=wheel;wheel=async(_,e)=>{e.Handled=true;await Move(index-Math.Sign(e.GetCurrentPoint(timePanel).Properties.MouseWheelDelta));};
   timePanel.PointerWheelChanged+=wheel;
   commands.IsEnabled=false;Update();await Swap(true);
  }catch(Exception e){Error(e.Message);commands.IsEnabled=true;}
 }
 Microsoft.UI.Xaml.Input.PointerEventHandler? wheel;
}
