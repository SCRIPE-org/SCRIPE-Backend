using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

namespace Entitlements.Application.Commands.Connect.UpdateGlobalCommissionRate;

/// <summary>
/// Update the global default commission rate for all tenants.
/// </summary>
/// <remarks>
/// <c>Rate</c> is a decimal commission rate where <c>0m</c> (its CLR default) is also a real,
/// deliberately-sendable business value on this platform-wide singleton -- a platform admin can
/// legitimately set the global commission to 0%. That default-value collision means the precise
/// per-property <see cref="IHasRestrictableFields"/> check ("non-default = sent") cannot
/// distinguish "caller means 0%" from "caller didn't send Rate at all", so this command implements
/// <see cref="IBlanketRestrictedWrite"/> instead: any restriction configured on "commissions"
/// refuses the entire write. See
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 1.
/// </remarks>
/// <summary>
/// Represents the UpdateGlobalCommissionRateCommand type.
/// </summary>
public sealed record UpdateGlobalCommissionRateCommand(decimal Rate)
    : ICommand,
        IInvalidatesCache,
        IBlanketRestrictedWrite,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["GlobalCommissionRate:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- "commissions", per the Wave 2 rollout plan for
    /// this handler.
    /// </summary>
    public string RestrictableResource => "commissions";
}
