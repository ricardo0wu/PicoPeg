import AppKit
import Foundation
import ScreenMarkCore

@MainActor
public final class RecordingWorkflowCoordinator {
    public let selectionController = RegionRecordingSelectionController()
    public let hudController = RecordingHUDController()

    private let recordingService: any ScreenRecordingServicing
    private let permissions: any PermissionChecking
    private let pasteboard: any PasteboardWriting
    private let getState: () -> PresentationCoordinatorState
    private let mutateState: ((inout PresentationCoordinatorState) -> Void) -> Void
    private let getSettings: () -> AppSettings
    private let excludedWindowNumbersProvider: () -> Set<Int>
    private let capturePreviousAppFocus: () -> Void
    private let restorePreviousAppFocus: () -> Void
    private let showBanner: (String) -> Void
    private let hangRecordingVideo: ((RecordingResult, Bool) -> URL?)?

    private var startup: Task<Void, Never>?
    private(set) var isFinishing = false
    private var preservesOriginal = false
    private var activeScreen: NSScreen?
    private var activeRect: Rect2D?
    private var activeAudioConfig: RecordingAudioConfig?

    public var isRecordingActive: Bool {
        recordingService.isRecording
    }

    public var recordingWindowNumbers: Set<Int> {
        hudController.windowNumbers
    }

    public init(
        recordingService: any ScreenRecordingServicing,
        permissions: any PermissionChecking,
        pasteboard: any PasteboardWriting,
        getState: @escaping () -> PresentationCoordinatorState,
        mutateState: @escaping ((inout PresentationCoordinatorState) -> Void) -> Void,
        getSettings: @escaping () -> AppSettings,
        excludedWindowNumbersProvider: @escaping () -> Set<Int>,
        capturePreviousAppFocus: @escaping () -> Void,
        restorePreviousAppFocus: @escaping () -> Void,
        showBanner: @escaping (String) -> Void,
        hangRecordingVideo: ((RecordingResult, Bool) -> URL?)? = nil
    ) {
        self.recordingService = recordingService
        self.permissions = permissions
        self.pasteboard = pasteboard
        self.getState = getState
        self.mutateState = mutateState
        self.getSettings = getSettings
        self.excludedWindowNumbersProvider = excludedWindowNumbersProvider
        self.capturePreviousAppFocus = capturePreviousAppFocus
        self.restorePreviousAppFocus = restorePreviousAppFocus
        self.showBanner = showBanner
        self.hangRecordingVideo = hangRecordingVideo
    }

    public func beginRegionRecordingSelection() {
        if getState().isRegionRecordingActive {
            Task { await stopAndSave() }
            return
        }
        if getState().isRegionRecordingSelectionActive {
            cancelSelection()
            return
        }
        if getState().isRegionCaptureActive { return }

        let initial = getState()
        let wasAnnotating = initial.isAnnotating || initial.isWhiteboardActive
        if !wasAnnotating { capturePreviousAppFocus() }
        var began = false
        mutateState { began = $0.beginRegionRecordingSelection() != nil }
        guard began else { return }

        let config = getSettings().recordingAudioConfig
        selectionController.begin(audioConfig: config) { [weak self] outcome in
            self?.handleSelectionOutcome(outcome)
        }
    }

    public func beginRecordingHandoff(screen: NSScreen, rect: Rect2D, audioConfig: RecordingAudioConfig? = nil) {
        let settings = getSettings()
        let config = audioConfig ?? settings.recordingAudioConfig
        var began = false
        mutateState { began = $0.beginRegionRecordingSelection() != nil }
        guard began else { return }
        mutateState { _ = $0.beginRegionRecording() }
        beginStartup(on: screen, rect: rect, audioConfig: config)
    }

    private func handleSelectionOutcome(_ outcome: RegionRecordingSelectionOutcome) {
        switch outcome {
        case .cancel:
            cancelSelection()
        case .start(let screen, let rect, let config):
            mutateState { _ = $0.beginRegionRecording() }
            beginStartup(on: screen, rect: rect, audioConfig: config.audioConfig)
        }
    }

