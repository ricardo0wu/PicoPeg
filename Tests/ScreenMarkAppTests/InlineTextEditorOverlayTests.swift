import AppKit
import ScreenMarkCore
import Testing
@testable import ScreenMarkAppKit

@MainActor
struct InlineTextEditorOverlayTests {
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
