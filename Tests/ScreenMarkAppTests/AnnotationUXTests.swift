import AppKit
import ScreenMarkCore
import Testing
@testable import ScreenMarkAppKit

@MainActor
struct AnnotationUXTests {
    @Test("Holding Delete removes the selected annotation only once", arguments: [UInt16(51), 117])
    func heldDelete(code: UInt16) throws {
        let canvas = DesktopTestCanvas()
        try canvas.draw(.line, from: CGPoint(x: 40, y: 120), to: CGPoint(x: 240, y: 120))
        try canvas.draw(.line, from: CGPoint(x: 40, y: 220), to: CGPoint(x: 240, y: 220))
        let original = canvas.items
        try canvas.draw(.select, from: CGPoint(x: 120, y: 220))
        try canvas.press("\u{7f}", code: code)
        #expect(canvas.items == [original[0]])
        try canvas.press("\u{7f}", code: code, repeating: true)
        #expect(canvas.items == [original[0]])
        try canvas.press("z", code: 6, modifiers: .command)
        #expect(canvas.items == original)
        try canvas.press("Z", code: 6, modifiers: [.command, .shift])
        #expect(canvas.items == [original[0]])
        try canvas.press("\u{7f}", code: code)
        #expect(canvas.items.isEmpty)
    }

    @Test("Unbound key combinations never select tools, switch boards or capture the screen")
    func modifiedShortcuts() throws {
        let canvas = DesktopTestCanvas()
        try canvas.press("v", code: 9, modifiers: .command)
        try canvas.press("c", code: 8, modifiers: .control)
        try canvas.press("w", code: 13, modifiers: .command)
        try canvas.press("x", code: 7, modifiers: .command)
        try canvas.press("s", code: 1, modifiers: .option)
        #expect(canvas.currentState.activeTool == .freehand)
        #expect(!canvas.currentState.isWhiteboardActive)
        #expect(canvas.captures.isEmpty)
        try canvas.press("s", code: 1, modifiers: .command)
        try canvas.press("S", code: 1, modifiers: [.command, .shift])
        #expect(canvas.captures == ["region", "full"])
    }

    @Test("An old selection is not moved after leaving and returning to a canvas")
    func staleSelection() throws {
        let canvas = DesktopTestCanvas()
        try canvas.draw(.line, from: CGPoint(x: 40, y: 120), to: CGPoint(x: 240, y: 120))
        let original = canvas.items
        try canvas.draw(.select, from: CGPoint(x: 125, y: 120))
        canvas.toggleWhiteboard()
        canvas.view.refresh()
        canvas.toggleWhiteboard()
        canvas.view.refresh()
        try canvas.press("\u{F703}", code: 124)
        #expect(canvas.items == original)
        try canvas.draw(.select, from: CGPoint(x: 125, y: 120))
        canvas.exitAnnotationMode()
        canvas.view.refresh()
        canvas.currentState.isAnnotating = true
        canvas.view.refresh()
        try canvas.press("\u{F703}", code: 124)
        #expect(canvas.items == original)
    }

