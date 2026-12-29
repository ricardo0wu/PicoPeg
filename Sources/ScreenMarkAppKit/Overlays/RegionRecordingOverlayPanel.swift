import AppKit
import CoreGraphics
import Foundation
import ScreenMarkCore
import SwiftUI

public struct RegionRecordingSelectionConfig: Equatable, Sendable {
    public var audioConfig: RecordingAudioConfig
    public init(audioConfig: RecordingAudioConfig) {
        self.audioConfig = audioConfig
    }
}

public enum RegionRecordingSelectionOutcome {
    case start(screen: NSScreen, rect: Rect2D, config: RegionRecordingSelectionConfig)
    case cancel
}

@MainActor
public final class RegionRecordingSelectionController {
    private var panels: [RegionRecordingPanel] = []
    private var isActive = false
    private var onComplete: ((RegionRecordingSelectionOutcome) -> Void)?

    public init() {}

    public func begin(
        audioConfig: RecordingAudioConfig,
        onComplete: @escaping @MainActor (RegionRecordingSelectionOutcome) -> Void
    ) {
        cancel(notify: false)
        self.onComplete = onComplete
        self.isActive = true
        NSApp.activate(ignoringOtherApps: true)
        NSCursor.crosshair.set()

        let mousePt = NSEvent.mouseLocation
        var keyPanel: RegionRecordingPanel?
        for screen in NSScreen.screens {
            let panel = RegionRecordingPanel(
                screen: screen,
                audioConfig: audioConfig,
                onAudioConfigChanged: { [weak self] config in
                    for other in self?.panels ?? [] where other.displayID != screen.displayID {
                        other.selectionView.updateAudioConfig(config)
                    }
                },
                onStart: { [weak self] screen, rect, config in
                    self?.finish(.start(screen: screen, rect: rect, config: config))
                },
                onCancel: { [weak self] in
                    self?.finish(.cancel)
                },
                onSelectionStartedOnScreen: { [weak self] displayID in
                    self?.clearSelectionOnOtherScreens(except: displayID)
                }
            )
            panel.orderFrontRegardless()
            panels.append(panel)
            if screen.frame.contains(mousePt) {
                keyPanel = panel
            }
        }
        if let target = keyPanel ?? panels.first {
            target.makeKeyAndOrderFront(nil)
            target.makeFirstResponder(target.selectionView)
        }
    }

    public func cancel(notify: Bool = true) {
        guard isActive || !panels.isEmpty else { return }
        isActive = false
        for panel in panels { panel.orderOut(nil) }
        panels.removeAll()
        NSCursor.arrow.set()
        let callback = onComplete
        onComplete = nil
        if notify { callback?(.cancel) }
    }

    private func finish(_ outcome: RegionRecordingSelectionOutcome) {
        guard isActive else { return }
        isActive = false
        for panel in panels { panel.orderOut(nil) }
        panels.removeAll()
        NSCursor.arrow.set()
        let callback = onComplete
        onComplete = nil
        callback?(outcome)
    }

    private func clearSelectionOnOtherScreens(except displayID: CGDirectDisplayID) {
        for panel in panels where panel.displayID != displayID {
            panel.selectionView.resetSelection()
        }
    }
}

@MainActor
private final class RegionRecordingPanel: NSPanel {
    let displayID: CGDirectDisplayID
    let selectionView: RegionRecordingSelectionView

    init(
        screen: NSScreen,
        audioConfig: RecordingAudioConfig,
        onAudioConfigChanged: @escaping @MainActor (RecordingAudioConfig) -> Void,
        onStart: @escaping @MainActor (NSScreen, Rect2D, RegionRecordingSelectionConfig) -> Void,
        onCancel: @escaping @MainActor () -> Void,
        onSelectionStartedOnScreen: @escaping @MainActor (CGDirectDisplayID) -> Void
    ) {
        self.displayID = screen.displayID
        self.selectionView = RegionRecordingSelectionView(
            frame: CGRect(origin: .zero, size: screen.frame.size),
            screen: screen,
            audioConfig: audioConfig,
            onAudioConfigChanged: onAudioConfigChanged,
            onStart: onStart,
            onCancel: onCancel,
            onSelectionStartedOnScreen: onSelectionStartedOnScreen
        )
        super.init(
            contentRect: screen.frame,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        level = OverlayWindowLevel.regionCapture.windowLevel
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle]
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = false
        acceptsMouseMovedEvents = true
        isReleasedWhenClosed = false
        contentView = selectionView
    }

