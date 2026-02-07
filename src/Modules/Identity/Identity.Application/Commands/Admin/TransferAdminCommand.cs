using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer admin to another tenant command
/// </summary>
public sealed record TransferAdminCommand(string AdminId, string? TargetTenantId, string TargetRoleId) : ICommand;
