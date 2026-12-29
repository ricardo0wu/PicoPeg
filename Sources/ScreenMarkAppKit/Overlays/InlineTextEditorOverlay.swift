import AppKit
import Foundation
import ScreenMarkCore

private final class AnnotationTextField: NSTextField {
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        TextEditingShortcuts.perform(event, in: currentEditor()) || super.performKeyEquivalent(with: event)
    }
}

/// Shared multiline inline text editor for desktop, region and pinned annotations.
/// Handles adaptive light/dark glass vibrancy, auto-growing multiline sizing,
/// CJK IME `hasMarkedText()` protection, and live font/color updates.
@MainActor
public final class InlineTextEditorOverlay: NSObject, NSTextFieldDelegate {
    private static let placeholderFont = NSFont.systemFont(ofSize: 14)

    private var containerView: NSView?
    private var blurView: NSVisualEffectView?
    private var textField: NSTextField?
    private weak var hostView: NSView?
    private var canvasBounds: CGRect?

    private var origin: Point2D?
    private var currentStyle: StrokeColorStyle = .solid(.presentifyRed)
    private var currentFontSize: Double = 28.0
    private var editingExistingItem: AnnotationItem?

    public var onCommit: ((String, Point2D, Double, StrokeColorStyle, AnnotationItem?) -> Void)?
    public var onEscapeAfterCommit: (() -> Void)?
    var onHistoryChange: ((NSTextView?) -> Void)?

    public override init() {
        super.init()
    }

    public var isActive: Bool {
        textField != nil
    }

    public var editingItemID: UUID? {
        editingExistingItem?.id
    }

    public func contains(pointInHost point: CGPoint) -> Bool {
        guard let container = containerView else { return false }
        return container.frame.contains(point)
    }

    public func open(request: TextEditorRequest, in parentView: NSView, canvasBounds: CGRect? = nil) {
        dismissWithoutCommit()

        self.hostView = parentView
        self.canvasBounds = canvasBounds
        self.origin = request.origin
        self.currentStyle = request.style
        self.currentFontSize = request.fontSize
        self.editingExistingItem = request.editingItem

        let cgFontSize = CGFloat(request.fontSize)
        let padX: CGFloat = 14
        let padY: CGFloat = 8
        let font = NSFont.systemFont(ofSize: cgFontSize, weight: .semibold)
        let desiredSize = computeContainerSize(
            for: request.initialText,
            font: font,
            padX: padX,
            padY: padY,
            in: parentView.bounds
        )

        let clampedX = max(12.0, min(request.origin.x - Double(padX), Double(parentView.bounds.width) - Double(desiredSize.width) - 16.0))
        let firstLineTopY = request.origin.y + Double(cgFontSize) * 1.13 + Double(padY)
        let clampedTopY = min(Double(parentView.bounds.height) - 12.0, max(Double(desiredSize.height) + 12.0, firstLineTopY))
        let clampedY = max(12.0, clampedTopY - Double(desiredSize.height))

        let shadowWrapper = NSView(frame: CGRect(x: clampedX, y: clampedY, width: Double(desiredSize.width), height: Double(desiredSize.height)))
        shadowWrapper.wantsLayer = true
        shadowWrapper.shadow = {
            let s = NSShadow()
            s.shadowColor = NSColor.black.withAlphaComponent(0.32)
            s.shadowBlurRadius = 18
            s.shadowOffset = NSSize(width: 0, height: -6)
            return s
        }()

        let rgb = request.style.primaryColor
        let useLightGlass = isDarkInk(rgb)

        let blur = NSVisualEffectView(frame: shadowWrapper.bounds)
        blur.autoresizingMask = [.width, .height]
        blur.material = useLightGlass ? .popover : .hudWindow
        blur.appearance = NSAppearance(named: useLightGlass ? .aqua : .darkAqua)
        blur.blendingMode = .behindWindow
        blur.state = .active
        blur.wantsLayer = true
        blur.layer?.cornerRadius = 11
        blur.layer?.cornerCurve = .continuous
        blur.layer?.masksToBounds = true
        blur.layer?.borderWidth = 0.75
        blur.layer?.borderColor = (useLightGlass
            ? NSColor.black.withAlphaComponent(0.14)
            : NSColor.white.withAlphaComponent(0.28)).cgColor

        let field = AnnotationTextField(frame: NSRect(
            x: padX,
            y: padY - 2,
            width: desiredSize.width - padX * 2,
            height: desiredSize.height - padY * 2 + 2
        ))
        field.autoresizingMask = [.width, .height]
        field.isBordered = false
        field.isBezeled = false
        field.focusRingType = .none
        field.drawsBackground = false
        field.backgroundColor = .clear
        field.usesSingleLineMode = false
        field.maximumNumberOfLines = 0
        field.lineBreakMode = .byWordWrapping
        field.cell?.wraps = true
        field.cell?.isScrollable = false
        field.textColor = NSColor(cgColor: rgb.cgColor) ?? .labelColor
        field.font = font
        field.placeholderAttributedString = makePlaceholder(font: font, useLightGlass: useLightGlass)
        field.stringValue = request.initialText
        field.delegate = self

        blur.addSubview(field)
        shadowWrapper.addSubview(blur)
        parentView.addSubview(shadowWrapper)

        containerView = shadowWrapper
        blurView = blur
        textField = field

        parentView.needsDisplay = true
        parentView.window?.makeFirstResponder(field)

        if let editor = field.currentEditor() as? NSTextView {
            editor.insertionPointColor = NSColor(cgColor: rgb.cgColor) ?? .controlAccentColor
            if !request.initialText.isEmpty {
                editor.selectedRange = NSRange(location: (request.initialText as NSString).length, length: 0)
            }
            onHistoryChange?(editor)
        }
    }