    override var canBecomeKey: Bool { true }
}

@MainActor
final class RegionRecordingSelectionView: NSView {
    private let screen: NSScreen
    private var audioConfig: RecordingAudioConfig
    private let onAudioConfigChanged: @MainActor (RecordingAudioConfig) -> Void
    private let onStart: @MainActor (NSScreen, Rect2D, RegionRecordingSelectionConfig) -> Void
    private let onCancel: @MainActor () -> Void
    private let onSelectionStartedOnScreen: @MainActor (CGDirectDisplayID) -> Void

    private var selection = RegionSelectionSession()
    private var selectionStart: Point2D?
    private var windowFrames: [Rect2D] = []
    private var toolbarHostingView: NSHostingView<RegionRecordingPreRecordToolbar>!

    init(
        frame: NSRect,
        screen: NSScreen,
        audioConfig: RecordingAudioConfig,
        onAudioConfigChanged: @escaping @MainActor (RecordingAudioConfig) -> Void,
        onStart: @escaping @MainActor (NSScreen, Rect2D, RegionRecordingSelectionConfig) -> Void,
        onCancel: @escaping @MainActor () -> Void,
        onSelectionStartedOnScreen: @escaping @MainActor (CGDirectDisplayID) -> Void,
        windowFrames: [Rect2D]? = nil
    ) {
        self.screen = screen
        self.audioConfig = audioConfig
        self.onAudioConfigChanged = onAudioConfigChanged
        self.onStart = onStart
        self.onCancel = onCancel
        self.onSelectionStartedOnScreen = onSelectionStartedOnScreen
        super.init(frame: frame)
        if let windowFrames {
            self.windowFrames = windowFrames
        } else {
            Task { @MainActor [weak self] in
                let frames = await ShareableWindowService.windowFrames(on: screen)
                self?.windowFrames = frames
            }
        }
        let toolbar = RegionRecordingPreRecordToolbar(
            audioConfig: audioConfig,
            dimensionText: "",
            onToggleSystemAudio: { [weak self] in self?.toggleSystemAudio() },
            onToggleMicrophone: { [weak self] in self?.toggleMicrophone() },
            onToggleCursor: { [weak self] in self?.toggleCursor() },
            onStart: { [weak self] in self?.startRecording() },
            onCancel: { [weak self] in self?.onCancel() }
        )
        let hosting = NSHostingView(rootView: toolbar)
        hosting.isHidden = true
        toolbarHostingView = hosting
        addSubview(hosting)
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) unsupported") }

    override var acceptsFirstResponder: Bool { true }
    override var isOpaque: Bool { false }

    func updateAudioConfig(_ config: RecordingAudioConfig) {
        audioConfig = config
        refreshToolbar()
    }

    func resetSelection() {
        selectionStart = nil
        selection = RegionSelectionSession()
        toolbarHostingView.isHidden = true
        needsDisplay = true
    }

    private var boundsRect: Rect2D {
        Rect2D(x: 0, y: 0, width: Double(bounds.width), height: Double(bounds.height))
    }

    private func toggleSystemAudio() {
        audioConfig.captureSystemAudio.toggle()
        onAudioConfigChanged(audioConfig)
        refreshToolbar()
    }

    private func toggleMicrophone() {
        audioConfig.captureMicrophone.toggle()
        onAudioConfigChanged(audioConfig)
        refreshToolbar()
    }

    private func toggleCursor() {
        audioConfig.showCursor.toggle()
        onAudioConfigChanged(audioConfig)
        refreshToolbar()
    }

