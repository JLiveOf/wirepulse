import AppKit
import ImageIO
import UniformTypeIdentifiers
import ScreenCaptureKit
import AVFoundation
import AVKit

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
        (shared ? "Se omiten nombres, textos, widgets y fondo del sistema. Los medios conservan su contenido y metadatos. Comprueba su privacidad y licencias. La vista previa muestra toda la escena de WirePulse, incluido el Mii, letras, carátulas y posibles datos privados. Para Discord, comparte los archivos manualmente." : "Incluye los medios y las carpetas de los widgets. Guarda el archivo en un lugar privado.")
        let type=NSPopUpButton(frame:NSRect(x:0,y:0,width:280,height:30))
        type.addItems(withTitles:["Solo diseño","Captura PNG","GIF animado · 3 s","Vídeo MP4 · 3 s"])
        let fields=["Nombre","Descripción","Etiquetas separadas por comas"].map{label in
            let field=NSTextField(string:"");field.placeholderString=label;field.widthAnchor.constraint(equalToConstant:290).isActive=true;return field
        }
        fields[0].stringValue=config.designTitle
        let stack=NSStackView(views:fields);stack.orientation = .vertical
        if shared{stack.addArrangedSubview(type)}
        stack.frame=NSRect(x:0,y:0,width:300,height:shared ? 130 : 95)
        info.accessoryView=stack
        info.addButton(withTitle:"Cancelar");info.addButton(withTitle:shared ? "Tengo permiso para compartir" : "Continuar")
        guard info.runModal() == .alertSecondButtonReturn else{return}
        let stem=fields[0].stringValue.replacingOccurrences(of:#"(?i)(\.wirepulse)+\s*$"#,with:"",options:.regularExpression)
            .replacingOccurrences(of:#"[\s\\/:*?"<>|\p{Cc}]+"#,with:"-",options:.regularExpression)
            .trimmingCharacters(in:CharacterSet(charactersIn:"-."))
        let panel=NSSavePanel();panel.nameFieldStringValue=(stem.isEmpty ? "WirePulse":stem)+".wirepulse"
        guard panel.runModal() == .OK,let url=panel.url,url.pathExtension.lowercased()=="wirepulse" else{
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
                var staged:URL?,destination:URL?
                defer{if let staged{try? FileManager.default.removeItem(at:staged)}}
                if shared && mode>0{
                    var output=url.deletingPathExtension().appendingPathExtension(["","png","gif","mp4"][mode])
                    if FileManager.default.fileExists(atPath:output.path){
                        output=url.deletingLastPathComponent().appendingPathComponent(UUID().uuidString+"."+output.pathExtension)
                    }
                    let temp=FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString+"."+output.pathExtension)
                    staged=temp;destination=output
                    try await preview(config,size,temp,mode)
                    let review=NSAlert();review.messageText="Revisa lo que vas a compartir"
                    let rect=CGRect(x:0,y:0,width:480,height:270)
                    let player=AVPlayer()
                    if mode==3{
                        let video=AVPlayerView(frame:rect);video.player=player
                        player.replaceCurrentItem(with:AVPlayerItem(url:temp));review.accessoryView=video;player.play()
                    }else{
                        let view=NSImageView(frame:rect);view.imageScaling = .scaleProportionallyUpOrDown;view.animates=true;view.image=NSImage(contentsOf:temp);review.accessoryView=view
                    }
                    review.addButton(withTitle:"Cancelar");review.addButton(withTitle:"Guardar")
                    let decision=review.runModal();player.pause()
                    guard decision == .alertSecondButtonReturn else{return}
                }
                try await Task.detached(priority:.userInitiated){try LayoutPackage.export(to:url,config:copy,size:size,community:shared,metadata:metadata)}.value
                saved=true
                config.designTitle=fields[0].stringValue
                if let staged,let destination{try FileManager.default.copyItem(at:staged,to:destination)}
                NSWorkspace.shared.activateFileViewerSelecting([url])
            }catch{
                let alert=NSAlert(error:error)
                if saved{alert.messageText="Diseño guardado. No se pudo crear la vista previa."}
                alert.runModal()
            }
        }
    }

    static func preview(_ copy:Configuration,_ size:CGSize,_ output:URL,_ mode:Int) async throws {
        guard let window=(NSApp.delegate as? AppDelegate)?.desktopWindow(copy) else{throw SceneAssets.failure("Cierra el editor y vuelve a intentarlo.")}
        let pixels=window.convertToBacking(window.contentView!.bounds)
        let w=Int(pixels.width),h=Int(pixels.height)
        let content=try await SCShareableContent.excludingDesktopWindows(false,onScreenWindowsOnly:true)
        guard let own=content.windows.first(where:{Int($0.windowID)==window.windowNumber && $0.owningApplication?.processID==ProcessInfo.processInfo.processIdentifier})
        else{throw SceneAssets.failure("No se pudo aislar la vista previa.")}
        let filter=SCContentFilter(desktopIndependentWindow:own)
        let options=SCStreamConfiguration()
        options.width=w;options.height=h;options.showsCursor=false;options.ignoreShadowsSingleWindow=true
        let temp=output.deletingLastPathComponent().appendingPathComponent(UUID().uuidString+"."+output.pathExtension)
        defer{try? FileManager.default.removeItem(at:temp)}
        func capture()async throws->CGImage{try await SCScreenshotManager.captureImage(contentFilter:filter,configuration:options)}
        if mode==3{try await movie(capture,w-w%2,h-h%2,temp)}
        else{
            let type=mode==1 ? UTType.png : UTType.gif
            guard let dest=CGImageDestinationCreateWithURL(temp as CFURL,type.identifier as CFString,(mode==1 ? 1:30),nil) else{throw SceneAssets.failure("No se pudo crear la captura.")}
            if mode==2{CGImageDestinationSetProperties(dest,[kCGImagePropertyGIFDictionary:[kCGImagePropertyGIFLoopCount:0]] as CFDictionary)}
            for _ in 0..<(mode==1 ? 1:30){
                let image=try await capture()
                if mode==2{try await Task.sleep(nanoseconds:90_000_000)}
                CGImageDestinationAddImage(dest,image,mode==2 ? [kCGImagePropertyGIFDictionary:[kCGImagePropertyGIFDelayTime:0.1]] as CFDictionary : nil)
            }
            guard CGImageDestinationFinalize(dest) else{throw SceneAssets.failure("No se pudo guardar la vista previa.")}
        }
        try FileManager.default.moveItem(at:temp,to:output)
    }
    static func movie(_ capture:() async throws->CGImage,_ w:Int,_ h:Int,_ url:URL)async throws{
        let writer=try AVAssetWriter(outputURL:url,fileType:.mp4)
        let input=AVAssetWriterInput(mediaType:.video,outputSettings:[AVVideoCodecKey:AVVideoCodecType.h264,AVVideoWidthKey:w,AVVideoHeightKey:h])
        let adapter=AVAssetWriterInputPixelBufferAdaptor(assetWriterInput:input,sourcePixelBufferAttributes:[kCVPixelBufferPixelFormatTypeKey as String:kCVPixelFormatType_32BGRA,kCVPixelBufferWidthKey as String:w,kCVPixelBufferHeightKey as String:h])
        guard writer.canAdd(input) else{throw SceneAssets.failure("Codificador no disponible.")}
        writer.add(input)
        guard writer.startWriting() else{throw SceneAssets.failure("No se pudo iniciar el vídeo.")}
        writer.startSession(atSourceTime:.zero)
        defer{if writer.status == .writing{writer.cancelWriting()}}
        let start=ProcessInfo.processInfo.systemUptime
        for i in 0..<90{
            let image=try await capture()
            let elapsed=ProcessInfo.processInfo.systemUptime-start
            if elapsed>=3 && i>0{break}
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
            guard ctx != nil,adapter.append(pixel,withPresentationTime:CMTime(seconds:i==0 ? 0:elapsed,preferredTimescale:600)) else{throw SceneAssets.failure("No se pudo escribir el vídeo.")}
            try await Task.sleep(nanoseconds:24_000_000)
        }
        writer.endSession(atSourceTime:CMTime(seconds:3,preferredTimescale:600))
        input.markAsFinished()
        await writer.finishWriting()
        guard writer.status == .completed else{throw SceneAssets.failure("Vídeo incompleto.")}
    }
}
