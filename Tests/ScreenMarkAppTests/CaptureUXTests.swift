import AppKit
import CoreImage.CIFilterBuiltins
import ScreenMarkCore
import Testing
@testable import ScreenMarkAppKit

@MainActor
@Suite(.serialized)
struct CaptureUXTests {
    @Test("Click selects the highlighted window, drag creates a crop, and an active tool leaves handles usable")
    func selectionAndDrawing() throws {
        let screen = try #require(NSScreen.main)
        let window = Rect2D(x: 50, y: 60, width: 530, height: 350)
        var captures = [(Rect2D, [AnnotationItem])]()
        let view = RegionCaptureView(
            frame: NSRect(x: 0, y: 0, width: 640, height: 480),
            screen: screen, snapshot: try makeImage(), settings: AppSettings(), windowFrames: [window],
            onAction: { action in
                if case .copy(_, let rect, _, let items) = action { captures.append((rect, items)) }
            },
            onCancel: { Issue.record("Unexpected cancellation") },
            onSelectionStartedOnScreen: { _ in }
        )
        func mouse(_ type: NSEvent.EventType, _ x: Double, _ y: Double) throws -> NSEvent {
            try #require(NSEvent.mouseEvent(
                with: type, location: NSPoint(x: x, y: y), modifierFlags: [], timestamp: 0,
                windowNumber: 0, context: nil, eventNumber: 0, clickCount: 1, pressure: 1
            ))
        }
        func drag(_ x: Double, _ y: Double, _ endX: Double, _ endY: Double) throws {
            view.mouseDown(with: try mouse(.leftMouseDown, x, y))
            view.mouseDragged(with: try mouse(.leftMouseDragged, endX, endY))
            view.mouseUp(with: try mouse(.leftMouseUp, endX, endY))
        }
        view.mouseMoved(with: try mouse(.mouseMoved, -12, 220))
        view.mouseMoved(with: try mouse(.mouseMoved, 680, 520))
        try drag(100, 150, 680, 520)
        view.keyDown(with: try key("\r", code: 36))
        #expect(captures.last?.0 == Rect2D(x: 100, y: 150, width: 540, height: 330))
        view.resetSelection()
        view.mouseMoved(with: try mouse(.mouseMoved, 230, 240))
        view.mouseDown(with: try mouse(.leftMouseDown, 230, 240))
        view.mouseUp(with: try mouse(.leftMouseUp, 230, 240))
        view.keyDown(with: try key("\r", code: 36))
        #expect(captures.last?.0 == window)

        view.resetSelection()
        try drag(100, 150, 500, 350)
        view.keyDown(with: try key("r", code: 15))
        try drag(155, 200, 295, 275)
        try drag(500, 250, 535, 250)
        view.keyDown(with: try key("z", code: 6, modifiers: .command))
        view.keyDown(with: try key("\r", code: 36))
        #expect(captures.last?.1.isEmpty == true)
        view.keyDown(with: try key("z", code: 6, modifiers: [.command, .shift]))
        view.keyDown(with: try key("\r", code: 36))
        let (rect, items) = try #require(captures.last)
        #expect(rect == Rect2D(x: 100, y: 150, width: 435, height: 200))
        try #require(items.count == 1)
        guard case .rectangle = items[0].geometry else {
            Issue.record("R did not activate the rectangle tool")
            return
        }
        for _ in 0..<2 {
            view.resetSelection()
            try drag(100, 150, 500, 350)
            view.keyDown(with: try key("n", code: 45))
            try drag(210, 220, 210, 220)
            view.keyDown(with: try key("\r", code: 36))
            guard case .numberedBubble(_, let number) = captures.last?.1.first?.geometry else {
                Issue.record("Missing numbered bubble")
                return
            }
            #expect(number == 1)
        }
    }

    @Test("Capture and pin tools use their advertised keys without swallowing app or text shortcuts")
    func toolbarShortcuts() throws {
        let model = RegionToolbarModel(settings: AppSettings())
        var tool: DrawingTool?
        for candidate in RegionToolbarModel.regionTools {
            let event = try key(candidate.shortcutHint.lowercased(), code: 0)
            let handled = model.handleShortcut(event, selectTool: { tool = $0 }, styleChanged: { _, _ in })
            #expect(handled)
            #expect(tool == candidate)
        }
        for modifier in [NSEvent.ModifierFlags.command, .option, .control] {
            let event = try key("v", code: 9, modifiers: modifier)
            let handled = model.handleShortcut(event, selectTool: { _ in }, styleChanged: { _, _ in })
            #expect(!handled)
        }
        model.activeTool = .mosaic
        let increase = try key("]", code: 30)
        let handled = model.handleShortcut(increase, selectTool: { _ in }, styleChanged: { _, _ in })
        #expect(handled)
        #expect(model.mosaicPixelTier == 2)
        #expect(model.strokeSizeTier == 1)
    }

    @Test("Rapid autosaves never overwrite a previous PNG and an invalid folder does not prevent copying")
    func concurrentSaves() async throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let image = try makeImage()
        func save(to folder: URL, explicitURL: URL? = nil) async throws -> ScreenshotResult {
            var settings = AppSettings()
            settings.screenshotDirectoryPath = folder.path
            return try await fixture.screenshots.composeFromSnapshot(
                snapshotImage: image, screenSize: CGSize(width: 640, height: 480), scale: 1,
                cropRectInView: Rect2D(x: 30, y: 70, width: 60, height: 45),
                items: [], settings: settings, copyToClipboard: true, saveToDisk: true,
                explicitSaveURL: explicitURL
            )
        }
        var paths = Set<URL>()
        for _ in 0..<4 {
            let result = try await save(to: fixture.folder)
            let path = try #require(result.savedURL)
            #expect(try Data(contentsOf: path) == result.pngData)
            paths.insert(path)
        }
        #expect(paths.count == 4)
        let file = try #require(paths.first)
        let failed = try await save(to: file)
        #expect(failed.copiedToClipboard)
        #expect(failed.savedURL == nil && failed.saveErrorDescription != nil)
        #expect(fixture.images.count == 5)
        await #expect(throws: (any Error).self) {
            _ = try await save(to: fixture.folder, explicitURL: file.appendingPathComponent("test.png"))
        }
        #expect(fixture.images.count == 5)
    }

    @Test("Ordinary copy keeps the image, barcode scan copies only text, and beautified formats match")
    func explicitExports() async throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let screen = try #require(NSScreen.main)
        let scale = screen.backingScaleFactor
        let size = screen.frame.size
        let image = try makeImage(width: Int(size.width * scale), height: Int(size.height * scale), withQR: true)
        let rect = Rect2D(x: 0, y: 0, width: 450 / scale, height: 450 / scale)
        let coordinator = fixture.coordinator()
        fixture.currentState.beginRegionCapture()
        await coordinator.performCopyAction(screen: screen, rect: rect, snapshot: image, items: [], settings: AppSettings())
        #expect(fixture.images.count == 1 && fixture.strings.isEmpty)
        let copy = try #require(fixture.images.first)
        #expect(copy.image.width == 450)
        fixture.currentState.beginRegionCapture()
        coordinator.handleRegionCaptureAction(.barcode(screen: screen, rect: rect, snapshot: image))
        try await waitForExport(fixture)
        #expect(fixture.strings == ["SM-UX-QR-1628"])
        #expect(!fixture.banners.contains { $0.contains("SM-UX-QR-1628") })
        #expect(fixture.images.count == 1)

        fixture.currentState.beginRegionCapture()
        coordinator.handleRegionCaptureAction(.beautify(screen: screen, rect: rect, snapshot: image, items: []))
        try await waitForExport(fixture)
        try #require(fixture.images.count == 2)
        let output = fixture.images[1]
        let png = try #require(NSBitmapImageRep(data: output.png))
        #expect(png.pixelsWide == output.image.width && png.pixelsHigh == output.image.height)
        #expect(png.pixelsWide > copy.image.width)

        fixture.currentState.beginRegionCapture()
        let blank = Rect2D(x: 490 / scale, y: 0, width: 120 / scale, height: 120 / scale)
        coordinator.handleRegionCaptureAction(.barcode(screen: screen, rect: blank, snapshot: image))
        try await waitForExport(fixture)
        #expect(fixture.strings.count == 1 && fixture.images.count == 2)
        #expect(fixture.banners.last == L10n.string("banner.barcode_none"))
    }

    @Test("Copy failures retain editable content, avoid success banners, and allow retry")
    func rejectedWrites() async throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        fixture.rejectWrites = true
        let image = try makeImage()
        let screen = try #require(NSScreen.main)
        let coordinator = fixture.coordinator()
        let settings = AppSettings()
        fixture.currentState.beginRegionCapture()
        await coordinator.performCopyAction(
            screen: screen, rect: Rect2D(x: 10, y: 10, width: 120, height: 90),
            snapshot: image, items: [], settings: settings
        )
        #expect(fixture.banners.last == L10n.string("banner.copy_failed"))
        #expect(fixture.images.isEmpty)
        let png = try #require(NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
        let shelf = coordinator.clotheslineManager
        try #require(shelf.hang(pngData: png, pixelWidth: 640, pixelHeight: 480))
        #expect(shelf.copyAllItems() == 0)
        #expect(!shelf.viewModel.copyAllAcknowledged)
        #expect(shelf.itemCount == 1)

        let pin = PinnedScreenshotContentView(
            frame: CGRect(x: 0, y: 0, width: 640, height: 480),
            cgImage: image, pngData: png, pasteboard: fixture,
            onStatusMessage: { fixture.banners.append($0) }
        )
        pin.beginReannotation(settings: settings, initialTool: .arrow, toolbarModel: RegionToolbarModel(settings: settings))
        pin.appendReannotationItem(fixture.mark)
        #expect(!pin.applyReannotation(copyToClipboard: true))
        #expect(pin.isReannotating && pin.reannotationDocument.items == [fixture.mark])
        #expect(pin.pngData == png && fixture.images.isEmpty)
        fixture.rejectWrites = false
        #expect(pin.applyReannotation(copyToClipboard: true))
        #expect(!pin.isReannotating && fixture.images.count == 1)
        #expect(shelf.copyAllItems() == 1)
    }

    @Test("A private pasteboard receives the PNG, lazy TIFF, file URL and text, and keeps its data on invalid input")
    func privatePasteboard() throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let board = NSPasteboard.withUniqueName()
        defer { board.releaseGlobally() }
        let writer = LivePasteboardWriter(pasteboard: board)
        let image = try makeImage()
        let png = try #require(NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
        #expect(writer.writeString("test"))
        #expect(!writer.writeImage(pngData: Data(), cgImage: image, playSound: false))
        #expect(board.string(forType: .string) == "test")
        #expect(writer.writeImage(pngData: png, cgImage: image, playSound: false))
        #expect(board.data(forType: .png) == png)
        let tiff = try #require(board.data(forType: .tiff))
        #expect(NSBitmapImageRep(data: tiff)?.pixelsWide == image.width)
        let file = fixture.folder.appendingPathComponent("sample.png")
        #expect(writer.writeFileURLs([file]) == 0)
        #expect(board.data(forType: .png) == png)
        try FileManager.default.createDirectory(at: fixture.folder, withIntermediateDirectories: true)
        try png.write(to: file)
        #expect(writer.writeFileURLs([file]) == 1)
        #expect(board.string(forType: .fileURL) == file.absoluteString)
        #expect(board.data(forType: .png) == png)
    }

    @Test("Switching from screenshot to recording does not clear existing desktop annotations")
    func recordingHandoff() throws {
        let fixture = CaptureFixture()
        let screen = try #require(NSScreen.main)
        let coordinator = fixture.coordinator()
        fixture.currentSettings.autoFinishAnnotationAfterRegionCapture = true
        fixture.currentState.isAnnotating = true
        fixture.currentState.activeDocument.append(fixture.mark)
        fixture.currentState.beginRegionCapture()
        let rect = Rect2D(x: 5, y: 10, width: 150, height: 125)
        var region: Rect2D?
        coordinator.onRegionRecordHandoff = { _, rect in region = rect }
        coordinator.handleRegionCaptureAction(.record(screen: screen, rect: rect))
        #expect(region == rect)
        #expect(!fixture.currentState.isRegionCaptureActive)
        #expect(fixture.currentState.isAnnotating)
        #expect(fixture.currentState.activeDocument.items == [fixture.mark])
    }

    @Test("A closed zoomed pin restores native size, original pixels and editable annotations")
    func restorePin() throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let image = try makeImage()
        let data = try #require(NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:]))
        let manager = PinnedScreenshotManager(pasteboard: fixture)
        defer { manager.closeAll() }
        let pin = manager.pin(
            cgImage: image, pngData: data,
            atScreenRect: NSRect(x: -12000, y: -12000, width: 320, height: 240),
            alphaValue: 0, onStatusMessage: { _ in }
        )
        pin.setScale(1.5)
        let view = pin.pinnedView
        let settings = AppSettings()
        view.beginReannotation(settings: settings, initialTool: .arrow, toolbarModel: RegionToolbarModel(settings: settings))
        view.appendReannotationItem(fixture.mark)
        try #require(view.applyReannotation(copyToClipboard: false))
        view.onRequestClose?()
        view.onRequestClose?()
        #expect(manager.closedCount == 1)
        let didRestore = manager.restoreLastClosed(onStatusMessage: { _ in })
        try #require(didRestore)
        let restored = try #require(manager.panels.first)
        #expect(restored.baseImageSize == NSSize(width: 320, height: 240))
        #expect(restored.frame.size == NSSize(width: 480, height: 360))
        restored.pinnedView.keyDown(with: try key("0", code: 29, modifiers: .command))
        #expect(restored.frame.size == restored.baseImageSize)
        let editor = restored.pinnedView
        editor.beginReannotation(settings: settings, initialTool: .select, toolbarModel: RegionToolbarModel(settings: settings))
        #expect(editor.reannotationDocument.items == [fixture.mark])
        #expect(editor.pngData == view.pngData)
        editor.appendReannotationItem(fixture.mark)
        #expect(!editor.applyReannotation(copyToClipboard: true, saveURL: fixture.folder.appendingPathComponent("missing.png")))
        #expect(editor.isReannotating && editor.reannotationDocument.items.count == 2)
        #expect(fixture.images.isEmpty)
        editor.cancelReannotation()
        #expect(editor.committedAnnotations == [fixture.mark])
    }

    @Test("Hanging two images at the last millisecond of a second keeps both files")
    func lastMillisecondCollision() throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let store = ClotheslineStore(stagingDirectory: fixture.folder, trasher: FixtureTrash(folder: fixture.folder))
        let now = Date(timeIntervalSince1970: 1_700_000_000.9995)
        let first = try store.addItem(pngData: Data([1]), pixelWidth: 1, pixelHeight: 1, now: now)
        let second = try store.addItem(pngData: Data([2]), pixelWidth: 1, pixelHeight: 1, now: now)
        #expect(first.fileURL != second.fileURL)
        #expect(try Data(contentsOf: first.fileURL) == Data([1]))
        #expect(try Data(contentsOf: second.fileURL) == Data([2]))
    }

    @Test("If a shelf cleanup fails halfway, only the remaining files are listed and copied")
    func partialCleanup() throws {
        let fixture = CaptureFixture()
        defer { fixture.cleanUp() }
        let folder = fixture.folder.appendingPathComponent("staging")
        let png = try #require(NSBitmapImageRep(cgImage: try makeImage()).representation(using: .png, properties: [:]))
        let store = ClotheslineStore(stagingDirectory: folder, trasher: FixtureTrash(folder: fixture.folder))
        let shelf = ClotheslineManager(store: store, pasteboard: fixture, createPanel: false)
        for _ in 0..<3 {
            try #require(shelf.hang(pngData: png, pixelWidth: 640, pixelHeight: 480))
        }
        let remaining = Array(store.items.dropFirst())
        #expect(shelf.collectAll() == 1)
        #expect(store.items == remaining && shelf.viewModel.items == remaining)
        #expect(shelf.copyAllItems() == 2)
        #expect(fixture.files == remaining.map(\.fileURL))
        #expect(store.loadExistingItems().map(\.displayName) == fixture.files.map(\.lastPathComponent))
    }

    private func waitForExport(_ fixture: CaptureFixture) async throws {
        for _ in 0..<500 {
            if !fixture.currentState.isRegionCaptureActive { return }
            try await Task.sleep(for: .milliseconds(10))
        }
        try #require(!fixture.currentState.isRegionCaptureActive)
    }

    private func key(_ key: String, code: UInt16, modifiers: NSEvent.ModifierFlags = []) throws -> NSEvent {
        try #require(NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: modifiers, timestamp: 0, windowNumber: 0,
            context: nil, characters: key, charactersIgnoringModifiers: key, isARepeat: false, keyCode: code
        ))
    }

    private func makeImage(width: Int = 640, height: Int = 480, withQR: Bool = false) throws -> CGImage {
        let context = try #require(CGContext(
            data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
            space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
        ))
        context.setFillColor(CGColor(gray: 1, alpha: 1))
        context.fill(CGRect(x: 0, y: 0, width: width, height: height))
        if withQR {
            let filter = CIFilter.qrCodeGenerator()
            filter.message = Data("SM-UX-QR-1628".utf8)
            let output = try #require(filter.outputImage)
            let qr = try #require(CIContext().createCGImage(output, from: output.extent))
            context.interpolationQuality = .none
            context.draw(qr, in: CGRect(x: 35, y: 30, width: 360, height: 360))
        }
        return try #require(context.makeImage())
    }
}

