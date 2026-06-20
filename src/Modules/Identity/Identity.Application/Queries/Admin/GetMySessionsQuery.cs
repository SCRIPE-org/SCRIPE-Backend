using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Query to get all active sessions for the current admin
/// </summary>
public sealed record GetMySessionsQuery(Guid AdminId, string? CurrentToken)
    : IQuery<Result<IReadOnlyList<ActiveSessionResponse>>>;

/// <summary>
/// Handler for GetMySessionsQuery
/// </summary>
public sealed class GetMySessionsQueryHandler
    : IRequestHandler<GetMySessionsQuery, Result<IReadOnlyList<ActiveSessionResponse>>>
{
    private readonly IRefreshTokenRepository _tokenRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetMySessionsQueryHandler(
        IRefreshTokenRepository tokenRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tokenRepository = tokenRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<ActiveSessionResponse>>> Handle(
        GetMySessionsQuery request,
        CancellationToken ct
    )
    {
        var tokens = await _tokenRepository.GetActiveByAdminIdAsync(request.AdminId, ct);

        string? currentTokenHash = null;
        if (!string.IsNullOrEmpty(request.CurrentToken))
        {
            var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(request.CurrentToken));
            currentTokenHash = Convert.ToHexString(bytes).ToLowerInvariant();
        }

        var sessions = tokens
            .Select(t => new ActiveSessionResponse(
                _idEncryption.Encrypt(t.Id),
                t.DeviceInfo,
                t.IpAddress,
                t.CreatedAt,
                t.ExpiresAt,
                t.Token == currentTokenHash
            ))
            .ToList();

        return Result.Success<IReadOnlyList<ActiveSessionResponse>>(sessions);
    }
}
