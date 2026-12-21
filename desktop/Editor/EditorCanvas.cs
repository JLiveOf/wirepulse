using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
namespace WirePulse;

public sealed class EditorCanvas:Control {
 static readonly Pen outlinePen = new Pen(new SolidColorBrush(Color.FromArgb(153, 211, 211, 211)), 1, dashStyle: DashStyle.Dash);
 readonly Func<SceneDocument> document;
 string? selectedId,exclusiveId;
 public string? SelectedId{get=>selectedId;set{if(selectedId!=value)exclusiveId=null;selectedId=value;}}
 bool Exclusive=>exclusiveId!=null&&Selected is {Locked:false,Visible:true,IsBackground:false};
 internal bool ResizeExclusive(double factor)
 {
  if(!Exclusive||Selected is not {} item)return false;
  if(!double.IsFinite(factor)||factor<=0)return true;
  var rect=item.Bounds(Bounds.Size);
  if(rect.Width<=0||rect.Height<=0)return true;
  var minimum=Math.Min(1,16/Math.Min(rect.Width,rect.Height));
  var maximum=Math.Max(1,Math.Min(2*Bounds.Width/rect.Width,2*Bounds.Height/rect.Height));
  factor=Math.Clamp(factor,minimum,maximum);
  if(Math.Abs(factor-1)<0.0001)return true;
  DragStarted?.Invoke();
  var width=rect.Width*factor;
  var height=rect.Height*factor;
  item.SetBounds(new Rect(rect.Center.X-width/2,rect.Center.Y-height/2,width,height),Bounds.Size);
  Changed?.Invoke();
  DragEnded?.Invoke();
  InvalidateVisual();
  return true;
 }
 protected override void OnKeyDown(KeyEventArgs e)
 {
  if(e.Key==Key.Escape&&exclusiveId!=null){exclusiveId=null;InvalidateVisual();e.Handled=true;return;}
  base.OnKeyDown(e);
 }public bool Snapping{get;set;}=true;public event Action? Changed;public event Action? SelectionChanged;public event Action? DragStarted;public event Action? DragEnded;
 Matrix viewTransform=Matrix.Identity;
 Rect? WorkArea(){
  if(TopLevel.GetTopLevel(this) is not Window window || window.Screens.ScreenFromWindow(window) is not {} screen)return null;
  var b=screen.Bounds;var w=screen.WorkingArea;
  if(b.Width<=0||b.Height<=0||w.Width<=0||w.Height<=0)return null;
  double x=Bounds.Width/b.Width,y=Bounds.Height/b.Height;
  return new Rect((w.X-b.X)*x,(w.Y-b.Y)*y,w.Width*x,w.Height*y);
 }
 Rect VisibleDesktop=>new(-viewTransform.M31/viewTransform.M11,-viewTransform.M32/viewTransform.M22,
   Bounds.Width/viewTransform.M11,Bounds.Height/viewTransform.M22);
 Point DesktopPoint(PointerEventArgs e)
 {
  var p=e.GetPosition(this);
  return new Point((p.X-viewTransform.M31)/viewTransform.M11,(p.Y-viewTransform.M32)/viewTransform.M22);
 }
 internal void SetViewport(Matrix transform){viewTransform=transform;InvalidateVisual();}
 const int MoveHandle=-1, RotateHandle=-2;
 double initialRotation, startAngle;
 Point start;Rect initial;int handle=MoveHandle;bool dragging;double? vertical,horizontal;
 public EditorCanvas(Func<SceneDocument> document){this.document=document;Focusable=true;ClipToBounds=true;Cursor=new Cursor(StandardCursorType.Arrow);}
 static double Distance(Point a,Point b)=>Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
 static double Angle(Point center,Point point)=>Math.Atan2(point.Y-center.Y,point.X-center.X)*180/Math.PI;
 (Point Anchor, Point Handle) RotationGrip(Rect rect,double rotation){
  var viewport=new Rect(Bounds.Size).Deflate(8);
  foreach(var direction in new[]{new Vector(0,-1),new Vector(0,1),new Vector(1,0),new Vector(-1,0)}){
   var edge=rect.Center+new Vector(direction.X*rect.Width/2,direction.Y*rect.Height/2);
   var anchor=SceneGeometry.Rotate(edge,rect.Center,rotation);
   var grip=SceneGeometry.Rotate(edge+direction*23,rect.Center,rotation);
   if(viewport.Contains(grip))return (anchor,grip);
  }
  var top=SceneGeometry.Rotate(new Point(rect.Center.X,rect.Y),rect.Center,rotation);
  return (top,SceneGeometry.Rotate(new Point(rect.Center.X,rect.Y-23),rect.Center,rotation));
 }
 SceneItem? Selected=>document().Items.FirstOrDefault(x=>x.Id==SelectedId);
 protected override void OnPointerPressed(PointerPressedEventArgs e){var press=e.GetCurrentPoint(this).Properties.PointerUpdateKind;
  bool exclusiveClick=OperatingSystem.IsWindows() && press==PointerUpdateKind.RightButtonPressed;
  if(!exclusiveClick && press!=PointerUpdateKind.LeftButtonPressed)return;
  Focus();
  Point point=DesktopPoint(e);
  var hit=document().Items.LastOrDefault(x=>x.Visible&&!x.Locked&&!x.IsBackground&&SceneGeometry.Contains(x.Bounds(Bounds.Size),x.Rotation,point));
  if(exclusiveClick){
   // Respect z-order, including a locked item that covers an unlocked item.
   hit=document().Items.LastOrDefault(x=>x.Visible&&!x.IsBackground&&SceneGeometry.Contains(x.Bounds(Bounds.Size),x.Rotation,point));
   bool toggle=hit is { Locked:false } && SelectedId==hit.Id && !Exclusive;
   SelectedId=hit?.Id;
   exclusiveId=toggle ? hit!.Id : null;
   SelectionChanged?.Invoke();InvalidateVisual();e.Handled=true;return;
  }
  if(!OperatingSystem.IsWindows()&&e.ClickCount==2&&hit!=null){
   bool leave=exclusiveId==hit.Id;
   SelectedId=hit.Id;exclusiveId=leave?null:hit.Id;
   SelectionChanged?.Invoke();InvalidateVisual();e.Handled=true;return;
  }
  var selected=Selected;handle=MoveHandle;if(selected is{Visible:true,Locked:false,IsBackground:false}){
  var rect=selected.Bounds(Bounds.Size);
  if(Distance(RotationGrip(rect,selected.Rotation).Handle,point)<10)handle=RotateHandle;
  else{var handles=SceneGeometry.Handles(rect);for(int i=0;i<handles.Length;i++)if(Distance(SceneGeometry.Rotate(handles[i],rect.Center,selected.Rotation),point)<11){handle=i;break;}}
 }
  if(handle==MoveHandle){if(Exclusive&&hit?.Id!=exclusiveId){e.Handled=true;return;}selected=hit;SelectedId=selected?.Id;SelectionChanged?.Invoke();}if(selected==null||selected.Locked||selected.IsBackground){InvalidateVisual();return;}start=point;initial=selected.Bounds(Bounds.Size);initialRotation=selected.Rotation;startAngle=Angle(initial.Center,point);dragging=true;DragStarted?.Invoke();e.Pointer.Capture(this);e.Handled=true;InvalidateVisual();}
 protected override void OnPointerMoved(PointerEventArgs e){var point=DesktopPoint(e);if(dragging&&Selected is{} item){var delta=point-start;if(handle==RotateHandle){
   if(Distance(initial.Center,point)>1){
    var angle=Math.IEEERemainder(initialRotation+Angle(initial.Center,point)-startAngle,360);
    var nearest=Math.Round(angle/15)*15;
    item.Rotation=Snapping&&!e.KeyModifiers.HasFlag(KeyModifiers.Alt)&&Math.Abs(nearest-angle)<=4?nearest:angle;
   }
   vertical=horizontal=null;
  }else if(handle>=0){item.SetBounds(SceneGeometry.ResizeRotated(initial,delta,handle,item.KeepAspect&&!e.KeyModifiers.HasFlag(KeyModifiers.Alt),item.Rotation),Bounds.Size);vertical=horizontal=null;}else{var others=document().Items.Where(x=>x.Id!=item.Id&&x.Visible).Select(x=>x.Bounds(Bounds.Size));var snap=SceneGeometry.Move(initial,delta,Bounds.Size,others,Snapping&&!e.KeyModifiers.HasFlag(KeyModifiers.Alt),VisibleDesktop,WorkArea());item.SetBounds(snap.Rect,Bounds.Size);vertical=snap.Vertical;horizontal=snap.Horizontal;}Changed?.Invoke();InvalidateVisual();e.Handled=true;return;}
  if(Selected is{Visible:true,Locked:false,IsBackground:false} rotate&&Distance(RotationGrip(rotate.Bounds(Bounds.Size),rotate.Rotation).Handle,point)<10){Cursor=new Cursor(StandardCursorType.Cross);return;}
  bool resize=Selected is{Visible:true,Locked:false,IsBackground:false} chosen&&SceneGeometry.Handles(chosen.Bounds(Bounds.Size)).Any(p=>Distance(SceneGeometry.Rotate(p,chosen.Bounds(Bounds.Size).Center,chosen.Rotation),point)<11);Cursor=new Cursor(resize?StandardCursorType.SizeAll:document().Items.Any(x=>x.Visible&&!x.Locked&&SceneGeometry.Contains(x.Bounds(Bounds.Size),x.Rotation,point))?StandardCursorType.Hand:StandardCursorType.Arrow);}
 protected override void OnPointerReleased(PointerReleasedEventArgs e){if(!dragging)return;dragging=false;e.Pointer.Capture(null);vertical=horizontal=null;DragEnded?.Invoke();InvalidateVisual();}
 protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e){if(dragging){dragging=false;vertical=horizontal=null;DragEnded?.Invoke();InvalidateVisual();}}
 public override void Render(DrawingContext c){c.FillRectangle(Brushes.Transparent,new Rect(Bounds.Size));using var transform=c.PushTransform(viewTransform);
  foreach (var sceneItem in document().Items.Where(x => !x.IsBackground && x.Visible && x.Id != SelectedId)) {
   var objectRect = sceneItem.Bounds(Bounds.Size);
   var footprint = SceneGeometry.WorldBounds(objectRect, sceneItem.Rotation);
   if (!footprint.Inflate(1).Intersects(VisibleDesktop)) continue;
   var objectPen = outlinePen;
   var vertices = new[] { objectRect.TopLeft, objectRect.TopRight, objectRect.BottomRight, objectRect.BottomLeft }
    .Select(p => SceneGeometry.Rotate(p, objectRect.Center, sceneItem.Rotation)).ToArray();
   for (int i = 0; i < vertices.Length; i++) c.DrawLine(objectPen, vertices[i], vertices[(i + 1) % vertices.Length]);
  }
if(vertical.HasValue)c.DrawLine(new Pen(Brushes.DeepSkyBlue,1),new Point(vertical.Value,0),new Point(vertical.Value,Bounds.Height));if(horizontal.HasValue)c.DrawLine(new Pen(Brushes.DeepSkyBlue,1),new Point(0,horizontal.Value),new Point(Bounds.Width,horizontal.Value));if(Selected is not{} item||!item.Visible)return;Rect rect=item.Bounds(Bounds.Size);var accent=item.Locked||Exclusive?Brushes.Orange:Brushes.DeepSkyBlue;var pen=new Pen(accent,2);var corners=new[]{rect.TopLeft,rect.TopRight,rect.BottomRight,rect.BottomLeft}.Select(p=>SceneGeometry.Rotate(p,rect.Center,item.Rotation)).ToArray();for(int i=0;i<4;i++)c.DrawLine(pen,corners[i],corners[(i+1)%4]);if(!item.Locked&&!item.IsBackground){
  foreach(var p in SceneGeometry.Handles(rect).Select(p=>SceneGeometry.Rotate(p,rect.Center,item.Rotation)))c.DrawRectangle(Brushes.White,pen,new Rect(p.X-4,p.Y-4,8,8),2,2);
  var (anchor,grip)=RotationGrip(rect,item.Rotation);
  c.DrawLine(pen,anchor,grip);
  c.DrawEllipse(accent,new Pen(Brushes.White,1.5),grip,6,6);
 }var name=new FormattedText(item.Name+(item.Locked?L10n.Text(" · bloqueado"):""),System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,Typeface.Default,13,Brushes.White);double y=Math.Clamp(SceneGeometry.WorldBounds(rect,item.Rotation).Bottom+9,4,Math.Max(4,Bounds.Height-27)),x=Math.Clamp(rect.X,4,Math.Max(4,Bounds.Width-name.Width-16));c.DrawRectangle(new SolidColorBrush(Color.Parse("#ee15364d")),null,new Rect(x,y,name.Width+14,24),4,4);c.DrawText(name,new Point(x+7,y+3));}
}
