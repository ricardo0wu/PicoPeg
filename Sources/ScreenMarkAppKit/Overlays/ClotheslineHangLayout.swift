import SwiftUI

/// The rope stays in viewport coordinates. Only the strip holding the cards scrolls.
struct ClotheslineHangLayout {
  static let cardWidth: CGFloat = 84
  static let cardStep: CGFloat = cardWidth + 20
  static let ropeEndInset: CGFloat = 28
  static let trailingControlsWidth: CGFloat = 90
  static let controlsGap: CGFloat = 12
  static let sidePadding: CGFloat = 10
  static let hangAreaHeight: CGFloat = 138

  let screenWidth: CGFloat
  let itemCount: Int

  var ropeWidth: CGFloat { screenWidth / 2 }
  var expandedPanelWidth: CGFloat {
    ropeWidth + Self.sidePadding * 2 + Self.controlsGap + Self.trailingControlsWidth
  }

  var contentWidth: CGFloat {
    let strip = Self.cardWidth + CGFloat(max(0, itemCount - 1)) * Self.cardStep
    return max(ropeWidth, strip + Self.ropeEndInset * 2)
  }

  func cardCenterX(index: Int) -> CGFloat {
    contentWidth / 2 + (CGFloat(index) - CGFloat(itemCount - 1) / 2) * Self.cardStep
  }
}

/// A short damped swing. The gust reaches the far end a little later than the near end.
struct ClotheslineBreeze {
  static let interval: ClosedRange<TimeInterval> = 5...6
  static let duration: TimeInterval = 2.2
  static let still = ClotheslineBreeze(elapsed: 0, strength: 0)

  let elapsed: TimeInterval
  let strength: CGFloat

  func sway(at fraction: CGFloat) -> CGFloat {
    guard strength != 0, elapsed > 0, elapsed < Self.duration else { return 0 }
    let x = min(max(fraction, 0), 1)
    let travel = 0.28
    let delay = travel * (strength > 0 ? x : 1 - x)
    let phase = (elapsed - delay) / (Self.duration - travel)
    guard phase > 0, phase < 1 else { return 0 }
    let envelope = (1 - exp(-22 * phase)) * (1 - phase) * (1 - phase)
    return strength * envelope * sin(4 * .pi * phase)
  }
}

struct ClotheslineRopeCurve {
  let width: CGFloat
  let baselineY: CGFloat = 16
  let leftControl: CGPoint
  let rightControl: CGPoint

  init(width: CGFloat, breeze: ClotheslineBreeze = .still) {
    self.width = max(width, 1)
    let sag = min(13, max(6, width * 0.012))
    let controlY = baselineY + sag * 4 / 3
    leftControl = CGPoint(x: width / 3, y: controlY - 7 * breeze.sway(at: 0.2))
    rightControl = CGPoint(x: 2 * width / 3, y: controlY - 7 * breeze.sway(at: 0.8))
  }

  /// The cubic's control points are at 1/3 and 2/3, so its parameter is exactly x / width.
  func y(atX x: CGFloat) -> CGFloat {
    let t = min(max(x / width, 0), 1)
    let offset = (1 - t) * (leftControl.y - baselineY) + t * (rightControl.y - baselineY)
    return baselineY + 3 * t * (1 - t) * offset
  }
}

struct ClotheslineRopeShape: Shape {
  let curve: ClotheslineRopeCurve

  func path(in rect: CGRect) -> Path {
    var path = Path()
    path.move(to: CGPoint(x: 0, y: curve.baselineY))
    path.addCurve(
      to: CGPoint(x: curve.width, y: curve.baselineY),
      control1: curve.leftControl, control2: curve.rightControl
    )
    return path
  }
}

enum ClotheslineCardMetrics {
  static let ropeLineFromTop: CGFloat = 8
  static let totalHeight: CGFloat = 96

  static func centerY(onRopeY ropeY: CGFloat) -> CGFloat {
    ropeY + (totalHeight * 0.5 - ropeLineFromTop)
  }

  static var ropeAnchorUnitPoint: UnitPoint {
    UnitPoint(x: 0.5, y: ropeLineFromTop / totalHeight)
  }
}
