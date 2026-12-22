import AppKit
import ImageIO
import UniformTypeIdentifiers
import ScreenCaptureKit
import AVFoundation

@MainActor enum ShareDesign {
    static func offer(_ config:Configuration,_ size:CGSize,cleanup:URL?=nil){
        let choice=NSAlert()
        choice.messageText="¿Para qué quieres el diseño?"
        choice.addButton(withTitle:"Cancelar")
        choice.addButton(withTitle:"Uso personal")
        choice.addButton(withTitle:"Comunidad")
        let answer=choice.runModal()
        guard answer == .alertSecondButtonReturn || answer == .alertThirdButtonReturn else{
            if let cleanup{try? FileManager.default.removeItem(at:cleanup)}
            return
        }
        let shared=answer == .alertThirdButtonReturn
        let copy=config.preview()
        var doc=copy.scene ?? SceneDocument.migrate(config,size)
        if shared{
            doc.items.removeAll{$0.kind=="text" || $0.kind=="widget" || ($0.isBackground && $0.backgroundMode=="desktop")}
            for i in doc.items.indices{
                let kind=doc.items[i].kind
                doc.items[i].id=UUID().uuidString;doc.items[i].name=kind;doc.items[i].text=""
            }
        }
        copy.scene=doc
        let files=Set((doc.items.filter{$0.carriesAsset}.map{$0.asset}+[copy.backgroundPath]).filter{!$0.isEmpty}.map{URL(fileURLWithPath:$0).lastPathComponent})
        let info=NSAlert()
        info.messageText="Revisa el contenido del diseño"
        info.informativeText=String(doc.items.count)+" objetos · "+String(files.count)+" recursos. "+files.sorted().joined(separator:", ") +
        "\nSin credenciales, ubicación de Gaia ni archivos de avatares. " +
        (shared ? "Se omiten nombres, textos, widgets y fondo del sistema. Los medios conservan su contenido y metadatos. Comprueba su privacidad y licencias. La vista previa omite avatar, letras, carátula y reproducción privada. Solo se captura la ventana de vista previa. Para Discord, comparte los archivos manualmente." : "Incluye los medios y las carpetas de los widgets. Guarda el archivo en un lugar privado.")
        let type=NSPopUpButton(frame:NSRect(x:0,y:0,width:280,height:30))
        type.addItems(withTitles:["Solo diseño","Captura PNG","GIF animado · 3 s","Vídeo MP4 · 3 s"])
        let fields=["Nombre","Descripción","Etiquetas separadas por comas"].map{label in
            let field=NSTextField(string:"");field.placeholderString=label;field.widthAnchor.constraint(equalToConstant:290).isActive=true;return field
        }
        let stack=NSStackView(views:fields);stack.orientation = .vertical
        if shared{stack.addArrangedSubview(type)}
        stack.frame=NSRect(x:0,y:0,width:300,height:shared ? 130 : 95)
        info.accessoryView=stack
        info.addButton(withTitle:"Cancelar");info.addButton(withTitle:shared ? "Tengo permiso para compartir" : "Continuar")
        let panel=NSSavePanel();panel.nameFieldStringValue="WirePulse.wirepulse"
        guard info.runModal() == .alertSecondButtonReturn,panel.runModal() == .OK,let url=panel.url,url.pathExtension.lowercased()=="wirepulse" else{
            if let cleanup{try? FileManager.default.removeItem(at:cleanup)}
            return
        }
        let metadata=zip(fields,[100,600,180]).map{field,limit in
            var value=field.stringValue
            while value.utf16.count>limit{value.removeLast()}
            return value
        }
        let mode=type.indexOfSelectedItem
        config.layoutTransferRunning=true
        Task{
            defer{
                config.layoutTransferRunning=false
                if let cleanup{try? FileManager.default.removeItem(at:cleanup)}
            }
            var saved=false
            do{
                try await Task.detached(priority:.userInitiated){try LayoutPackage.export(to:url,config:copy,size:size,community:shared,metadata:metadata)}.value
                saved=true
                if shared && mode>0{
                    var output=url.deletingPathExtension().appendingPathExtension(["","png","gif","mp4"][mode])
                    if FileManager.default.fileExists(atPath:output.path){
                        output=url.deletingLastPathComponent().appendingPathComponent(UUID().uuidString+"."+output.pathExtension)
                    }
                    try await preview(copy,size,output,mode)
                }
                NSWorkspace.shared.activateFileViewerSelecting([url])
            }catch{
                let alert=NSAlert(error:error)
                if saved{alert.messageText="Diseño guardado. No se pudo crear la vista previa."}
                alert.runModal()
            }
        }
    }

