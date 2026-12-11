import AppKit

enum EditorDisplayTest {
    static func run() throws {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        let screens = NSScreen.screens
        guard let primary = screens.first, let secondary = screens.dropFirst().first else {
            throw failure("Connect a second display before starting the editor test.")
        }
        let source = Configuration(profile: UUID().uuidString, persistent: false)
        let destination = Configuration(profile: UUID().uuidString, persistent: false)
        var object = SceneDocument.make("text", source, primary.frame.size)
        object.text = "WirePulse monitor test"
        source.scene = SceneDocument(items: [object])
        destination.scene = SceneDocument()
        let audio = SystemAudio(), media = NowPlaying()
        let editor = SceneEditorWindow(screen: primary, config: source, audio: audio, media: media)
        let target = displayKey(secondary)
        guard let display = (secondary.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.uint32Value else {
            throw failure("Cannot identify the secondary display.")
        }
        defer { editor.close() }
        editor.model.setTransferTarget(target,screen:secondary,profile:destination)
        editor.makeKeyAndOrderFront(nil)
        editor.updateSecondaryCanvases([secondary],audio:audio,media:media)
        RunLoop.current.run(until: Date().addingTimeInterval(0.5))
        guard let mirror = NSApp.windows.first(where: { $0 !== editor && $0.isVisible && $0.screen.map(displayKey) == target }),
              let viewport = mirror.contentView?.subviews.compactMap({$0 as? EditorViewport}).first,
              let canvas = viewport.document.subviews.compactMap({$0 as? EditorCanvasView}).first,
              mirror.frame == secondary.frame, canvas.bounds.size == secondary.frame.size else {
            throw failure("The secondary canvas did not occupy the target display.")
        }

        editor.model.selected = object.id
        editor.model.transferToDisplay(target,copy:true)
        guard let copied = canvas.model.document.items.first,
              copied.id != object.id, editor.model.document.items.count == 1 else {
            throw failure("Copy did not preserve the source and assign a new ID.")
        }
        editor.model.history(true)
        editor.model.transferToDisplay(target,copy:false)
        guard editor.model.document.items.isEmpty, canvas.model.document.items.first?.id == object.id else {
            throw failure("Move did not relocate the object.")
        }
        let rect = object.rect(canvas.bounds.size)
        let start = CGPoint(x:rect.midX,y:rect.midY)
        let end = CGPoint(x:start.x+45,y:start.y+32)
        func event(_ type: NSEvent.EventType, _ point: CGPoint) -> NSEvent? {
            NSEvent.mouseEvent(with:type,location:canvas.convert(point,to:nil),modifierFlags:[],timestamp:ProcessInfo.processInfo.systemUptime,windowNumber:mirror.windowNumber,context:nil,eventNumber:1,clickCount:1,pressure:1)
        }
        guard let down=event(.leftMouseDown,start),let drag=event(.leftMouseDragged,end),let up=event(.leftMouseUp,end) else {
            throw failure("Could not construct canvas input.")
        }
        canvas.mouseDown(with:down)
        canvas.mouseDragged(with:drag)
        canvas.mouseUp(with:up)
        guard let moved = canvas.model.document.items.first, moved.x != object.x && moved.y != object.y else {
            throw failure("The pointer gesture did not move the object on the secondary canvas.")
        }
        editor.model.history(true)
        guard canvas.model.document.items.first == object else { throw failure("Global undo failed.") }
        editor.model.history(false)
        guard canvas.model.document.items.first == moved else { throw failure("Global redo failed.") }
        guard source.scene?.items == [object],destination.scene?.items.isEmpty == true else {
            throw failure("An unsaved edit modified a persisted layout.")
        }
        for screen in screens {
            log("DISPLAY \(screen.localizedName) \(screen.frame) scale=\(screen.backingScaleFactor)")
        }
        log("READY: editing and history passed, disconnect the secondary display now")
        let deadline = Date().addingTimeInterval(180)
        var result: Result<Void,Error>?
        let timer = Timer.scheduledTimer(withTimeInterval:0.25,repeats:true){ timer in
            let active = NSScreen.screens.filter { screen in
                guard let id = (screen.deviceDescription[NSDeviceDescriptionKey("NSScreenNumber")] as? NSNumber)?.uint32Value else { return false }
                return CGDisplayIsActive(id) != 0
            }
            if !active.contains(where:{displayKey($0)==target}) || CGDisplayIsActive(display) == 0 {
                editor.updateSecondaryCanvases(active.filter{displayKey($0) != displayKey(primary) && displayKey($0) != target},audio:audio,media:media)
                if mirror.isVisible || !editor.isVisible || editor.model.transferPreview(target)?.scene?.items.first != moved {
                    result = .failure(failure("Disconnect lost the draft or closed the surviving editor."))
                } else {
                    editor.model.save()
                    if source.scene?.items.isEmpty != true || destination.scene?.items.first != moved {
                        result = .failure(failure("Saving after disconnect did not commit both drafts."))
                    } else {
                        log("PASS: secondary disconnected, editor survived and both drafts saved")
                        result = .success(())
                    }
                }
            } else if Date() >= deadline {
                result = .failure(failure("The secondary display did not disconnect within 180 seconds."))
            }
            if result != nil {
                timer.invalidate()
                app.stop(nil)
                if let wake=NSEvent.otherEvent(with:.applicationDefined,location:.zero,modifierFlags:[],timestamp:0,windowNumber:0,context:nil,subtype:0,data1:0,data2:0) {
                    app.postEvent(wake,atStart:true)
                }
            }
        }
        app.run()
        timer.invalidate()
        try (result ?? .failure(failure("The display test was interrupted."))).get()
    }

    private static func log(_ text: String) {
        FileHandle.standardOutput.write(Data((text+"\n").utf8))
    }

    private static func failure(_ text: String) -> NSError {
        NSError(domain:"WirePulse.EditorDisplayTest",code:1,userInfo:[NSLocalizedDescriptionKey:text])
    }
}
