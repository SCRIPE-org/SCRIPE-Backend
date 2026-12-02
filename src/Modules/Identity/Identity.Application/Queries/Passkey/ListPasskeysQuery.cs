using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Passkey;

/// <summary>
/// Query to list all enrolled FIDO2/WebAuthn passkeys for the currently authenticated admin.
/// Follows Clean Architecture CQRS rules: returns Result containing the read-only list of passkey summaries.
/// </summary>
public sealed record ListPasskeysQuery() : IQuery<Result<IReadOnlyList<PasskeyListResponse>>>;
