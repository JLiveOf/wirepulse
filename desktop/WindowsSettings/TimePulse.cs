using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Text.Json.Nodes;

namespace WirePulse.WindowsSettings;

sealed partial class NativeEditorShell {
 Window? timeline;
 async Task BrowseHistory(){
  if(timeline!=null){timeline.Activate();return;}
  try{
   var versions=(await Request(Command("editor-timeline")))["history"]!.AsArray();
   var root=new Grid{Padding=new Thickness(26),RowSpacing=16,Background=Brush("#151820"),RequestedTheme=ElementTheme.Dark};
   root.RowDefinitions.Add(new(){Height=GridLength.Auto});
   root.RowDefinitions.Add(new());
   root.RowDefinitions.Add(new(){Height=GridLength.Auto});
   var label=new TextBlock{FontSize=22,Text=versions.Count==0?"TimePulse · Guarda un cambio para crear la primera copia.":"TimePulse"};
   root.Children.Add(label);
   var stack=new Grid{Margin=new Thickness(0,0,72,80)};
   Grid.SetRow(stack,1);root.Children.Add(stack);
   var buttons=new StackPanel{Spacing=12,Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   Grid.SetRow(buttons,2);root.Children.Add(buttons);
   Button Add(string text){var button=new Button{Content=text};buttons.Children.Add(button);return button;}
   var up=Add("↑ Más reciente");var down=Add("↓ Anterior");var cancel=Add("Cancelar");var restore=Add("Restaurar en el editor");
   var win=timeline=new Window{Title="WirePulse · TimePulse",Content=root};
   win.Closed+=(_,_)=>timeline=null;
   if(win.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)presenter.IsAlwaysOnTop=true;
   var bar=toolbar.AppWindow;
   int w=Math.Min(880,bar.Size.Width),h=Math.Min(600,(int)(w*.68));
   win.AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(bar.Position.X+(bar.Size.Width-w)/2,bar.Position.Y-h-12,w,h));
   cancel.Click+=(_,_)=>win.Close();
   int index=0;
   var cards=new List<Border>();
   void Show(int i){
    if(i<0||i>=versions.Count)return;
    index=i;up.IsEnabled=i>0;down.IsEnabled=i+1<versions.Count;
    label.Text=$"TimePulse   {i+1} / {versions.Count}    ·    {versions[i]!["date"]}";
    for(int k=0;k<cards.Count;k++){
     int depth=k-i;var card=cards[k];
     card.Opacity=depth<0?0:1-.14*depth;
     card.Translation=new(16*depth,depth<0?-100:20*depth,0);
     card.Scale=new(1-.036f*depth,1-.036f*depth,1);
    }
   }
   up.Click+=(_,_)=>Show(index-1);down.Click+=(_,_)=>Show(index+1);
   root.PointerWheelChanged+=(_,e)=>{Show(index-Math.Sign(e.GetCurrentPoint(root).Properties.MouseWheelDelta));e.Handled=true;};
   restore.Click+=async(_,_)=>{await Send(Command("editor-revert",value:JsonValue.Create(index)));win.Close();};
   up.IsEnabled=down.IsEnabled=restore.IsEnabled=versions.Count>0;
   foreach(var row in versions){
    UIElement child=new TextBlock{Text=$"{row!["count"]} objetos",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    if(row["image"] is JsonNode image){
     using var stream=new MemoryStream(Convert.FromBase64String(image.GetValue<string>()));
     var bitmap=new BitmapImage();bitmap.SetSource(stream.AsRandomAccessStream());
     child=new Image{Source=bitmap,Stretch=Stretch.Uniform};
    }
    var card=new Border{Child=child,CornerRadius=new CornerRadius(10),Background=Brush("#090B10"),BorderBrush=Brush("#8392AE"),BorderThickness=new Thickness(1),
     TranslationTransition=new(){Duration=TimeSpan.FromMilliseconds(320)},ScaleTransition=new(){Duration=TimeSpan.FromMilliseconds(320)},OpacityTransition=new(){Duration=TimeSpan.FromMilliseconds(220)}};
    cards.Add(card);stack.Children.Insert(0,card);
   }
   Show(0);win.Activate();
  }catch(Exception e){timeline?.Close();Error(e.Message);}
 }
}
