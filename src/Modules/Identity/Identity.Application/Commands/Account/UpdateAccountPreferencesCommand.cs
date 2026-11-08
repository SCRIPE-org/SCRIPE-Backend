using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/preferences.
/// </summary>
public sealed record UpdateAccountPreferencesCommand(UpdateAccountPreferencesRequest Payload)
    : ICommand<AccountPreferencesDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




