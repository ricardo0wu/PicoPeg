import AppKit
import ScreenMarkCore
import Testing
@testable import ScreenMarkAppKit

@MainActor
struct InlineTextEditorOverlayTests {
    private func makePanel() -> NSPanel {
        _ = NSApplication.shared
        return NSPanel(
            contentRect: NSRect(x: 0, y: 0, width: 900, height: 600),
            styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false
        )
    }

    private func press(_ key: String, _ modifiers: NSEvent.ModifierFlags, in panel: NSPanel) throws -> Bool {
        let codes: [String: UInt16] = ["a": 0, "z": 6, "x": 7, "c": 8, "v": 9, "y": 16]
        let code = try #require(codes[key])
        let ascii = try #require(key.utf8.first)
        let chars = modifiers.contains(.shift) ? key.uppercased() : key
        let event = try #require(NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: modifiers, timestamp: 0,
            windowNumber: panel.windowNumber, context: nil,
            characters: modifiers.contains(.control) ? String(UnicodeScalar(ascii & 31)) : chars,
            charactersIgnoringModifiers: chars, isARepeat: false, keyCode: code
        ))
        return panel.performKeyEquivalent(with: event)
    }

    @Test("Paste replaces a selection, resizes multiline text and stops when focus leaves")
    func pasteShortcuts() throws {
        let window = makePanel()
        let input = PasteFieldEditor()
        input.isFieldEditor = true
        window.delegate = input
        defer { input.pasteboard.releaseGlobally() }
        let host = try #require(window.contentView)
        let editor = InlineTextEditorOverlay()
        editor.open(request: TextEditorRequest(
            origin: Point2D(x: 100, y: 180), initialText: "甲乙丙",
            fontSize: 28, style: .solid(.presentifyRed)
        ), in: host)
        try #require(window.firstResponder === input)
        let container = try #require(host.subviews.first)
        let initialHeight = container.frame.height

        input.pasteboard.setString("第一行\n第二行", forType: .string)
        input.selectedRange = NSRange(location: 1, length: 1)
        #expect(try press("v", .command, in: window))
        #expect(input.string == "甲第一行\n第二行丙")
        #expect(container.frame.height > initialHeight)
        #expect(try press("z", .command, in: window))
        #expect(input.string == "甲乙丙")
        #expect(container.frame.height == initialHeight)
        #expect(try press("z", [.shift, .command], in: window))
        #expect(input.string == "甲第一行\n第二行丙")

        input.pasteboard.clearContents()
        input.pasteboard.setString("🙂", forType: .string)
        #expect(try press("v", .control, in: window))
        #expect(input.string == "甲第一行\n第二行🙂丙")
        #expect(try !press("v", [], in: window))
        #expect(try !press("v", [.option, .command], in: window))
        #expect(try !press("z", [.command, .control], in: window))

        try #require(window.makeFirstResponder(nil))
        #expect(try !press("v", .command, in: window))
        #expect(try !press("z", .control, in: window))

        var committed: String?
        editor.onCommit = { text, _, _, _, _ in committed = text }
        editor.commitIfActive()
        #expect(committed == "甲第一行\n第二行🙂丙")
    }

    @Test("Select all, copy, cut and paste preserve Unicode text",
          arguments: [NSEvent.ModifierFlags.command, .control])
    func clipboardShortcuts(modifier: NSEvent.ModifierFlags) throws {
        let window = makePanel()
        let input = PasteFieldEditor()
        input.isFieldEditor = true
        window.delegate = input
        defer { input.pasteboard.releaseGlobally() }
        let editor = InlineTextEditorOverlay()
        let contents = "文字🙂\n第二行"
        editor.open(request: TextEditorRequest(
            origin: Point2D(x: 100, y: 180), initialText: contents,
            fontSize: 28, style: .solid(.presentifyRed)
        ), in: try #require(window.contentView))
        defer { editor.dismissWithoutCommit() }
        try #require(window.firstResponder === input)
        #expect(try press("a", modifier, in: window))
        #expect(input.selectedRange() == NSRange(location: 0, length: contents.utf16.count))
        #expect(try press("c", modifier, in: window))
        #expect(input.pasteboard.string(forType: .string) == contents)
        #expect(input.string == contents)
        input.selectedRange = NSRange(location: 2, length: 2)
        #expect(try press("x", modifier, in: window))
        #expect(input.pasteboard.string(forType: .string) == "🙂")
        #expect(input.string == "文字\n第二行")
        #expect(try press("z", modifier, in: window))
        #expect(input.string == contents)
        #expect(try press("y", modifier, in: window))
        #expect(input.string == "文字\n第二行")
        #expect(try press("v", [modifier, .shift], in: window))
        #expect(input.string == contents)
        #expect(editor.isActive)
    }

    @Test("Registered Ctrl+A and Ctrl+Z act on editable text only")
    func globalEditingShortcuts() throws {
        let panel = makePanel()
        let overlay = InlineTextEditorOverlay()
        overlay.open(request: TextEditorRequest(
            origin: Point2D(x: 100, y: 180), initialText: "原文",
            fontSize: 28, style: .solid(.presentifyRed)
        ), in: try #require(panel.contentView))
        let input = try #require(panel.firstResponder as? NSTextView)
        let settings = AppSettings()
        let selectAll = settings.shortcut(for: .toggleAnnotate)
        let undo = settings.shortcut(for: .toggleZoom)
        #expect(TextEditingShortcuts.perform(selectAll, in: input))
        #expect(input.selectedRange() == NSRange(location: 0, length: 2))
        input.insertText("新内容", replacementRange: input.selectedRange())
        #expect(TextEditingShortcuts.perform(undo, in: input))
        #expect(input.string == "原文")
        #expect(!TextEditingShortcuts.perform(settings.shortcut(for: .captureRegion), in: input))
        overlay.commitIfActive()
        #expect(!TextEditingShortcuts.perform(undo, in: panel.firstResponder))
        let readOnly = NSTextView()
        readOnly.isEditable = false
        #expect(!TextEditingShortcuts.perform(selectAll, in: readOnly))
    }

    @Test("Undo and redo stay inside each field editing session even when history is exhausted",
          arguments: [NSEvent.ModifierFlags.command, .control])
    func typingHistory(modifier: NSEvent.ModifierFlags) throws {
        let window = makePanel()
        let editor = InlineTextEditorOverlay()
        let host = try #require(window.contentView)
        for original in ["已有文字", "另一条标注"] {
            editor.open(request: TextEditorRequest(
                origin: Point2D(x: 100, y: 180), initialText: original,
                fontSize: 28, style: .solid(.presentifyRed)
            ), in: host)
            let input = try #require(window.firstResponder as? NSTextView)
            #expect(try press("z", modifier, in: window))
            #expect(input.string == original)
            input.insertText("🙂", replacementRange: input.selectedRange())
            #expect(try press("z", modifier, in: window))
            #expect(input.string == original)
            #expect(try press("z", [modifier, .shift], in: window))
            #expect(input.string == original + "🙂")
            #expect(try press("z", modifier, in: window))
            #expect(try press("y", modifier, in: window))
            #expect(input.string == original + "🙂")
            #expect(editor.commitIfActive())
            #expect(try !press("z", .command, in: window))
        }
    }

    @Test("Empty editor keeps a compact hint while annotations use the selected size")
    func placeholderUsesIndependentFont() throws {
        let host = NSView(frame: NSRect(x: 0, y: 0, width: 900, height: 600))
        let editor = InlineTextEditorOverlay()
        editor.open(request: TextEditorRequest(
            origin: Point2D(x: 100, y: 180), initialText: "",
            fontSize: 28, style: .solid(.presentifyRed)
        ), in: host)
        let container = try #require(host.subviews.first)
        let field = try #require(container.subviews.first?.subviews.first as? NSTextField)
        let initialWidth = container.frame.width
        let hint = try #require(field.placeholderAttributedString)
        #expect((hint.attribute(.font, at: 0, effectiveRange: nil) as? NSFont)?.pointSize == 14)
        #expect(field.font?.pointSize == 28)

        editor.applyLiveStyleUpdate(fontSize: 72, style: .solid(.presentifyBlack))
        let updatedHint = try #require(field.placeholderAttributedString)
        #expect((updatedHint.attribute(.font, at: 0, effectiveRange: nil) as? NSFont)?.pointSize == 14)
        #expect(container.frame.width == initialWidth)
        #expect(field.font?.pointSize == 72)

        var result: (String, Double)?
        editor.onCommit = { text, _, size, _, _ in result = (text, size) }
        field.stringValue = "重点"
        editor.commitIfActive()
        #expect(result?.0 == "重点")
        #expect(result?.1 == 72)
    }
}

// Exercise AppKit's text insertion without reading or replacing the user's clipboard.
private final class PasteFieldEditor: NSTextView, NSWindowDelegate {
    let pasteboard = NSPasteboard.withUniqueName()

    func windowWillReturnFieldEditor(_ sender: NSWindow, to client: Any?) -> Any? { self }

    override func copy(_ sender: Any?) {
        _ = writeSelection(to: pasteboard, types: writablePasteboardTypes)
    }

    override func cut(_ sender: Any?) {
        copy(sender)
        deleteBackward(sender)
    }

    override func pasteAsPlainText(_ sender: Any?) {
        paste(sender)
    }

    override func paste(_ sender: Any?) {
        _ = readSelection(from: pasteboard, type: .string)
    }
}
