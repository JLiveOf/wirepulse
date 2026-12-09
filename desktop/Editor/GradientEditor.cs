using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace WirePulse;

public static class GradientEditor
{
 public static Control Create(Window owner,Func<GradientSpec> get,Action<GradientSpec> set,Action? begin=null,string start="#ffffff",bool palette=false,Action<bool>? gradientState=null,bool inline=false)
 {
  var spec=get();
  var points=spec.PointsFor(start).ToList();
  int selected=0;
  var rows=new StackPanel{Spacing=8};
  if(inline)rows.Children.Add(new TextBlock{Text=L10n.Text("Gradiente")});
  var tools=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};
  var add=new Button{Content="+"};
  var remove=new Button{Content="−"};
  var color=new Button{Content=L10n.Text("Elegir color…")};
  ToolTip.SetTip(add,L10n.Text("Añadir punto de color"));
  ToolTip.SetTip(remove,L10n.Text("Eliminar punto de color"));
  tools.Children.Add(add);tools.Children.Add(remove);tools.Children.Add(color);
  var track=new StopTrack(points){Height=28};
  var enabled=new CheckBox{Content=L10n.Text("Activar gradiente"),IsChecked=palette||spec.Enabled};
  if(!palette)rows.Children.Add(enabled);
  rows.Children.Add(track);rows.Children.Add(tools);
  var angle=new WheelSafeSlider{Minimum=0,Maximum=360,Value=(spec.Angle+360)%360,SmallChange=1,TickFrequency=1};
  if(!palette){rows.Children.Add(new TextBlock{Text=L10n.Text("Dirección del gradiente")});rows.Children.Add(angle);}
  var animate=new CheckBox{Content=L10n.Text("Animar gradiente"),IsChecked=spec.Animated};
  var linear=new CheckBox{Content=L10n.Text("Desplazamiento lineal"),IsChecked=spec.LinearMotion};
  var reverse=new CheckBox{Content=L10n.Text("Invertir animación"),IsChecked=spec.Reverse};
  var speed=new WheelSafeSlider{Minimum=.1,Maximum=3,SmallChange=.1,TickFrequency=.1,Value=spec.Speed};
  if(!palette){rows.Children.Add(animate);rows.Children.Add(linear);rows.Children.Add(reverse);rows.Children.Add(new TextBlock{Text=L10n.Text("Velocidad de animación")});rows.Children.Add(speed);}
  bool gesture=false;
  void Update(bool changePoints=false)
  {
   if(changePoints)spec=spec with{Stops=points.OrderBy(p=>p.Offset).ToArray()};
   set(spec);
  }
  void Refresh(){
   gradientState?.Invoke(enabled.IsChecked==true);
   track.Selected=selected;
   track.IsEnabled=tools.IsEnabled=angle.IsEnabled=enabled.IsChecked==true;
   animate.IsEnabled=enabled.IsChecked==true;
   linear.IsEnabled=reverse.IsEnabled=speed.IsEnabled=animate.IsEnabled&&spec.Animated;
   remove.IsEnabled=points.Count>2;
   track.InvalidateVisual();
  }
  track.Picked+=(i,offset)=>{
   begin?.Invoke();
   if(i<0){points.Add(new(offset,points[selected].Color));i=points.Count-1;Update(true);}
   selected=i;Refresh();
  };
  track.Dragged+=offset=>{points[selected]=points[selected] with{Offset=offset};Update(true);Refresh();};
  add.Click+=(_,_)=>{begin?.Invoke();var ordered=points.OrderBy(p=>p.Offset).ToArray();int gap=Enumerable.Range(1,ordered.Length-1).MaxBy(i=>ordered[i].Offset-ordered[i-1].Offset);points.Add(new((ordered[gap].Offset+ordered[gap-1].Offset)/2,points[selected].Color));selected=points.Count-1;Update(true);Refresh();};
  remove.Click+=(_,_)=>{if(points.Count<=2)return;begin?.Invoke();points.RemoveAt(selected);selected=Math.Min(selected,points.Count-1);Update(true);Refresh();};
  color.Click+=async(_,_)=>{int index=selected;var choice=await ColorDialog.Show(owner,Color.Parse(points[index].Color));if(choice is{} ink){begin?.Invoke();points[index]=points[index] with{Color=ink.ToString()};Update(true);Refresh();}};
  angle.AddHandler(InputElement.PointerPressedEvent,(_,_)=>{begin?.Invoke();gesture=true;},Avalonia.Interactivity.RoutingStrategies.Tunnel);
  angle.AddHandler(InputElement.PointerReleasedEvent,(_,_)=>gesture=false,Avalonia.Interactivity.RoutingStrategies.Tunnel);
  angle.PointerCaptureLost+=(_,_)=>gesture=false;
  angle.ValueChanged+=(_,_)=>{if(!gesture)begin?.Invoke();spec=spec with{Angle=angle.Value};Update();};
  animate.IsCheckedChanged+=(_,_)=>{begin?.Invoke();spec=spec with{Animated=animate.IsChecked==true};Update();Refresh();};
  linear.IsCheckedChanged+=(_,_)=>{begin?.Invoke();spec=spec with{LinearMotion=linear.IsChecked==true};Update();};
  reverse.IsCheckedChanged+=(_,_)=>{begin?.Invoke();spec=spec with{Reverse=reverse.IsChecked==true};Update();};
  speed.AddHandler(InputElement.PointerPressedEvent,(_,_)=>{begin?.Invoke();gesture=true;},Avalonia.Interactivity.RoutingStrategies.Tunnel);
  speed.AddHandler(InputElement.PointerReleasedEvent,(_,_)=>gesture=false,Avalonia.Interactivity.RoutingStrategies.Tunnel);
  speed.PointerCaptureLost+=(_,_)=>gesture=false;
  speed.ValueChanged+=(_,_)=>{if(!gesture)begin?.Invoke();spec=spec with{Speed=speed.Value};Update();};
  enabled.IsCheckedChanged+=(_,_)=>{begin?.Invoke();spec=spec with{Enabled=enabled.IsChecked==true};Update();Refresh();};
  Refresh();
  return inline?rows:new Expander{Header=L10n.Text("Gradiente"),IsExpanded=palette,Content=rows,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 }

