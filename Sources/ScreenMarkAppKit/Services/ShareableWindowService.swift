import AppKit
import Foundation
@preconcurrency import ScreenCaptureKit
import ScreenMarkCore

@MainActor
public enum ShareableWindowService {
    /// Fetches on-screen window bounds in AppKit screen-local coordinates for the given display.
    public static func windowFrames(on screen: NSScreen) async -> [Rect2D] {
        do {
            let content = try await SCShareableContent.excludingDesktopWindows(true, onScreenWindowsOnly: true)
            guard let display = content.displays.first(where: { $0.displayID == screen.displayID }) else { return [] }
            let ownPID = ProcessInfo.processInfo.processIdentifier
            return content.windows.compactMap { window -> Rect2D? in
                guard window.windowLayer == 0, window.owningApplication?.processID != ownPID else { return nil }
                return localWindowRect(window.frame, in: display.frame)
            }
        } catch {
            return []
        }
    }

    static func localWindowRect(_ frame: CGRect, in display: CGRect) -> Rect2D? {
        // ScreenCaptureKit uses a top-left origin. Clip before flipping to display-local AppKit coordinates.
        let clipped = frame.intersection(display)
        guard !clipped.isNull, clipped.width >= 40, clipped.height >= 40 else { return nil }
        return Rect2D(x: clipped.minX - display.minX, y: display.maxY - clipped.maxY,
                      width: clipped.width, height: clipped.height)
    }
}
