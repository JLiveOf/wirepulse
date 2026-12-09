using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System.Text.Json.Nodes;
using Windows.Foundation;
using Windows.UI;

namespace WirePulse.WindowsSettings;

internal static class GradientControls
{
 public static UIElement Create(JsonObject? initial,Func<XamlRoot?> root,Action<JsonObject,string?> set,Action<string> error,string start="#ffffff",bool palette=false,Action<bool>? gradientState=null,bool inline=false)
 {
  var value=initial?.DeepClone().AsObject()??new JsonObject{["enabled"]=palette,["end"]="#007aff",["angle"]=0d};
  var points=(value["stops"] as JsonArray)?.OfType<JsonObject>().Select(p=>(Offset:p["offset"]!.GetValue<double>(),Ink:p["color"]!.GetValue<string>())).ToList()??[];
  if(points.Count<2)points=[(0,start),(1,value["end"]?.GetValue<string>()??"#007aff")];
  int selected=0;
  const double padding=10;
  string? gesture=null;
  bool dragging=false;
  var rows=new StackPanel{Spacing=8};
  if(inline){rows.Name="ObjectGradientControls";rows.Children.Add(new TextBlock{Text=L10n.Text("Gradiente")});}
  var toggle=new ToggleSwitch{Header=L10n.Text("Activar gradiente"),IsOn=palette||value["enabled"]?.GetValue<bool>()==true};
  if(!palette)rows.Children.Add(toggle);
  var track=new Canvas{Height=28};
  var bar=new Border{Height=28,CornerRadius=new CornerRadius(10)};
  var surface=new Grid{Height=28};surface.Children.Add(bar);surface.Children.Add(track);
  rows.Children.Add(surface);
  var tools=new StackPanel{Spacing=6,Orientation=Orientation.Horizontal};
  var add=new Button{Content="+"};
  var remove=new Button{Content="−"};
  var color=new Button{Content=L10n.Text("Elegir color…")};
  ToolTipService.SetToolTip(add,L10n.Text("Añadir punto de color"));
  ToolTipService.SetToolTip(remove,L10n.Text("Eliminar punto de color"));
  tools.Children.Add(add);tools.Children.Add(remove);tools.Children.Add(color);rows.Children.Add(tools);
  var angle=new WheelSafeSlider{Minimum=0,Maximum=360,StepFrequency=1,Value=((value["angle"]?.GetValue<double>()??0)+360)%360};
  if(!palette){rows.Children.Add(new TextBlock{Text=L10n.Text("Dirección del gradiente")});rows.Children.Add(angle);}
  var animate=new ToggleSwitch{Header=L10n.Text("Animar gradiente"),IsOn=value["animated"]?.GetValue<bool>()??false};
  var linear=new ToggleSwitch{Header=L10n.Text("Desplazamiento lineal"),IsOn=value["linearMotion"]?.GetValue<bool>()??false};
  var reverse=new ToggleSwitch{Header=L10n.Text("Invertir animación"),IsOn=value["reverse"]?.GetValue<bool>()??false};
  var speed=new WheelSafeSlider{Minimum=.1,Maximum=3,StepFrequency=.1,Value=value["speed"]?.GetValue<double>()??1};
  Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(angle,L10n.Text("Dirección del gradiente"));
  Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(speed,L10n.Text("Velocidad de animación"));
  if(!palette){rows.Children.Add(animate);rows.Children.Add(linear);rows.Children.Add(reverse);rows.Children.Add(new TextBlock{Text=L10n.Text("Velocidad de animación")});rows.Children.Add(speed);}
  animate.Toggled+=(_,_)=>{value["animated"]=animate.IsOn;Send();};
  linear.Toggled+=(_,_)=>{value["linearMotion"]=linear.IsOn;Send();};
  reverse.Toggled+=(_,_)=>{value["reverse"]=reverse.IsOn;Send();};
  speed.AddHandler(UIElement.PointerPressedEvent,new PointerEventHandler((_,_)=>gesture=Guid.NewGuid().ToString("N")),true);
  speed.AddHandler(UIElement.PointerReleasedEvent,new PointerEventHandler((_,_)=>gesture=null),true);
  speed.PointerCaptureLost+=(_,_)=>gesture=null;
  speed.ValueChanged+=(_,_)=>{value["speed"]=speed.Value;Send();};
  double X(double offset)=>padding+offset*Math.Max(1,surface.ActualWidth-2*padding);
  double Offset(double x)=>Math.Clamp((x-padding)/Math.Max(1,surface.ActualWidth-2*padding),0,1);
  void Refresh(){
   gradientState?.Invoke(toggle.IsOn);
   var ramp=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
   foreach(var p in points.OrderBy(p=>p.Offset))ramp.GradientStops.Add(new GradientStop{Offset=p.Offset,Color=Parse(p.Ink)});
   bar.Background=ramp;
   track.Children.Clear();
   for(int i=0;i<points.Count;i++)if(i!=selected)Draw(i);
   Draw(selected);
   add.IsEnabled=color.IsEnabled=angle.IsEnabled=toggle.IsOn;remove.IsEnabled=toggle.IsOn&&points.Count>2;
   animate.IsEnabled=toggle.IsOn;
   linear.IsEnabled=reverse.IsEnabled=speed.IsEnabled=toggle.IsOn&&animate.IsOn;
   surface.Opacity=toggle.IsOn?1:.55;
  }
  void Draw(int i){
   var dot=new Ellipse{Width=14,Height=14,StrokeThickness=i==selected?2.5:1,Stroke=new SolidColorBrush(Color.FromArgb(255,255,255,255)),Fill=new SolidColorBrush(Parse(points[i].Ink)),IsHitTestVisible=false};
   Canvas.SetLeft(dot,X(points[i].Offset)-7);Canvas.SetTop(dot,7);track.Children.Add(dot);
  }
  void Send(bool changed=false){
   if(changed)value["stops"]=new JsonArray(points.OrderBy(p=>p.Offset).Select(p=>(JsonNode)new JsonObject{["offset"]=p.Offset,["color"]=p.Ink}).ToArray());
   set(value.DeepClone().AsObject(),gesture);Refresh();
  }
  surface.SizeChanged+=(_,_)=>Refresh();
  surface.PointerPressed+=(_,e)=>{
   if(!toggle.IsOn||!e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed)return;
   double x=e.GetCurrentPoint(surface).Position.X;
   int near=Enumerable.Range(0,points.Count).OrderBy(i=>Math.Abs(X(points[i].Offset)-x)).ThenBy(i=>i==selected?0:1).First();
   gesture=Guid.NewGuid().ToString("N");
   if(Math.Abs(X(points[near].Offset)-x)<=8){selected=near;Refresh();}
   else{points.Add((Offset(x),points[selected].Ink));selected=points.Count-1;Send(true);}
   dragging=surface.CapturePointer(e.Pointer);e.Handled=true;
  };
  surface.PointerMoved+=(_,e)=>{if(dragging){points[selected]=(Offset(e.GetCurrentPoint(surface).Position.X),points[selected].Ink);Send(true);}};
  surface.PointerReleased+=(_,e)=>surface.ReleasePointerCapture(e.Pointer);
  surface.PointerCaptureLost+=(_,_)=>{dragging=false;gesture=null;};
  add.Click+=(_,_)=>{var ordered=points.OrderBy(p=>p.Offset).ToArray();int gap=Enumerable.Range(1,ordered.Length-1).MaxBy(i=>ordered[i].Offset-ordered[i-1].Offset);points.Add(((ordered[gap].Offset+ordered[gap-1].Offset)/2,points[selected].Ink));selected=points.Count-1;Send(true);};
  remove.Click+=(_,_)=>{if(points.Count<=2)return;points.RemoveAt(selected);selected=Math.Min(selected,points.Count-1);Send(true);};
  color.Click+=async(_,_)=>{try{
   int index=selected;
   var picker=new ColorPicker{Color=Parse(points[index].Ink),IsAlphaEnabled=true,IsMoreButtonVisible=false};
   var dialog=new ContentDialog{Title=L10n.Text("Elegir color"),Content=picker,PrimaryButtonText=L10n.Text("Aplicar"),CloseButtonText=L10n.Text("Cancelar"),XamlRoot=root()};
   if(await dialog.ShowAsync()==ContentDialogResult.Primary){var c=picker.Color;points[index]=(points[index].Offset,$"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}");Send(true);}
  }catch(Exception ex){error(ex.Message);}};
  angle.AddHandler(UIElement.PointerPressedEvent,new PointerEventHandler((_,_)=>gesture=Guid.NewGuid().ToString("N")),true);
  angle.AddHandler(UIElement.PointerReleasedEvent,new PointerEventHandler((_,_)=>gesture=null),true);
  angle.PointerCaptureLost+=(_,_)=>gesture=null;
  angle.ValueChanged+=(_,_)=>{value["angle"]=angle.Value;Send();};
  toggle.Toggled+=(_,_)=>{value["enabled"]=toggle.IsOn;Send();};
  Refresh();
  return inline?rows:new Expander{Header=L10n.Text("Gradiente"),IsExpanded=palette,Content=rows,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 }
 static Color Parse(string value){
  var hex=value.TrimStart('#');
  if(hex.Length==6)hex="ff"+hex;
  return uint.TryParse(hex,System.Globalization.NumberStyles.HexNumber,null,out uint c)&&hex.Length==8
    ?Color.FromArgb((byte)(c>>24),(byte)(c>>16),(byte)(c>>8),(byte)c):Color.FromArgb(255,255,255,255);
 }
}
