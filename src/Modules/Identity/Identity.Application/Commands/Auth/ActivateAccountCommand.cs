using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Activate an admin account by setting their password and saving custom fields (public endpoint, no auth required).
/// Consumes the one-time setup token.
/// </summary>
public sealed record ActivateAccountCommand(
    string Token,
    string Password,
    string ConfirmPassword,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    Dictionary<string, object?>? CustomFieldValues = null
) : ICommand<ActivateAccountResult>, IInvalidatesCache, IIdempotentCommand,
    IPreAuthRlsRequest
{
    /// <summary>Gets or sets the idempotency key for deduplicating duplicate requests.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an account is activated.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "Auth:"];
}
