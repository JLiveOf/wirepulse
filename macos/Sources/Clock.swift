import AppKit
import SwiftUI

struct ClockOverlay:View {
 @ObservedObject var config:Configuration
 static func text(_ date:Date,hours24:Bool,seconds:Bool=false)->String{let formatter=DateFormatter();formatter.locale=Locale(identifier:"en_US_POSIX");formatter.dateFormat=(hours24 ? "HH:mm":"hh:mm") + (seconds ? ":ss":"") + (hours24 ? "":" a");return formatter.string(from:date)}
 var body:some View{GeometryReader{g in if config.on("clockshow"){TimelineView(.periodic(from:.now,by:1)){context in
  let value=Self.text(context.date,hours24:config.on("clock24"),seconds:config.on("clockseconds")),size=config.n("clocksize")
  let baseFont=config.clockFont=="System" ? NSFont.systemFont(ofSize:size):NSFont(name:config.clockFont,size:size) ?? NSFont.systemFont(ofSize:size)
  let blink = config.on("clockblink") && Calendar.current.component(.second, from: context.date) % 2 == 1
  let row=HStack(spacing:0){ForEach(Array(value.enumerated()),id: \.offset){_,character in
   Text(String(character)).opacity(blink && character == ":" ? 0 : 1)
  }}
  let width=value.reduce(CGFloat.zero){ $0 + ceil((String($1) as NSString).size(withAttributes:[.font:baseFont]).width) }
  let height=ceil(baseFont.ascender-baseFont.descender+baseFont.leading)
  let scale=min(1,max(0,g.size.width-2)/max(1,width),max(0,g.size.height-2)/max(1,height))
  let font=NSFont(descriptor:baseFont.fontDescriptor,size:max(1,size*scale)) ?? baseFont
  let measured=CGSize(width:width*scale,height:height*scale)
  let x=max(measured.width/2,min(g.size.width-measured.width/2,g.size.width*config.n("clockX")/100))
  let y=max(measured.height/2,min(g.size.height-measured.height/2,g.size.height*config.n("clockY")/100))
  let glyphs=row.font(Font(font)).fixedSize()
  glyphs.hidden().overlay {
   // Only the paint changes between seconds. Keep glyph measurement off the animation clock.
   if !config.paused && config.gradient("clockcolor").isMoving {
    TimelineView(.periodic(from:.now,by:1.0/30)) { _ in
     Rectangle().fill(config.paint("clockcolor"))
    }.mask { glyphs }
   } else {
    Rectangle().fill(config.paint("clockcolor")).mask { glyphs }
   }
  }.accessibilityElement(children:.ignore).accessibilityLabel(value).position(x:x,y:y)
 }}}.allowsHitTesting(false)}
}