    public func applyLiveStyleUpdate(fontSize: Double?, style: StrokeColorStyle?) {
        guard let field = textField,
              let container = containerView,
              let origin,
              let parentBounds = hostView?.bounds else { return }

        if let fontSize { currentFontSize = fontSize }
        if let style { currentStyle = style }

        let cgFontSize = CGFloat(currentFontSize)
        let padX: CGFloat = 14
        let padY: CGFloat = 8
        let font = NSFont.systemFont(ofSize: cgFontSize, weight: .semibold)
        let currentText = (field.currentEditor() as? NSTextView)?.string ?? field.stringValue
        let newSize = computeContainerSize(
            for: currentText,
            font: font,
            padX: padX,
            padY: padY,
            in: parentBounds
        )

        var frame = container.frame
        let topEdge = frame.maxY
        frame.size = newSize
        frame.origin.y = max(12, topEdge - newSize.height)
        frame.origin.x = max(12, min(origin.x - padX, parentBounds.width - 12 - newSize.width))
        if frame.maxY > parentBounds.height - 12 {
            frame.origin.y = max(12, parentBounds.height - 12 - newSize.height)
        }
        container.frame = frame

        let rgb = currentStyle.primaryColor
        let useLightGlass = isDarkInk(rgb)
        if let blur = blurView {
            blur.material = useLightGlass ? .popover : .hudWindow
            blur.appearance = NSAppearance(named: useLightGlass ? .aqua : .darkAqua)
            blur.layer?.borderColor = (useLightGlass
                ? NSColor.black.withAlphaComponent(0.14)
                : NSColor.white.withAlphaComponent(0.28)).cgColor
        }

        field.font = font
        field.textColor = NSColor(cgColor: rgb.cgColor) ?? .labelColor
        field.placeholderAttributedString = makePlaceholder(font: font, useLightGlass: useLightGlass)
        if let editor = field.currentEditor() as? NSTextView {
            editor.insertionPointColor = NSColor(cgColor: rgb.cgColor) ?? .controlAccentColor
        }
        hostView?.needsDisplay = true
    }

    @discardableResult
    public func commitIfActive() -> Bool {
        guard let field = textField, let origin else { return false }
        let rawText = (field.currentEditor() as? NSTextView)?.string ?? field.stringValue
        let existing = editingExistingItem
        let fontSize = currentFontSize
        let style = currentStyle
        let parent = hostView

        let finalOrigin = fittedOrigin(for: rawText, at: origin)
        dismissWithoutCommit()
        onCommit?(rawText, finalOrigin, fontSize, style, existing)
        if let parent {
            parent.window?.makeFirstResponder(parent)
            parent.needsDisplay = true
        }
        return true
    }

    public func dismissWithoutCommit() {
        if isActive { onHistoryChange?(nil) }
        containerView?.removeFromSuperview()
        containerView = nil
        blurView = nil
        textField = nil
        origin = nil
        canvasBounds = nil
        editingExistingItem = nil
    }

    /// Use the same font metrics as the rendered annotation, including baselines
    /// below the click for multiline text. A capture selection may be smaller than the host.
    private func fittedOrigin(for text: String, at point: Point2D) -> Point2D {
        guard let bounds = canvasBounds ?? hostView?.bounds, !bounds.isEmpty else { return point }
        let content = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !content.isEmpty else { return point }
        let item = AnnotationItem(
            geometry: .text(origin: point, content: content, fontSize: currentFontSize),
            style: currentStyle, lineWidth: 0
        )
        let box = GeometryEngine.boundingBox(of: item)
        // Keep the start of oversized text visible when the whole block cannot fit.
        let x = max(bounds.minX, min(box.minX, bounds.maxX - box.width))
        let y = min(bounds.maxY, max(box.maxY, bounds.minY + box.height))
        return Point2D(x: point.x + (x - box.minX), y: point.y + (y - box.maxY))
    }

