import CoreMedia
import Testing
@testable import ScreenMarkAppKit

struct RecordingAudioTimingTests {
    @Test("Retiming PCM preserves the duration of individual samples and the whole buffer", arguments: [240, 480, 1024])
    func retime(_ count: Int) throws {
        let format = try #require(RecordingAudioBuffer.makeMixedPCMFormatDescription())
        let samples = [Float](repeating: 0.2, count: count)
        let input = try #require(RecordingAudioBuffer.makePCMSampleBuffer(
            left: samples, right: samples, format: format, pts: CMTime(value: 480_000, timescale: 48_000)
        ))
        let target = CMTime(value: 192_000, timescale: 48_000)
        let copy = try #require(RecordingAudioBuffer.retimed(input, presentationTime: target))
        #expect(CMSampleBufferGetPresentationTimeStamp(input).seconds == 10)
        #expect(CMSampleBufferGetPresentationTimeStamp(copy) == target)
        #expect(CMSampleBufferGetNumSamples(copy) == count)
        #expect(CMSampleBufferGetDuration(copy) == CMTime(value: CMTimeValue(count), timescale: 48_000))
    }
}
