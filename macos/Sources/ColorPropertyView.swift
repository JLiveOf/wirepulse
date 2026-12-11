import SwiftUI
import AppKit

struct GradientEditorView: View {
 @Binding var gradient: GradientSpec
 let start: String
 var gesture: (Bool)->Void = {_ in}
 var alwaysGradient=false
 var inline=false
 @State private var selected = 0
 private var points: [GradientPoint] {
  if let stops = gradient.stops, stops.count >= 2 {return stops}
  return gradient.palette(start)
 }
 private var index: Int {min(selected,points.count-1)}
 private func update(_ change: (inout GradientPoint)->Void) {
  var next = points
  change(&next[index])
  gradient.stops = next
 }
 var body: some View {
  if inline {
   VStack(alignment:.leading,spacing:8) {
    Text(L10n.text("Gradiente")).font(.headline)
    controls
   }
  } else {
   DisclosureGroup(L10n.text("Gradiente")) { controls }
  }
 }
 @ViewBuilder private var controls:some View {
   if !alwaysGradient {Toggle(L10n.text("Activar gradiente"),isOn:$gradient.enabled)}
   if gradient.enabled || alwaysGradient || inline {
    VStack(alignment:.leading,spacing:8) {
    GeometryReader { geometry in
     let width = max(1,geometry.size.width-16)
     ZStack(alignment:.leading) {
      LinearGradient(stops:gradient.palette(start).map {
       .init(color:Color(nsColor:NSColor(hex:$0.color)),location:$0.offset)
      },startPoint:.leading,endPoint:.trailing).frame(height:12)
      ForEach(points.indices,id:\.self) { i in
       Circle().fill(Color(nsColor:NSColor(hex:points[i].color)))
        .overlay(Circle().stroke(i == index ? Color.primary : .secondary,lineWidth:i == index ? 3 : 1))
        .frame(width:16,height:16).offset(x:points[i].offset*width)
        .gesture(DragGesture(minimumDistance:0,coordinateSpace:.named("gradientBar"))
         .onChanged { event in
          if event.translation == .zero {gesture(true)}
          selected=i
          var next=points
          next[i].offset=min(1,max(0,(event.location.x-8)/width))
          gradient.stops=next
         }.onEnded {_ in gesture(false)})
      }
     }.coordinateSpace(name:"gradientBar")
    }.frame(height:20)
    HStack {
     ColorPicker(L10n.text("Color"),selection:Binding(get:{Color(nsColor:NSColor(hex:points[index].color))},set:{color in update {$0.color=NSColor(color).hex}}))
     Button("+"){var next=points;next.append(.init(offset:0.5,color:points[index].color));gradient.stops=next;selected=next.count-1}
     Button("−"){var next=points;next.remove(at:index);selected=min(index,next.count-1);gradient.stops=next}.disabled(points.count<=2)
    }
    Text(L10n.text("Dirección del gradiente"))
    HapticSlider(value:$gradient.angle,in:0...360,step:1,onEditingChanged:gesture)
    if !alwaysGradient {
     Toggle(L10n.text("Animar gradiente"),isOn:Binding(get:{gradient.animated ?? false},set:{gradient.animated=$0}))
     Group {
      Toggle(L10n.text("Desplazamiento lineal"),isOn:Binding(get:{gradient.linearMotion ?? false},set:{gradient.linearMotion=$0}))
      Toggle(L10n.text("Invertir animación"),isOn:Binding(get:{gradient.reverse ?? false},set:{gradient.reverse=$0}))
      Text(L10n.text("Velocidad de animación"))
      HapticSlider(value:Binding(get:{gradient.speed ?? 1},set:{gradient.speed=$0}),in:0.1...3,step:0.1,onEditingChanged:gesture)
     }.disabled(gradient.animated != true)
    }
    }.disabled(!gradient.enabled && !alwaysGradient)
   }
 }
}
struct ColorPropertyView:View {
 let title:String
 @Binding var color:String
 @Binding var gradient:GradientSpec
 var supportsOpacity=true
 var gesture:(Bool)->Void={_ in}
 var inlineGradient=false
 var body:some View{VStack(alignment:.leading){
  if gradient.enabled {Text(L10n.text(title))} else {
   ColorPicker(L10n.text(title),selection:Binding(get:{Color(nsColor:NSColor(hex:color))},set:{color=NSColor($0).hex}),supportsOpacity:supportsOpacity)
  }
  GradientEditorView(gradient:$gradient,start:color,gesture:gesture,inline:inlineGradient)
 }}
}