    public func controlTextDidChange(_ obj: Notification) {
        resizeContainerToFit()
        onHistoryChange?(textField?.currentEditor() as? NSTextView)
    }

    public func control(_ control: NSControl, textView: NSTextView, doCommandBy commandSelector: Selector) -> Bool {
        // Respect active Chinese/CJK IME composition before treating Return or Esc as commit/cancel
        if textView.hasMarkedText() {
            return false
        }
        if commandSelector == #selector(NSResponder.insertNewline(_:)) {
            if NSApp.currentEvent?.modifierFlags.contains(.shift) == true {
                textView.insertNewlineIgnoringFieldEditor(nil)
                resizeContainerToFit()
                return true
            }
            commitIfActive()
            return true
        }
        if commandSelector == #selector(NSResponder.insertLineBreak(_:)) {
            textView.insertNewlineIgnoringFieldEditor(nil)
            resizeContainerToFit()
            return true
        }
        if commandSelector == #selector(NSResponder.cancelOperation(_:)) {
            commitIfActive()
            onEscapeAfterCommit?()
            return true
        }
        return false
    }

    private func resizeContainerToFit() {
        guard let field = textField,
              let container = containerView,
              let origin,
              let parentBounds = hostView?.bounds else { return }
        let font = field.font ?? NSFont.systemFont(ofSize: CGFloat(currentFontSize), weight: .semibold)
        let currentText = (field.currentEditor() as? NSTextView)?.string ?? field.stringValue
        let newSize = computeContainerSize(
            for: currentText,
            font: font,
            padX: 14,
            padY: 8,
            in: parentBounds
        )
        var frame = container.frame
        if abs(frame.width - newSize.width) > 2 || abs(frame.height - newSize.height) > 2 {
            let topEdge = frame.maxY
            frame.size = newSize
            frame.origin.y = max(12, topEdge - newSize.height)
            frame.origin.x = max(12, min(origin.x - 14, parentBounds.width - 12 - newSize.width))
            if frame.maxY > parentBounds.height - 12 {
                frame.origin.y = max(12, parentBounds.height - 12 - newSize.height)
            }
            container.frame = frame
        }
    }

    private func computeContainerSize(
        for text: String,
        font: NSFont,
        padX: CGFloat,
        padY: CGFloat,
        in parentBounds: NSRect
    ) -> NSSize {
        let lines = text.isEmpty
            ? [L10n.string("text_input.placeholder")]
            : text.split(separator: "\n", omittingEmptySubsequences: false).map(String.init)
        let widthFont = text.isEmpty ? Self.placeholderFont : font
        var maxLineW: CGFloat = 0
        for line in lines {
            let sample = line.isEmpty ? " " : line
            let w = (sample as NSString).size(withAttributes: [.font: widthFont]).width
            maxLineW = max(maxLineW, w)
        }
        let minW = min(168.0, max(64.0, parentBounds.width - 24.0))
        let maxBoundW = max(minW, parentBounds.width - 24.0)
        let width = min(maxBoundW, max(minW, ceil(maxLineW) + padX * 2 + 36.0))
        let lineCount = max(1, lines.count)
        let maxAvailH = max(36.0, parentBounds.height - 24.0)
        let height = min(maxAvailH, CGFloat(lineCount) * lineHeight(for: font) + ceil(font.pointSize * 0.12) + padY * 2)
        return NSSize(width: width, height: height)
    }

    private func lineHeight(for font: NSFont) -> CGFloat {
        ceil(font.pointSize * 1.30)
    }

    private func isDarkInk(_ rgb: RGBAColor) -> Bool {
        let luminance = 0.2126 * rgb.red + 0.7152 * rgb.green + 0.0722 * rgb.blue
        return luminance < 0.26
    }

    private func makePlaceholder(font: NSFont, useLightGlass: Bool) -> NSAttributedString {
        // Center the hint within the first annotation line without resizing the caret.
        let offset = (lineHeight(for: Self.placeholderFont) - lineHeight(for: font)) / 2
        return NSAttributedString(
            string: L10n.string("text_input.placeholder"),
            attributes: [
                .font: Self.placeholderFont,
                .baselineOffset: offset,
                .foregroundColor: useLightGlass
                    ? NSColor.black.withAlphaComponent(0.32)
                    : NSColor.white.withAlphaComponent(0.42)
            ]
        )
    }
}