    private func startRecording() {
        guard let rect = selection.rect, selection.isAdjusting, !selection.isDragging else { return }
        onStart(screen, rect, RegionRecordingSelectionConfig(audioConfig: audioConfig))
    }

    private func dimensionLabel(for rect: Rect2D) -> String {
        let layout = RecordingGeometry.layout(
            selectionRect: rect,
            displaySize: screen.frame.size,
            backingScaleFactor: screen.backingScaleFactor
        )
        let pts = "\(Int(rect.width.rounded())) × \(Int(rect.height.rounded()))"
        let px = "\(layout.pixelSize.width) × \(layout.pixelSize.height)"
        return L10n.format("recording.selection.dimensions", pts, px)
    }

    private func refreshToolbar() {
        guard let rect = selection.rect, selection.isAdjusting, rect.width >= 8, rect.height >= 8, !selection.isDragging else {
            toolbarHostingView.isHidden = true
            return
        }
        toolbarHostingView.rootView = RegionRecordingPreRecordToolbar(
            audioConfig: audioConfig,
            dimensionText: dimensionLabel(for: rect),
            onToggleSystemAudio: { [weak self] in self?.toggleSystemAudio() },
            onToggleMicrophone: { [weak self] in self?.toggleMicrophone() },
            onToggleCursor: { [weak self] in self?.toggleCursor() },
            onStart: { [weak self] in self?.startRecording() },
            onCancel: { [weak self] in self?.onCancel() }
        )
        toolbarHostingView.isHidden = false
        layoutToolbar(near: rect)
    }

    private func layoutToolbar(near rect: Rect2D) {
        toolbarHostingView.layoutSubtreeIfNeeded()
        let size = toolbarHostingView.fittingSize
        let visible = bounds.intersection(screen.visibleFrame.offsetBy(dx: -screen.frame.minX, dy: -screen.frame.minY))
        let area = (visible.isEmpty ? bounds : visible).insetBy(dx: 8, dy: 8)
        let x = max(area.minX, min(rect.maxX - size.width, area.maxX - size.width))
        let below = rect.minY - size.height - 10
        let above = rect.maxY + 10
        let y = below >= area.minY ? below : (above + size.height <= area.maxY ? above : area.minY)
        toolbarHostingView.frame = CGRect(x: x, y: min(y, area.maxY - size.height), width: size.width, height: size.height)
    }

    override func mouseDown(with event: NSEvent) {
        if window?.isVisible == true { window?.makeKey() }
        window?.makeFirstResponder(self)
        let point = Point2D(convert(event.locationInWindow, from: nil))
        selectionStart = nil
        selection.setHoveredWindow(nil)
        if let handle = selection.handle(at: point) {
            selection.beginResize(handle)
        } else if selection.isAdjusting, selection.rect?.contains(point) == true {
            selection.beginMove(at: point)
        } else {
            onSelectionStartedOnScreen(screen.displayID)
            selectionStart = point
            selection.begin(at: point)
        }
        refreshToolbar()
        needsDisplay = true
    }

    override func mouseDragged(with event: NSEvent) {
        guard selection.isDragging else { return }
        let point = Point2D(convert(event.locationInWindow, from: nil))
        selection.setHoveredWindow(WindowSnapEngine.windowContaining(point, in: windowFrames))
        selection.update(to: point, in: boundsRect)
        needsDisplay = true
    }

    override func mouseUp(with event: NSEvent) {
        guard selection.isDragging else { return }
        let point = Point2D(convert(event.locationInWindow, from: nil))
        // Only a click selects a whole window. A drag may start and end inside it.
        if let start = selectionStart, start.distance(to: point) <= 3,
           let frame = WindowSnapEngine.windowContaining(start, in: windowFrames) {
            selection.setHoveredWindow(nil)
            selection.begin(at: Point2D(x: frame.minX, y: frame.minY))
            selection.update(to: Point2D(x: frame.maxX, y: frame.maxY), in: boundsRect)
        } else {
            selection.update(to: point, in: boundsRect)
        }
        selectionStart = nil
        selection.setHoveredWindow(nil)
        selection.endDrag()
        refreshToolbar()
        needsDisplay = true
    }

