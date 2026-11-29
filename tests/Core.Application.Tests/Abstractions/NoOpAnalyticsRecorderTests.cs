using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Xunit;

namespace Core.Application.Tests.Abstractions;

public sealed class NoOpAnalyticsRecorderTests
{
    [Fact]
    public async Task RecordAsync_AlwaysSucceedsWithoutRecordingAnything()
    {
        var recorder = new NoOpAnalyticsRecorder();
        var evt = new RecordAnalyticsEvent
        {
            EventName = "Booking.HoldCreated",
            SourceModule = "Booking",
        };

        var result = await recorder.RecordAsync(evt, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Guid.Empty);
    }
}
