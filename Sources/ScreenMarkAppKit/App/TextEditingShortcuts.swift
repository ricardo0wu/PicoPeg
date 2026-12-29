import AppKit
import ScreenMarkCore

extension NSEvent.ModifierFlags {
    var shortcutModifiers: ModifierFlagsModel {
        var result: ModifierFlagsModel = []
        if contains(.command) { result.insert(.command) }
        if contains(.control) { result.insert(.control) }
        if contains(.option) { result.insert(.option) }
        if contains(.shift) { result.insert(.shift) }
        return result
    }
}

/// ScreenMark runs without an Edit menu. Route both window events and registered
/// global shortcuts to the focused text view before handling canvas commands.
@MainActor
enum TextEditingShortcuts {
    static func perform(_ event: NSEvent, in responder: NSResponder?) -> Bool {
        guard let key = event.charactersIgnoringModifiers else { return false }
        return perform(key, modifiers: event.modifierFlags.shortcutModifiers, in: responder)
    }

    static func perform(_ combo: KeyCombo, in responder: NSResponder?) -> Bool {
        perform(KeyCombo.keyName(for: combo.keyCode), modifiers: combo.modifiers, in: responder)
    }

    private static func perform(_ key: String, modifiers: ModifierFlagsModel, in responder: NSResponder?) -> Bool {
        guard let editor = responder as? NSTextView, editor.isEditable else { return false }
        switch (modifiers, key.lowercased()) {
        case (.command, "a"), (.control, "a"): editor.selectAll(nil)
        case (.command, "c"), (.control, "c"): editor.copy(nil)
        case (.command, "x"), (.control, "x"): editor.cut(nil)
        case (.command, "v"), (.control, "v"): editor.paste(nil)
        case ([.command, .shift], "v"), ([.control, .shift], "v"), ([.command, .option, .shift], "v"):
            editor.pasteAsPlainText(nil)
        case (.command, "z"), (.control, "z"):
            if let history = editor.undoManager, history.canUndo {
                history.undo()
                editor.didChangeText()
            }
        case ([.command, .shift], "z"), ([.control, .shift], "z"), (.command, "y"), (.control, "y"):
            if let history = editor.undoManager, history.canRedo {
                history.redo()
                editor.didChangeText()
            }
        default: return false
        }
        // An empty text history must not undo or redo an annotation on the canvas.
        return true
    }
}