private struct FixtureTrash: FileTrashing {
    let folder: URL

    func trashItem(at url: URL) throws {
        // The second move fails, simulating a permission error without touching the Trash.
        let first = folder.appendingPathComponent("first.png")
        if FileManager.default.fileExists(atPath: first.path) { throw CocoaError(.fileWriteNoPermission) }
        try FileManager.default.moveItem(at: url, to: first)
    }
}

@MainActor
private final class CaptureFixture: PermissionChecking, PasteboardWriting, AnnotationCanvasDelegate {
    let folder = FileManager.default.temporaryDirectory.appendingPathComponent("CaptureUX-\(UUID())")
    let mark = AnnotationItem(
        geometry: .arrow(start: Point2D(x: 45, y: 50), end: Point2D(x: 165, y: 110)),
        style: .solid(.presentifyRed), lineWidth: 4
    )
    var currentSettings = AppSettings()
    var currentState = PresentationCoordinatorState()
    var images: [(png: Data, image: CGImage)] = []
    var strings: [String] = []
    var files: [URL] = []
    var banners: [String] = []
    var screenshots: ScreenshotService { ScreenshotService(permissions: self, pasteboard: self) }

    init() { _ = NSApplication.shared }
    func cleanUp() { try? FileManager.default.removeItem(at: folder) }

