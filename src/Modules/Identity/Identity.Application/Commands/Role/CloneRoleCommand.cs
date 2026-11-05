using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Clone an existing role with its permissions.
/// Only copies permissions that the cloner also has (intersection filtering).
/// </summary>
public sealed record CloneRoleCommand(
    /// <summary>Source role ID to clone from.</summary>
    Guid SourceRoleId,
    /// <summary>New role names.</summary>
    string NameEn,
    string NameAr,
    /// <summary>Optional description override.</summary>
    string? DescriptionEn,
    string? DescriptionAr
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Roles.Clone.Enabled";
}
