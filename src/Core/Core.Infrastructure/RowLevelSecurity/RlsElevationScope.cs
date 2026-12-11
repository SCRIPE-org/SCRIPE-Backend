using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Async-local implementation of <see cref="IRlsElevationScope"/> supporting nested audited
/// elevation frames and automatic bridging with <see cref="SeedingScope.IsActive"/>.
/// </summary>
public sealed class RlsElevationScope : IRlsElevationScope
{
    private static readonly AsyncLocal<ElevationFrame?> _currentFrame = new();
    private readonly ILogger<RlsElevationScope>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsElevationScope"/> class.
    /// </summary>
    /// <param name="logger">Optional structured logger for recording elevation activations.</param>
    public RlsElevationScope(ILogger<RlsElevationScope>? logger = null)
    {
        _logger = logger;
    }

    /// <summary>
    /// Gets the active ambient elevation reason on the current async flow,
    /// bridging <see cref="SeedingScope.IsActive"/> to <see cref="RlsElevationReason.SystemSeeder"/>.
    /// </summary>
    public static RlsElevationReason AmbientReason
    {
        get
        {
            var frame = _currentFrame.Value;
            if (frame is not null)
                return frame.Reason;

            return SeedingScope.IsActive
                ? RlsElevationReason.SystemSeeder
                : RlsElevationReason.None;
        }
    }

    /// <summary>
    /// Gets the audit justification associated with the active ambient elevation scope, if any.
    /// </summary>
    public static string? AmbientJustification
    {
        get
        {
            var frame = _currentFrame.Value;
            if (frame is not null)
                return frame.Justification;

            return SeedingScope.IsActive ? "SeedingScope.IsActive" : null;
        }
    }

    /// <summary>
    /// Gets a value indicating whether an ambient RLS elevation scope or <see cref="SeedingScope"/> is active.
    /// </summary>
    public static bool IsAmbientElevated => AmbientReason != RlsElevationReason.None;

    /// <inheritdoc />
    public RlsElevationReason CurrentReason => AmbientReason;

    /// <inheritdoc />
    public string? CurrentJustification => AmbientJustification;

    /// <inheritdoc />
    public bool IsElevated => IsAmbientElevated;

    /// <inheritdoc />
    public IDisposable Begin(RlsElevationReason reason, string justification) =>
        BeginAmbient(reason, justification, _logger);

    /// <inheritdoc />
    public IDisposable Suppress(string justification) => SuppressAmbient(justification, _logger);

    /// <summary>
    /// Temporarily restores fail-closed tenant-scoped RLS isolation (<see cref="RlsElevationReason.None"/>)
    /// inside an elevated async flow. Disposing restores the prior frame.
    /// </summary>
    public static IDisposable SuppressAmbient(string justification, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(justification);

        var trimmedJustification = justification.Trim();
        var prior = _currentFrame.Value;
        var next = new ElevationFrame(RlsElevationReason.None, trimmedJustification, prior);
        _currentFrame.Value = next;

        logger?.LogDebug(
            "RLS elevation suppressed for tenant-scoped execution: Justification={Justification}",
            trimmedJustification
        );

        return new ScopeDisposable(prior);
    }

    /// <summary>
    /// Begins a nested ambient RLS elevation scope without requiring a resolved DI instance.
    /// Prefer injecting <see cref="IRlsElevationScope"/> in application and infrastructure services.
    /// </summary>
    /// <param name="reason">The explicit reason authorizing elevation; must not be <see cref="RlsElevationReason.None"/>.</param>
    /// <param name="justification">Non-empty audit justification describing why elevation is required.</param>
    /// <param name="logger">Optional structured logger.</param>
    /// <returns>An <see cref="IDisposable"/> handle that restores the prior frame when disposed.</returns>
    public static IDisposable BeginAmbient(
        RlsElevationReason reason,
        string justification,
        ILogger? logger = null
    )
    {
        if (reason == RlsElevationReason.None)
        {
            throw new ArgumentException(
                "An explicit elevation reason other than RlsElevationReason.None is required.",
                nameof(reason)
            );
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(justification);

        var trimmedJustification = justification.Trim();
        var prior = _currentFrame.Value;
        var next = new ElevationFrame(reason, trimmedJustification, prior);
        _currentFrame.Value = next;

        if (logger is not null)
        {
            if (IsHighPrivilegeReason(reason))
            {
                logger.LogWarning(
                    "RLS elevation scope entered: Reason={ElevationReason}, Justification={Justification}, Nested={IsNested}",
                    reason,
                    trimmedJustification,
                    prior is not null
                );
            }
            else
            {
                logger.LogInformation(
                    "RLS elevation scope entered: Reason={ElevationReason}, Justification={Justification}, Nested={IsNested}",
                    reason,
                    trimmedJustification,
                    prior is not null
                );
            }
        }

        return new ScopeDisposable(prior);
    }

    private static bool IsHighPrivilegeReason(RlsElevationReason reason) =>
        reason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.ComplianceDsr
                or RlsElevationReason.DataExchange;

    private sealed record ElevationFrame(
        RlsElevationReason Reason,
        string Justification,
        ElevationFrame? Parent
    );

    private sealed class ScopeDisposable(ElevationFrame? prior) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _currentFrame.Value = prior;
                _disposed = true;
            }
        }
    }
}
