using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer the IsProtected flag from one admin to another within the same tenant.
/// The source admin loses protection, the target admin gains it.
/// Both admins must belong to the same tenant (or both be system admins).
/// </summary>
public sealed record TransferProtectionCommand(string FromAdminId, string ToAdminId) : ICommand;
