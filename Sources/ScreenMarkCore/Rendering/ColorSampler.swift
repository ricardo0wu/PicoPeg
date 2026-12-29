import CoreGraphics
import Foundation

public struct SampledColor: Equatable, Sendable {
    public var red: UInt8
    public var green: UInt8
    public var blue: UInt8
    public var alpha: UInt8

    public init(red: UInt8, green: UInt8, blue: UInt8, alpha: UInt8 = 255) {
        self.red = red
        self.green = green
        self.blue = blue
        self.alpha = alpha
    }

    public var rgbString: String { "RGB(\(red), \(green), \(blue))" }

    public var hexString: String {
        String(format: "#%02X%02X%02X", red, green, blue)
    }
}

/// Samples a single pixel from a frozen snapshot in AppKit view coordinates (bottom-left origin).
public enum ColorSampler {
    public static func sample(
        from image: CGImage,
        atViewPoint point: Point2D,
        viewSize: CGSize,
        backingScale: Double = 2.0
    ) -> SampledColor? {
        // Mouse tracking and drags can cross the view boundary before the selection is clamped.
        guard viewSize.width.isFinite, viewSize.height.isFinite,
              backingScale.isFinite, backingScale > 0,
              point.x >= 0, point.x < viewSize.width,
              point.y >= 0, point.y < viewSize.height else { return nil }

        let crop = GeometryEngine.pixelCropRect(
            forAppKitRect: Rect2D(x: point.x, y: point.y, width: 1, height: 1),
            inScreenSize: viewSize,
            scale: backingScale
        )
        // An empty intersection can be CGRect.null, whose origin is infinite.
        guard !crop.isNull, !crop.isEmpty,
              let px = Int(exactly: crop.origin.x), let py = Int(exactly: crop.origin.y),
              px >= 0, py >= 0, px < image.width, py < image.height else { return nil }

        guard let data = image.dataProvider?.data,
              let ptr = CFDataGetBytePtr(data) else { return nil }
        let bpp = image.bitsPerPixel / 8
        let bytesPerRow = image.bytesPerRow
        let offset = py * bytesPerRow + px * bpp
        guard offset <= CFDataGetLength(data) - bpp else { return nil }

        switch bpp {
        case 4:
            return SampledColor(red: ptr[offset], green: ptr[offset + 1], blue: ptr[offset + 2], alpha: ptr[offset + 3])
        case 3:
            return SampledColor(red: ptr[offset], green: ptr[offset + 1], blue: ptr[offset + 2])
        default:
            return nil
        }
    }
}