 sealed class StopTrack(List<GradientPoint> points):Control
 {
  const double Pad=10;
  public int Selected;
  public event Action<int,double>? Picked;
  public event Action<double>? Dragged;
  IPointer? pointer;
  double X(double offset)=>Pad+offset*Math.Max(1,Bounds.Width-2*Pad);
  double Value(double x)=>Math.Clamp((x-Pad)/Math.Max(1,Bounds.Width-2*Pad),0,1);

  public override void Render(DrawingContext c)
  {
   var ramp=new LinearGradientBrush{StartPoint=new RelativePoint(0,.5,RelativeUnit.Relative),EndPoint=new RelativePoint(1,.5,RelativeUnit.Relative)};
   foreach(var stop in points.OrderBy(p=>p.Offset))ramp.GradientStops.Add(new(Color.Parse(stop.Color),stop.Offset));
   c.DrawRectangle(ramp,null,new Rect(0,0,Bounds.Width,Bounds.Height),10,10);
   for(int i=0;i<points.Count;i++)if(i!=Selected)Draw(i);
   Draw(Selected);
   void Draw(int i)=>c.DrawEllipse(new SolidColorBrush(Color.Parse(points[i].Color)),new Pen(Brushes.White,i==Selected?2.5:1),new Point(X(points[i].Offset),Bounds.Height/2),7,7);
  }

  protected override void OnPointerPressed(PointerPressedEventArgs e)
  {
   if(!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)return;
   double x=e.GetPosition(this).X;
   int near=Enumerable.Range(0,points.Count).OrderBy(i=>Math.Abs(X(points[i].Offset)-x)).ThenBy(i=>i==Selected?0:1).First();
   Picked?.Invoke(Math.Abs(X(points[near].Offset)-x)<=8?near:-1,Value(x));
   pointer=e.Pointer;pointer.Capture(this);e.Handled=true;
  }
  protected override void OnPointerMoved(PointerEventArgs e){if(pointer==e.Pointer&&e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)Dragged?.Invoke(Value(e.GetPosition(this).X));}
  protected override void OnPointerReleased(PointerReleasedEventArgs e){if(pointer==e.Pointer)e.Pointer.Capture(null);}
  protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)=>pointer=null;
 }
}