    override func mouseMoved(with event: NSEvent) {
        guard !selection.isAdjusting else { return }
        let point = Point2D(convert(event.locationInWindow, from: nil))
        selection.setHoveredWindow(WindowSnapEngine.windowContaining(point, in: windowFrames))
        needsDisplay = true
    }

    override func keyDown(with event: NSEvent) {
        if event.keyCode == 53 { onCancel(); return }
        guard event.modifierFlags.intersection([.command, .control, .option]).isEmpty else {
            super.keyDown(with: event)
            return
        }
        let step = event.modifierFlags.contains(.shift) ? 10.0 : 1.0
        switch event.keyCode {
        case 36, 76:
            if !event.isARepeat { startRecording() }
        case 49:
            selection.isSpaceHeld = true
        case 123...126 where !selection.isDragging:
            let dx = event.keyCode == 123 ? -step : (event.keyCode == 124 ? step : 0)
            let dy = event.keyCode == 125 ? -step : (event.keyCode == 126 ? step : 0)
            selection.nudge(dx: dx, dy: dy, in: boundsRect)
            refreshToolbar()
            needsDisplay = true
        default:
            super.keyDown(with: event)
        }
    }

    override func keyUp(with event: NSEvent) {
        if event.keyCode == 49 { selection.isSpaceHeld = false; return }
        super.keyUp(with: event)
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        RegionSelectionHUDRenderer.render(
            in: ctx,
            bounds: bounds,
            selectionRect: selection.rect,
            scale: Double(screen.backingScaleFactor),
            isAdjusting: selection.isAdjusting,
            hoveredWindowRect: selection.rect == nil ? selection.hoveredWindowRect : nil
        )
    }
}

private struct RegionRecordingPreRecordToolbar: View {
    let audioConfig: RecordingAudioConfig
    let dimensionText: String
    let onToggleSystemAudio: () -> Void
    let onToggleMicrophone: () -> Void
    let onToggleCursor: () -> Void
    let onStart: () -> Void
    let onCancel: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(dimensionText)
                .font(.system(size: 11, weight: .medium, design: .monospaced))
                .foregroundStyle(.white.opacity(0.92))
            HStack(spacing: 6) {
                RecordingToggleChip(
                    title: L10n.string("recording.toggle.system_audio"),
                    isOn: audioConfig.captureSystemAudio,
                    action: onToggleSystemAudio
                )
                RecordingToggleChip(
                    title: L10n.string("recording.toggle.microphone"),
                    isOn: audioConfig.captureMicrophone,
                    action: onToggleMicrophone
                )
                RecordingToggleChip(
                    title: L10n.string("recording.toggle.cursor"),
                    isOn: audioConfig.showCursor,
                    action: onToggleCursor
                )
            }
            HStack(spacing: 8) {
                Button(action: onStart) {
                    Text(L10n.string("recording.action.start"))
                        .font(.system(size: 12, weight: .semibold))
                        .foregroundStyle(.white)
                        .padding(.horizontal, 12)
                        .padding(.vertical, 6)
                        .background(Color.red, in: Capsule())
                }
                .buttonStyle(.plain)
                Button(action: onCancel) {
                    Text(L10n.string("recording.action.cancel"))
                        .font(.system(size: 12, weight: .medium))
                        .foregroundStyle(.white.opacity(0.9))
                }
                .buttonStyle(.plain)
            }
        }
        .padding(12)
        .background(Color(white: 0.08, opacity: 0.92), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Color.white.opacity(0.18)))
    }
}

private struct RecordingToggleChip: View {
    let title: String
    let isOn: Bool
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            Text(title)
                .font(.system(size: 10.5, weight: .semibold))
                .foregroundStyle(isOn ? Color.black : Color.white.opacity(0.85))
                .padding(.horizontal, 8)
                .padding(.vertical, 4)
                .background(isOn ? Color.white : Color.white.opacity(0.12), in: Capsule())
        }
        .buttonStyle(.plain)
    }
}