    private func beginStartup(on screen: NSScreen, rect: Rect2D, audioConfig: RecordingAudioConfig) {
        startup = Task { [weak self] in
            guard let self else { return }
            defer { self.startup = nil }
            await self.startRecording(on: screen, rect: rect, audioConfig: audioConfig)
        }
    }

    private func cancelSelection() {
        selectionController.cancel(notify: false)
        var ctx: SuspendedCaptureContext?
        mutateState { ctx = $0.cancelRegionRecording() }
        if let ctx { restoreFocusIfNeeded(ctx) }
    }

    private func startRecording(on screen: NSScreen, rect: Rect2D, audioConfig: RecordingAudioConfig) async {
        activeScreen = screen
        activeRect = rect
        activeAudioConfig = audioConfig

        if !permissions.hasScreenRecordingPermission {
            _ = permissions.requestScreenRecordingPermission()
        }

        let settings = getSettings()
        preservesOriginal = settings.customRecordingDirectoryPath != nil
        let dirPath = (settings.effectiveRecordingDirectoryPath as NSString).expandingTildeInPath
        let dirURL = URL(fileURLWithPath: dirPath, isDirectory: true)
        do {
            try FileManager.default.createDirectory(at: dirURL, withIntermediateDirectories: true)
        } catch {
            showBanner(L10n.format("recording.banner.failed", error.localizedDescription))
            cancelActiveRecording(restoreState: true)
            return
        }
        let fileURL = RecordingOutputNaming.resolveUniqueURL(
            in: dirURL,
            baseFilename: RecordingOutputNaming.makeFilename()
        )

        hudController.show(
            screen: screen,
            selectionRect: rect,
            starting: true,
            onPause: { [weak self] in Task { await self?.pauseRecording() } },
            onResume: { [weak self] in Task { await self?.resumeRecording() } },
            onStop: { [weak self] in Task { await self?.stopAndSave() } },
            onCancel: { [weak self] in Task { await self?.cancelRecording() } },
            onRegionChanged: { [weak self] newRect, isFinal in
                self?.handleRecordingRegionChanged(newRect, isFinal: isFinal)
            }
        )

        var excluded = excludedWindowNumbersProvider()
        excluded.formUnion(recordingWindowNumbers)

        do {
            try await recordingService.start(
                screen: screen,
                selectionRect: rect,
                audioConfig: audioConfig,
                excludedWindowNumbers: excluded,
                outputURL: fileURL
            )
            hudController.recordingDidStart()
        } catch RecordingServiceError.microphonePermissionDenied {
            hudController.hide()
            guard !isFinishing else {
                cancelActiveRecording(restoreState: true)
                return
            }
            switch microphoneDeniedChoice() {
            case .recordWithoutMicrophone:
                var cfg = audioConfig
                cfg.captureMicrophone = false
                await startRecording(on: screen, rect: rect, audioConfig: cfg)
            case .openSettings, .cancel:
                hudController.hide()
                cancelActiveRecording(restoreState: true)
            }
            return
        } catch {
            hudController.hide()
            showBanner(L10n.format("recording.banner.failed", error.localizedDescription))
            cancelActiveRecording(restoreState: true)
            return
        }
    }

    private func pauseRecording() async {
        guard !isFinishing, startup == nil, recordingService.isRecording else { return }
        await recordingService.pause()
        hudController.setPaused(true)
    }

    private func resumeRecording() async {
        guard !isFinishing, startup == nil, recordingService.isRecording else { return }
        await recordingService.resume()
        hudController.setPaused(false)
    }

    func handleRecordingRegionChanged(_ newRect: Rect2D, isFinal: Bool = false) {
        guard !isFinishing, startup == nil, recordingService.isRecording else { return }
        activeRect = newRect
        Task { [weak self] in
            guard let self, !self.isFinishing else { return }
            do {
                try await self.recordingService.updateRegion(newRect, isFinal: isFinal)
            } catch {
                if isFinal, self.recordingService.isRecording, !self.isFinishing {
                    self.showBanner(L10n.string("recording.banner.move_failed"))
                }
            }
        }
    }

    public func stopAndSave() async {
        await finish(discard: false)
    }

    public func cancelRecording() async {
        await finish(discard: true)
    }

