import AppKit
import ScreenMarkCore
import SwiftUI
import Testing
@testable import ScreenMarkAppKit

@MainActor
struct RecordingSelectionUXTests {
    @Test("Window coordinates flip vertically and clip to the selected display")
    func shareableWindowGeometry() {
        let display = CGRect(x: -1600, y: -300, width: 1600, height: 900)
        #expect(ShareableWindowService.localWindowRect(CGRect(x: -1510, y: -260, width: 400, height: 360), in: display)
            == Rect2D(x: 90, y: 500, width: 400, height: 360))
        #expect(ShareableWindowService.localWindowRect(CGRect(x: -110, y: 400, width: 700, height: 600), in: display)
            == Rect2D(x: 1490, y: 0, width: 110, height: 200))
        #expect(ShareableWindowService.localWindowRect(CGRect(x: 20, y: 20, width: 610, height: 430), in: display) == nil)
    }

    @Test("Click selects a window, drag inside it creates a crop, Return starts only a finished selection")
    func selectWindowOrRegion() throws {
        let frame = Rect2D(x: 50, y: 100, width: 620, height: 400)
        let panel = try SelectionFixture(windows: [frame])
        try panel.key(36)
        #expect(panel.starts.isEmpty)
        try panel.drag(from: CGPoint(x: 300, y: 250), to: CGPoint(x: 301, y: 250))
        try panel.key(36)
        #expect(panel.starts == [frame])
        panel.view.resetSelection()
        try panel.mouse(.leftMouseDown, CGPoint(x: 150, y: 150))
        try panel.mouse(.leftMouseDragged, CGPoint(x: 400, y: 300))
        try panel.key(36)
        #expect(panel.starts.count == 1)
        try panel.mouse(.leftMouseUp, CGPoint(x: 400, y: 300))
        try panel.key(76)
        #expect(panel.starts.last == Rect2D(x: 150, y: 150, width: 250, height: 150))
        #expect(panel.selectionBegins == 2)
    }

    @Test("Moving and resizing the crop stays separate from selecting a new window")
    func adjustSelection() throws {
        let panel = try SelectionFixture()
        try panel.drag(from: CGPoint(x: 50, y: 180), to: CGPoint(x: 300, y: 340))
        try panel.drag(from: CGPoint(x: 110, y: 220), to: CGPoint(x: 160, y: 280))
        try panel.drag(from: CGPoint(x: 350, y: 320), to: CGPoint(x: 410, y: 320))
        try panel.key(124, modifiers: .shift)
        try panel.key(125)
        try panel.key(36)
        #expect(panel.starts == [Rect2D(x: 110, y: 239, width: 310, height: 160)])
        #expect(panel.selectionBegins == 1)
        try panel.key(53)
        #expect(panel.cancels == 1)
    }

    @Test("Recording controls remain on-screen near the bottom and for whole-display crops")
    func toolbarFits() throws {
        let panel = try SelectionFixture()
        for end in [CGPoint(x: 470, y: 250), CGPoint(x: 800, y: 600)] {
            panel.view.resetSelection()
            try panel.drag(from: .zero, to: end)
            let toolbar = try #require(panel.view.subviews.first)
            #expect(!toolbar.isHidden)
            #expect(panel.view.bounds.contains(toolbar.frame))
            #expect(toolbar.frame.width > 100)
            panel.view.resetSelection()
            #expect(toolbar.isHidden)
        }
    }

    @Test("Recording keeps changed audio settings after switching displays")
    func switchDisplays() throws {
        let panel = try SelectionFixture()
        var audio = RecordingAudioConfig()
        audio.captureSystemAudio.toggle()
        audio.showCursor.toggle()
        audio.captureMicrophone.toggle()
        panel.view.updateAudioConfig(audio)
        try panel.drag(from: CGPoint(x: 60, y: 160), to: CGPoint(x: 340, y: 350))
        try panel.key(36)
        #expect(panel.lastConfig == audio)
    }

    @Test("Discard requires an explicit second action and can be cancelled without stopping")
    func discardConfirmation() {
        var discards = 0
        let model = RecordingControlModel(elapsedProvider: { 74 }, isPausedProvider: { false },
            onPause: {}, onResume: {}, onStop: {}, onCancel: { discards += 1 })
        let view = NSHostingView(rootView: RecordingControlCapsuleView(model: model))
        let originalSize = view.fittingSize
        model.isStarting = true
        model.requestDiscard()
        #expect(!model.confirmingDiscard)
        model.isStarting = false
        model.confirmDiscard()
        #expect(discards == 0)
        model.requestDiscard()
        #expect(model.confirmingDiscard)
        #expect(originalSize == view.fittingSize)
        model.keepRecording()
        model.confirmDiscard()
        #expect(discards == 0)
        model.requestDiscard()
        model.confirmDiscard()
        model.confirmDiscard()
        #expect(discards == 1)
        #expect(model.elapsedText == "01:14")
    }
}

@MainActor
private final class SelectionFixture {
    let panel: NSPanel
    private(set) var view: RegionRecordingSelectionView!
    var selectionBegins = 0
    var starts: [Rect2D] = []
    var cancels = 0
    var lastConfig: RecordingAudioConfig?

    init(windows: [Rect2D] = []) throws {
        _ = NSApplication.shared
        let screen = try #require(NSScreen.main ?? NSScreen.screens.first)
        let bounds = CGRect(x: 0, y: 0, width: 800, height: 600)
        panel = NSPanel(contentRect: bounds, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        view = RegionRecordingSelectionView(
            frame: bounds, screen: screen, audioConfig: RecordingAudioConfig(),
            onAudioConfigChanged: { _ in },
            onStart: { [weak self] _, rect, config in
                self?.starts.append(rect)
                self?.lastConfig = config.audioConfig
            },
            onCancel: { [weak self] in self?.cancels += 1 },
            onSelectionStartedOnScreen: { [weak self] _ in self?.selectionBegins += 1 },
            windowFrames: windows
        )
        panel.contentView = view
    }

    func key(_ code: UInt16, modifiers: NSEvent.ModifierFlags = []) throws {
        let key = try #require(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: modifiers,
            timestamp: 0, windowNumber: panel.windowNumber, context: nil, characters: "", charactersIgnoringModifiers: "",
            isARepeat: false, keyCode: code))
        view.keyDown(with: key)
    }

    func drag(from start: CGPoint, to end: CGPoint) throws {
        try mouse(.leftMouseDown, start)
        try mouse(.leftMouseDragged, end)
        try mouse(.leftMouseUp, end)
    }

    func mouse(_ type: NSEvent.EventType, _ point: CGPoint) throws {
        let event = try #require(NSEvent.mouseEvent(with: type, location: point, modifierFlags: [], timestamp: 0,
            windowNumber: panel.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1))
        switch type {
        case .leftMouseDown: view.mouseDown(with: event)
        case .leftMouseDragged: view.mouseDragged(with: event)
        case .leftMouseUp: view.mouseUp(with: event)
        default: Issue.record("Unexpected mouse event")
        }
    }
}