    @Test("New and edited multiline text stays inside the selected area")
    func textAtEdges() throws {
        let canvas = DesktopTestCanvas()
        let selection = CGRect(x: 50, y: 80, width: 420, height: 310)
        let editor = InlineTextEditorOverlay()
        var lastItem: AnnotationItem?
        editor.onCommit = { text, origin, size, style, _ in
            lastItem = AnnotationItem(geometry: .text(origin: origin, content: text, fontSize: size), style: style, lineWidth: 5)
        }
        for point in [CGPoint(x: 469, y: 389), CGPoint(x: 51, y: 81), CGPoint(x: 200, y: 220)] {
            let request = TextEditorRequest(
                origin: Point2D(point), initialText: "两行文字\n第二行", fontSize: 28, style: .solid(.presentifyRed)
            )
            editor.open(request: request, in: canvas.view, canvasBounds: selection)
            #expect(editor.commitIfActive())
            let item = try #require(lastItem)
            #expect(selection.contains(GeometryEngine.boundingBox(of: item).cgRect))
            guard case .text(let origin, let text, let size) = item.geometry else {
                Issue.record("Expected text")
                return
            }
            if point.x == 200 { #expect(origin == Point2D(point)) }
            editor.open(request: TextEditorRequest(
                origin: origin, initialText: text, fontSize: size, style: item.style, editingItem: item
            ), in: canvas.view, canvasBounds: selection)
            editor.applyLiveStyleUpdate(fontSize: 42, style: nil)
            #expect(editor.commitIfActive())
            let edited = try #require(lastItem)
            #expect(selection.contains(GeometryEngine.boundingBox(of: edited).cgRect))
        }
    }

    @Test("Numbered bubbles belong to their own display and follow the desktop auto-erase modifier")
    func bubbles() throws {
        let canvas = DesktopTestCanvas()
        let origin = CGPoint(x: 42, y: 100)
        try canvas.draw(.numberedBubble, from: origin, modifiers: .control)
        let bubble = try #require(canvas.items.first)
        #expect(bubble.geometry == .numberedBubble(origin: Point2D(origin), number: 1))
        #expect(bubble.displayID == canvas.view.displayID)
        #expect(canvas.currentState.activeDocument.items(forDisplay: canvas.view.displayID &+ 1).isEmpty)
        #expect(bubble.autoEraseDuration == canvas.currentSettings.autoEraseDelaySeconds)
        try canvas.draw(.numberedBubble, from: origin)
        #expect(canvas.items.last?.geometry == .numberedBubble(origin: Point2D(origin), number: 2))
        #expect(canvas.items.last?.autoEraseDuration == nil)
    }

    @Test("An inline editor near the right edge expands left for a line the canvas can fit")
    func textFieldAtRightEdge() throws {
        let canvas = DesktopTestCanvas()
        try canvas.draw(.text, from: CGPoint(x: 895, y: 300))
        let input = try #require(canvas.panel.firstResponder as? NSTextView)
        let text = "可完整放下的一行中文标注"
        input.insertText(text, replacementRange: input.selectedRange())
        let container = try #require(canvas.view.subviews.first)
        let field = try #require(container.subviews.first?.subviews.first as? NSTextField)
        let font = try #require(field.font)
        #expect(field.bounds.width >= (text as NSString).size(withAttributes: [.font: font]).width)
        #expect(canvas.view.bounds.contains(container.frame))
        canvas.view.commitActiveTextIfNeeded()
    }

    @Test("Stationary cursor redraws new and expired keystrokes, then stays idle")
    func keystrokeRedraw() {
        let view = CursorEffectsCanvasView(frame: CGRect(x: 0, y: 0, width: 640, height: 360))
        let settings = AppSettings()
        var input = CursorEffectsRenderInput(
            cursorPointInView: Point2D(x: 160, y: 220), isCursorHighlightActive: true,
            isSpotlightActive: false, isZoomActive: false, now: 1
        )
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        input.keystrokeEntries = [KeystrokeDisplayEntry(label: "⌘Z", createdAt: 1)]
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        #expect(view.renderInput.keystrokeEntries == input.keystrokeEntries)
        #expect(!view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        input.now = 3.1
        input.keystrokeEntries = []
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        #expect(view.renderInput.keystrokeEntries.isEmpty)
        #expect(!view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
    }

    @Test("Reviewing unchanged text or clicking without a blur area preserves redo")
    func noOpHistory() throws {
        let canvas = DesktopTestCanvas()
        let point = CGPoint(x: 170, y: 210)
        try canvas.draw(.text, from: point)
        let input = try #require(canvas.panel.firstResponder as? NSTextView)
        input.insertText("保留批注", replacementRange: input.selectedRange())
        canvas.view.commitActiveTextIfNeeded()
        try canvas.draw(.line, from: CGPoint(x: 40, y: 120), to: CGPoint(x: 240, y: 120))
        let original = canvas.items
        canvas.undoAnnotation()
        try canvas.draw(.text, from: point)
        canvas.view.commitActiveTextIfNeeded()
        #expect(canvas.currentState.activeDocument.canRedo)
        try canvas.draw(.gaussianBlur, from: CGPoint(x: 400, y: 150))
        try canvas.draw(.mosaic, from: CGPoint(x: 400, y: 150), modifiers: .option)
        #expect(canvas.currentState.activeDocument.canRedo)
        canvas.redoAnnotation()
        #expect(canvas.items == original)
    }

    @Test("Keystroke HUD ignores normal and secure field editors")
    func privateTextInput() throws {
        let canvas = DesktopTestCanvas()
        let event = try #require(NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: .command, timestamp: 0,
            windowNumber: canvas.panel.windowNumber, context: nil, characters: "z",
            charactersIgnoringModifiers: "z", isARepeat: false, keyCode: 6
        ))
        #expect(MouseTrackerService.displayLabel(for: event, responder: canvas.view) == "⌘Z")
        for field in [NSTextField(), NSSecureTextField()] {
            field.frame = NSRect(x: 20, y: 20, width: 220, height: 30)
            canvas.view.addSubview(field)
            try #require(canvas.panel.makeFirstResponder(field))
            let editor = try #require(field.currentEditor())
            #expect(MouseTrackerService.displayLabel(for: event, responder: editor) == nil)
            #expect(MouseTrackerService.displayLabel(for: event, responder: field) == nil)
            field.removeFromSuperview()
        }
    }

    @Test("Laser-only effects redraw and fade at a stationary pointer on secondary displays")
    func laserRedraw() {
        let view = CursorEffectsCanvasView(frame: CGRect(x: 0, y: 0, width: 640, height: 360))
        let settings = AppSettings()
        var input = CursorEffectsRenderInput(
            cursorPointInView: Point2D(x: 240, y: 220), isCursorHighlightActive: false,
            isSpotlightActive: false, isZoomActive: false, isLaserPointerActive: true,
            laserTrail: [
                LaserTrailPoint(location: Point2D(x: 810, y: 240), timestamp: 1),
                LaserTrailPoint(location: Point2D(x: 1040, y: 420), timestamp: 1.1)
            ],
            screenOriginInGlobal: Point2D(x: 800, y: 200), now: 1.2
        )
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        #expect(view.renderInput.laserTrail.last?.location == input.cursorPointInView)
        input.now = 1.5
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        input.now = 2.1
        input.laserTrail = []
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        #expect(!view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        input.isLaserPointerActive = false
        #expect(view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
        #expect(!view.updateIfNeeded(input: input, settings: settings, magnifierImage: nil))
    }
}