    private func finish(discard: Bool) async {
        guard getState().isRegionRecordingActive, !isFinishing else { return }
        isFinishing = true
        defer { isFinishing = false }
        // Permission checks and stream creation can outlive a quick second hotkey press.
        await startup?.value
        guard getState().isRegionRecordingActive else { return }
        hudController.hide()
        if discard {
            await recordingService.cancel()
            cancelActiveRecording(restoreState: true)
            showBanner(L10n.string("recording.banner.discarded"))
            return
        }
        do {
            let result = try await recordingService.stop()
            finishRecordingState()
            presentCompletion(for: result)
        } catch RecordingServiceError.noFramesCaptured {
            showBanner(L10n.string("error.recording.no_frames_captured"))
            cancelActiveRecording(restoreState: true)
        } catch {
            showBanner(L10n.format("recording.banner.failed", error.localizedDescription))
            cancelActiveRecording(restoreState: true)
        }
    }

    private func cancelActiveRecording(restoreState: Bool) {
        hudController.hide()
        activeScreen = nil
        activeRect = nil
        activeAudioConfig = nil
        if restoreState {
            var ctx: SuspendedCaptureContext?
            mutateState { ctx = $0.cancelRegionRecording() }
            if let ctx { restoreFocusIfNeeded(ctx) }
        }
    }

    private func finishRecordingState() {
        activeScreen = nil
        activeRect = nil
        activeAudioConfig = nil
        var ctx: SuspendedCaptureContext?
        mutateState { ctx = $0.finishRegionRecording() }
        if let ctx { restoreFocusIfNeeded(ctx) }
    }

    private func restoreFocusIfNeeded(_ ctx: SuspendedCaptureContext) {
        if !ctx.wasAnnotating { restorePreviousAppFocus() }
    }

    func copyRecordingFileToPasteboard(_ fileURL: URL) {
        let copied = FileManager.default.fileExists(atPath: fileURL.path) && pasteboard.writeFileURLs([fileURL]) == 1
        showBanner(L10n.string(copied ? "recording.banner.copied" : "recording.banner.copy_failed"))
    }

    private func presentCompletion(for result: RecordingResult) {
        let shelfURL = hangRecordingVideo?(result, preservesOriginal)
        let fileURL = preservesOriginal ? result.fileURL : (shelfURL ?? result.fileURL)
        guard FileManager.default.fileExists(atPath: fileURL.path) else {
            showBanner(L10n.string("recording.banner.missing"))
            return
        }
        if getSettings().recordingAutoCopyToClipboard {
            let copied = pasteboard.writeFileURLs([fileURL]) == 1
            showBanner(L10n.string(copied ? "recording.banner.saved_and_copied" : "recording.banner.saved_copy_failed"))
        } else {
            showBanner(L10n.string("recording.banner.saved_only"))
        }
        let displayResult = RecordingResult(
            fileURL: fileURL,
            duration: result.duration,
            pixelWidth: result.pixelWidth,
            pixelHeight: result.pixelHeight,
            fileSizeBytes: result.fileSizeBytes
        )
        RecordingCompletionPanel.show(
            for: displayResult,
            onCopy: { [weak self] in self?.copyRecordingFileToPasteboard(fileURL) }
        )
    }

    private enum MicrophoneDeniedChoice {
        case openSettings
        case recordWithoutMicrophone
        case cancel
    }

    private func microphoneDeniedChoice() -> MicrophoneDeniedChoice {
        let alert = NSAlert()
        alert.messageText = L10n.string("recording.alert.mic_denied.title")
        alert.informativeText = L10n.string("recording.alert.mic_denied.message")
        alert.addButton(withTitle: L10n.string("recording.alert.mic_denied.open_settings"))
        alert.addButton(withTitle: L10n.string("recording.alert.mic_denied.record_without_mic"))
        alert.addButton(withTitle: L10n.string("recording.action.cancel"))
        NSApp.activate(ignoringOtherApps: true)
        let response = alert.runModal()
        switch response {
        case .alertFirstButtonReturn:
            if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Microphone") {
                NSWorkspace.shared.open(url)
            }
            return .openSettings
        case .alertSecondButtonReturn:
            return .recordWithoutMicrophone
        default:
            return .cancel
        }
    }
}