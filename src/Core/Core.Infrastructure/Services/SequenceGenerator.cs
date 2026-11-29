using System.Globalization;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// Distributed-lock and cache-backed sequence generator supporting date and zero-padded counter tokens.
/// </summary>
public sealed partial class SequenceGenerator : ISequenceGenerator
{
    private readonly ICacheService _cache;
    private readonly IDistributedLock _lock;

    private sealed record SequenceCounterState(long Value);

    public SequenceGenerator(ICacheService cache, IDistributedLock distributedLock)
    {
        _cache = cache;
        _lock = distributedLock;
    }

    public async Task<string> NextAsync(
        string sequenceKey,
        string pattern,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var lockKey = $"seq-lock:{sequenceKey}";
        var cacheKey = $"seq-val:{sequenceKey}:{now:yyyy}";

        await using var handle = await _lock.AcquireAsync(
            lockKey,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(5),
            ct
        );

        var current = await _cache.GetAsync<SequenceCounterState>(cacheKey, ct);
        var nextVal = (current?.Value ?? 0L) + 1L;
        await _cache.SetAsync(
            cacheKey,
            new SequenceCounterState(nextVal),
            TimeSpan.FromDays(400),
            ct
        );

        var formatted = pattern
            .Replace(
                "{YYYY}",
                now.ToString("yyyy", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{YY}",
                now.ToString("yy", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{MM}",
                now.ToString("MM", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{DD}",
                now.ToString("dd", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            );

        formatted = SeqTokenRegex()
            .Replace(
                formatted,
                match =>
                {
                    var widthGroup = match.Groups[1].Value;
                    var width = string.IsNullOrEmpty(widthGroup)
                        ? 4
                        : int.Parse(widthGroup, CultureInfo.InvariantCulture);
                    return nextVal.ToString($"D{width}", CultureInfo.InvariantCulture);
                }
            );

        formatted = RandTokenRegex()
            .Replace(
                formatted,
                match =>
                {
                    var widthGroup = match.Groups[1].Value;
                    var len = string.IsNullOrEmpty(widthGroup)
                        ? 4
                        : Math.Clamp(int.Parse(widthGroup, CultureInfo.InvariantCulture), 1, 32);
                    const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                    return string.Create(
                        len,
                        chars,
                        static (span, alphabet) =>
                        {
                            for (var i = 0; i < span.Length; i++)
                            {
                                span[i] = alphabet[Random.Shared.Next(alphabet.Length)];
                            }
                        }
                    );
                }
            );

        formatted = ZeroPadTokenRegex()
            .Replace(
                formatted,
                match =>
                {
                    var width = match.Groups[1].Value.Length;
                    return nextVal.ToString($"D{width}", CultureInfo.InvariantCulture);
                }
            );

        return formatted;
    }

    [GeneratedRegex(@"\{SEQ(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex SeqTokenRegex();

    [GeneratedRegex(@"\{RAND(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex RandTokenRegex();

    [GeneratedRegex(@"\{(0+)\}")]
    private static partial Regex ZeroPadTokenRegex();
}