/// Local event dispatch and a real annotation document, without global hotkeys or capture services.
@MainActor
private final class DesktopTestCanvas: AnnotationCanvasDelegate {
    var currentSettings = AppSettings()
    var currentState = PresentationCoordinatorState()
    var captures: [String] = []
    var items: [AnnotationItem] { currentState.activeDocument.items }
    let view: AnnotationCanvasView
    let panel: NSPanel

    init() {
        _ = NSApplication.shared
        let frame = CGRect(x: -3000, y: -3000, width: 900, height: 600)
        panel = NSPanel(contentRect: frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        panel.alphaValue = 0
        view = AnnotationCanvasView(frame: CGRect(origin: .zero, size: frame.size), displayID: 42)
        panel.contentView = view
        view.delegate = self
        currentState.isAnnotating = true
    }

    func press(_ key: String, code: UInt16, modifiers: NSEvent.ModifierFlags = [], repeating: Bool = false) throws {
        let event = try #require(NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: modifiers, timestamp: 0,
            windowNumber: panel.windowNumber, context: nil, characters: key,
            charactersIgnoringModifiers: key, isARepeat: repeating, keyCode: code
        ))
        view.keyDown(with: event)
    }

    func draw(
        _ tool: DrawingTool, from start: CGPoint, to end: CGPoint? = nil,
        modifiers: NSEvent.ModifierFlags = []
    ) throws {
        currentState.activeTool = tool
        func event(_ type: NSEvent.EventType, _ location: CGPoint) throws -> NSEvent {
            try #require(NSEvent.mouseEvent(
                with: type, location: location, modifierFlags: modifiers, timestamp: 0,
                windowNumber: panel.windowNumber, context: nil, eventNumber: 1, clickCount: 1, pressure: 1
            ))
        }
        view.mouseDown(with: try event(.leftMouseDown, start))
        if let end { view.mouseDragged(with: try event(.leftMouseDragged, end)) }
        view.mouseUp(with: try event(.leftMouseUp, end ?? start))
    }

    func commitAnnotation(_ item: AnnotationItem) { currentState.activeDocument.append(item) }
    func updateAnnotation(id: UUID, newItem: AnnotationItem, coalescingKey: UndoCoalescingKey?) {
        currentState.activeDocument.updateItem(id: id, newItem: newItem, coalescingKey: coalescingKey)
    }
    func moveAnnotation(id: UUID, dx: Double, dy: Double, coalescingKey: UndoCoalescingKey?) {
        currentState.activeDocument.moveItem(id: id, dx: dx, dy: dy, coalescingKey: coalescingKey)
    }
    func removeAnnotation(id: UUID) { currentState.activeDocument.removeItem(id: id) }
    func eraseAnnotation(at point: Point2D, displayID: UInt32) {
        currentState.activeDocument.eraseItem(at: point, displayID: displayID)
    }
    func deleteAnnotations(intersecting rect: Rect2D, displayID: UInt32) {
        currentState.activeDocument.deleteItems(intersecting: rect, displayID: displayID)
    }
    func nextStrokeStyle() -> StrokeColorStyle { currentState.nextStrokeStyle(settings: currentSettings) }
    func selectTool(_ tool: DrawingTool) { currentState.activeTool = tool }
    func selectFavoriteColor(index: Int) { currentSettings.selectedColorIndex = index }
    func toggleRandomGradient() { currentSettings.useRandomGradient.toggle() }
    func toggleWhiteboard() { currentState.toggleWhiteboard(settings: currentSettings) }
    func whiteboardPreviousPage() { _ = currentState.whiteboardPreviousPage() }
    func whiteboardNextPage() { _ = currentState.whiteboardNextPage() }
    func toggleShortcutsCheatsheet() { currentState.isShortcutsCheatsheetVisible.toggle() }
    func undoAnnotation() { currentState.activeDocument.undo() }
    func redoAnnotation() { currentState.activeDocument.redo() }
    func clearAnnotations() { currentState.activeDocument.clear() }
    func adjustStrokeWidth(delta: Double) { currentSettings.adjustStrokeAndTextSize(stepDelta: delta) }
    func captureFullScreen() { captures.append("full") }
    func captureRegion() { captures.append("region") }
    func enterInteractivePassThrough() { currentState.isInteractivePassThrough = true }
    func exitAnnotationMode() { currentState.isAnnotating = false }
}
