using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer admin to another tenant command
/// </summary>
public sealed record TransferAdminCommand(
    string AdminId,
    string? TargetTenantId,
    string TargetRoleId
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Admins.Transfer.Enabled";
}
