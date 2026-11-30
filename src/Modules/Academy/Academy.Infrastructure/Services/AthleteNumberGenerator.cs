using Academy.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Domain.Enums;

namespace Academy.Infrastructure.Services;

/// <summary>
/// Generates tenant-scoped, monotonic, concurrency-safe Academy Athlete Numbers (e.g. ATH-00001)
/// by delegating to Core's multi-provider <see cref="ISequenceGenerator"/>.
/// </summary>
public sealed class AthleteNumberGenerator : IAthleteNumberGenerator
{
    public const string SequenceKey = "academy-athlete";
    public const string NumberPattern = "ATH-{00000}";

    private readonly ISequenceGenerator _sequenceGenerator;

    public AthleteNumberGenerator(ISequenceGenerator sequenceGenerator)
    {
        _sequenceGenerator =
            sequenceGenerator ?? throw new ArgumentNullException(nameof(sequenceGenerator));
    }

    public Task<string> NextAthleteNumberAsync(Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException(
                "TenantId is required for athlete number generation.",
                nameof(tenantId)
            );

        return _sequenceGenerator.NextAsync(
            tenantId,
            SequenceKey,
            NumberPattern,
            SequenceResetPeriod.None,
            ct
        );
    }
}