    static func preview(_ copy:Configuration,_ size:CGSize,_ output:URL,_ mode:Int) async throws {
        copy.sharing=true
        copy.scene?.items.removeAll{["avatar","lyrics","card"].contains($0.kind) || ($0.isBackground && $0.backgroundMode=="cover")}
        let ratio=size.width/max(1,size.height)
        let span:CGFloat=mode==1 ? 1280 : 480
        let w=max(2,2*Int(span*min(1,ratio)/2)),h=max(2,2*Int(span/max(1,ratio)/2))
        let rect=CGRect(x:0,y:0,width:w,height:h)
        let scene=SceneRoot(frame:rect,config:copy,audio:SystemAudio(),media:NowPlaying())
        let window=NSWindow(contentRect:rect,styleMask:.borderless,backing:.buffered,defer:false)
        window.isReleasedWhenClosed=false;window.hasShadow=false
        window.backgroundColor=copy.color("backgroundcolor")
        window.contentView=scene;window.center();window.orderFront(nil)
        defer{scene.pause(true);window.close()}
        try await Task.sleep(nanoseconds:800_000_000)
        let content=try await SCShareableContent.excludingDesktopWindows(true,onScreenWindowsOnly:true)
        guard let own=content.windows.first(where:{Int($0.windowID)==window.windowNumber && $0.owningApplication?.processID==ProcessInfo.processInfo.processIdentifier})
        else{throw SceneAssets.failure("No se pudo aislar la vista previa.")}
        let filter=SCContentFilter(desktopIndependentWindow:own)
        let options=SCStreamConfiguration()
        options.width=w;options.height=h;options.showsCursor=false;options.ignoreShadowsSingleWindow=true
        var frames=[CGImage]()
        for _ in 0..<(mode==1 ? 1:30){
            frames.append(try await SCScreenshotManager.captureImage(contentFilter:filter,configuration:options))
            if mode != 1{try await Task.sleep(nanoseconds:100_000_000)}
        }
        let temp=output.deletingLastPathComponent().appendingPathComponent(UUID().uuidString+"."+output.pathExtension)
        defer{try? FileManager.default.removeItem(at:temp)}
        if mode==3{try await movie(frames,w,h,temp)}
        else{
            let type=mode==1 ? UTType.png : UTType.gif
            guard let dest=CGImageDestinationCreateWithURL(temp as CFURL,type.identifier as CFString,frames.count,nil) else{throw SceneAssets.failure("No se pudo crear la captura.")}
            if mode==2{CGImageDestinationSetProperties(dest,[kCGImagePropertyGIFDictionary:[kCGImagePropertyGIFLoopCount:0]] as CFDictionary)}
            for image in frames{
                CGImageDestinationAddImage(dest,image,mode==2 ? [kCGImagePropertyGIFDictionary:[kCGImagePropertyGIFDelayTime:0.1]] as CFDictionary : nil)
            }
            guard CGImageDestinationFinalize(dest) else{throw SceneAssets.failure("No se pudo guardar la vista previa.")}
        }
        try FileManager.default.moveItem(at:temp,to:output)
    }
    static func movie(_ frames:[CGImage],_ w:Int,_ h:Int,_ url:URL)async throws{
        let writer=try AVAssetWriter(outputURL:url,fileType:.mp4)
        let input=AVAssetWriterInput(mediaType:.video,outputSettings:[AVVideoCodecKey:AVVideoCodecType.h264,AVVideoWidthKey:w,AVVideoHeightKey:h])
        let adapter=AVAssetWriterInputPixelBufferAdaptor(assetWriterInput:input,sourcePixelBufferAttributes:[kCVPixelBufferPixelFormatTypeKey as String:kCVPixelFormatType_32BGRA,kCVPixelBufferWidthKey as String:w,kCVPixelBufferHeightKey as String:h])
        guard writer.canAdd(input) else{throw SceneAssets.failure("Codificador no disponible.")}
        writer.add(input)
        guard writer.startWriting() else{throw SceneAssets.failure("No se pudo iniciar el vídeo.")}
        writer.startSession(atSourceTime:.zero)
        defer{if writer.status == .writing{writer.cancelWriting()}}
        for (i,image) in frames.enumerated(){
            let deadline=Date().addingTimeInterval(5)
            while !input.isReadyForMoreMediaData{
                guard Date()<deadline,writer.status == .writing else{throw SceneAssets.failure("El codificador no responde.")}
                try await Task.sleep(nanoseconds:10_000_000)
            }
            var pixel:CVPixelBuffer?
            guard let pool=adapter.pixelBufferPool,CVPixelBufferPoolCreatePixelBuffer(nil,pool,&pixel)==kCVReturnSuccess,let pixel else{throw SceneAssets.failure("No se pudo preparar el vídeo.")}
            CVPixelBufferLockBaseAddress(pixel,[])
            let ctx=CGContext(data:CVPixelBufferGetBaseAddress(pixel),width:w,height:h,bitsPerComponent:8,bytesPerRow:CVPixelBufferGetBytesPerRow(pixel),space:CGColorSpaceCreateDeviceRGB(),bitmapInfo:CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
            ctx?.draw(image,in:CGRect(x:0,y:0,width:w,height:h))
            CVPixelBufferUnlockBaseAddress(pixel,[])
            guard ctx != nil,adapter.append(pixel,withPresentationTime:CMTime(value:Int64(i),timescale:10)) else{throw SceneAssets.failure("No se pudo escribir el vídeo.")}
        }
        input.markAsFinished()
        await writer.finishWriting()
        guard writer.status == .completed else{throw SceneAssets.failure("Vídeo incompleto.")}
    }
}
