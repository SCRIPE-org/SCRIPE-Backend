using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/integrations (Creates a SHA-256 Personal Access Token).
/// </summary>
public sealed record CreateAccountIntegrationItemCommand(
    CreateAccountIntegrationItemRequest Payload
) : ICommand<CreatedAccountIntegrationItemResultDto>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
