using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentPrincipalSessionsQuery
/// </summary>
public sealed class GetCurrentPrincipalSessionsQueryHandler
    : IRequestHandler<
        GetCurrentPrincipalSessionsQuery,
        Result<IReadOnlyList<ActiveSessionResponse>>
    >
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentPrincipalSessionsQueryHandler"/>.
    /// </summary>
    /// <param name="tokenRepository">Repository for retrieving active refresh token sessions.</param>
    /// <param name="idEncryption">Service for encrypting internal entity identifiers.</param>
    public GetCurrentPrincipalSessionsQueryHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentPrincipalSessionsQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<IReadOnlyList<ActiveSessionResponse>>> Handle(
        GetCurrentPrincipalSessionsQuery request,
        CancellationToken ct
    )
    {
        var tokens = await _tokenRepository.GetActiveByAdminIdAsync(request.AdminId, ct);

        string? currentTokenHash = null;
        if (!string.IsNullOrEmpty(request.CurrentToken))
        {
            if (
                request.CurrentToken.Length == 64
                && request.CurrentToken.All(c =>
                    (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')
                )
            )
            {
                currentTokenHash = request.CurrentToken.ToLowerInvariant();
            }
            else
            {
                var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(request.CurrentToken));
                currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();
            }
        }

        var sessions = tokens
            .Select(t => new ActiveSessionResponse(
                _idEncryption.Encrypt(t.Id),
                t.DeviceInfo,
                t.IpAddress,
                t.CreatedAt,
                t.ExpiresAt,
                t.Token == currentTokenHash,
                t.ImpersonatorAdminId.HasValue,
                t.ImpersonatorAdminId.HasValue
                    ? _idEncryption.Encrypt(t.ImpersonatorAdminId.Value)
                    : null
            ))
            .ToList();

        return Result.Success<IReadOnlyList<ActiveSessionResponse>>(sessions);
    }
}
