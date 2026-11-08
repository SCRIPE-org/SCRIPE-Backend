using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for DELETE /api/v1/account/integrations/{itemType}/{itemId}.
/// </summary>
public sealed record DeleteAccountIntegrationItemCommand(string ItemType, string EncryptedItemId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




