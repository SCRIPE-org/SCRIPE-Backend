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
/// Query to get all active sessions for the current principal
/// </summary>
public sealed record GetCurrentPrincipalSessionsQuery(Guid AdminId, string? CurrentToken)
    : IQuery<Result<IReadOnlyList<ActiveSessionResponse>>>;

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

    public GetCurrentPrincipalSessionsQueryHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
    }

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
