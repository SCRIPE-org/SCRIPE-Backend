using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Transfer the IsProtected flag from the current protected admin to the target admin.
/// The source admin loses protection, the target admin gains it.
/// </summary>
public sealed record TransferProtectionCommand(string ToAdminId) : ICommand;