    func coordinator() -> CaptureWorkflowCoordinator {
        CaptureWorkflowCoordinator(
            screenCapture: screenshots, textRecognizer: LiveTextRecognizer(), pasteboard: self,
            overlayManager: OverlayWindowManager(canvasDelegate: self, createPanels: false),
            getState: { self.currentState }, mutateState: { $0(&self.currentState) },
            getSettings: { self.currentSettings }, excludedWindowNumbersProvider: { [] },
            capturePreviousAppFocus: {}, restorePreviousAppFocus: {}, showBanner: { self.banners.append($0) },
            clotheslineManager: ClotheslineManager(
                store: ClotheslineStore(stagingDirectory: folder, trasher: FixtureTrash(folder: folder)),
                pasteboard: self, createPanel: false
            )
        )
    }

    var rejectWrites = false
    func writeImage(pngData: Data, cgImage: CGImage, playSound: Bool) -> Bool {
        guard !rejectWrites else { return false }
        images.append((pngData, cgImage))
        return true
    }
    func writeString(_ text: String) -> Bool {
        guard !rejectWrites else { return false }
        strings.append(text)
        return true
    }
    func writeFileURLs(_ urls: [URL]) -> Int {
        guard !rejectWrites else { return 0 }
        files = urls
        return urls.count
    }
    var hasScreenRecordingPermission: Bool { false }
    var hasAccessibilityPermission: Bool { false }
    func requestScreenRecordingPermission() -> Bool { false }
    func probeScreenRecordingLive() async -> Bool { false }
    func commitAnnotation(_ item: AnnotationItem) {}
    func updateAnnotation(id: UUID, newItem: AnnotationItem, coalescingKey: UndoCoalescingKey?) {}
    func moveAnnotation(id: UUID, dx: Double, dy: Double, coalescingKey: UndoCoalescingKey?) {}
    func removeAnnotation(id: UUID) {}
    func eraseAnnotation(at point: Point2D, displayID: UInt32) {}
    func deleteAnnotations(intersecting rect: Rect2D, displayID: UInt32) {}
    func nextStrokeStyle() -> StrokeColorStyle { .solid(.presentifyRed) }
    func selectTool(_ tool: DrawingTool) {}
    func selectFavoriteColor(index: Int) {}
    func toggleRandomGradient() {}
    func toggleWhiteboard() {}
    func whiteboardPreviousPage() {}
    func whiteboardNextPage() {}
    func toggleShortcutsCheatsheet() {}
    func undoAnnotation() {}
    func redoAnnotation() {}
    func clearAnnotations() {}
    func adjustStrokeWidth(delta: Double) {}
    func captureFullScreen() {}
    func captureRegion() {}
    func enterInteractivePassThrough() {}
    func exitAnnotationMode() {}
}
