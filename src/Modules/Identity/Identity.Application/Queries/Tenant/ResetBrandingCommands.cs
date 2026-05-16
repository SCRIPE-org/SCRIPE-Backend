using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Reset the current draft branding to a known baseline.
/// </summary>
public enum ResetType
{
    /// <summary>Revert draft to the currently published (live) branding.</summary>
    Published = 0,

    /// <summary>Revert draft to the system global defaults (tenant admin only).</summary>
    GlobalDefault = 1,

    /// <summary>Revert draft to the factory-shipped NEXORA Default theme (system admin only).</summary>
    FactoryDefault = 2,
}

/// <summary>
/// Reset draft branding to one of three baselines:
///   Published — copy live branding → draft (undo all draft changes)
///   GlobalDefault — copy system defaults → draft (tenant admin only)
///   FactoryDefault — copy nexora-default theme → draft (system admin only)
/// </summary>
public sealed record ResetBrandingToDefaultCommand(ResetType Type) : IRequest<Result>;
