using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer admin to another tenant command
/// </summary>
public sealed record TransferAdminCommand(
    string AdminId,
    string? TargetTenantId,
    string TargetRoleId
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Admins.Transfer.Enabled";
}
