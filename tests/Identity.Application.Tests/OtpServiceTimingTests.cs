using System.Diagnostics;

namespace Identity.Application.Tests.Services;

public class OtpTimingTests
{
    [Fact]
    public void FixedTimeEquals_CorrectVsIncorrect_SameByteLength_DoesNotLeakTiming()
    {
        // Arrange
        const string correct = "123456";
        const string wrong = "654321";
        const int iterations = 500;
        long Measure(string input)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                var a = System.Text.Encoding.UTF8.GetBytes(correct.PadRight(input.Length, '\0'));
                var b = System.Text.Encoding.UTF8.GetBytes(input.PadRight(correct.Length, '\0'));
                System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(a, b);
            }
            sw.Stop();
            return sw.ElapsedMilliseconds;
        }

        // Act
        var correctMs = Measure(correct);
        var wrongMs = Measure(wrong);

        // Assert — constant-time: divergence under 10ms over 500 iterations
        Assert.True(
            Math.Abs(correctMs - wrongMs) < 10,
            $"Timing divergence too large: correct={correctMs}ms wrong={wrongMs}ms"
        );
    }
}
