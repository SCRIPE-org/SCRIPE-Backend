using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountSecurityQuery"/>.
/// Reads password, 2FA, passkey, Sudo, and CIDR allowlist posture without mutating persistence.
/// </summary>
public sealed class GetAccountSecurityQueryHandler
    : IRequestHandler<GetAccountSecurityQuery, Result<AccountSecurityDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly IAdminPasskeyRepository _passkeyRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountSecurityQueryHandler"/>.
    /// </summary>
    public GetAccountSecurityQueryHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        IAdminPasskeyRepository passkeyRepository,
        ISovereignAccountRepository sovereignRepository,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _passkeyRepository = passkeyRepository;
        _sovereignRepository = sovereignRepository;
        _securityEvaluator = securityEvaluator;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Returns the administrator's current security posture and optimistic concurrency token.
    /// </summary>
    public async Task<Result<AccountSecurityDto>> Handle(
        GetAccountSecurityQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetByIdAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var secProfile = await _sovereignRepository.GetSecurityProfileReadOnlyAsync(adminId, ct);

        var passkeys = (await _passkeyRepository.GetByAdminIdAsync(adminId, ct)) ?? [];
        var passkeyDtos = passkeys
            .Select(p => new PasskeyListResponse(
                _idEncryption.Encrypt(p.Id),
                p.DeviceName,
                p.CredentialId.Length > 8 ? p.CredentialId[..8] + "..." : p.CredentialId,
                p.CreatedAt,
                p.LastUsedAt,
                p.Transports,
                p.IsDiscoverable,
                p.Aaguid
            ))
            .ToList();

        var backupCodesRemaining = 0;
        if (admin.IsTwoFactorEnabled && !string.IsNullOrEmpty(admin.BackupCodesJson))
        {
            var codes = JsonSerializer.Deserialize<List<string>>(admin.BackupCodesJson);
            backupCodesRemaining = codes?.Count ?? 0;
        }

        List<string> cidrs = ["0.0.0.0/0"];
        if (!string.IsNullOrWhiteSpace(secProfile?.AllowedCidrsJson))
        {
            try
            {
                cidrs =
                    JsonSerializer.Deserialize<List<string>>(secProfile.AllowedCidrsJson)
                    ?? ["0.0.0.0/0"];
            }
            catch (JsonException) { }
        }

        var (sudoActive, sudoExpiresAt) = _securityEvaluator.GetSudoElevationStatus(adminId);
        var (ipAllowed, _) = await _securityEvaluator.EvaluateIpAllowlistAsync(
            adminId,
            _currentUser.IpAddress,
            ct
        );
        var score = GetAccountContextQueryHandler.ComputeSecurityScore(
            admin,
            passkeys.Count,
            backupCodesRemaining
        );

        int? daysUntilExpiry = admin.PasswordLastChanged.HasValue
            ? Math.Max(0, 90 - (int)(DateTime.UtcNow - admin.PasswordLastChanged.Value).TotalDays)
            : null;

        return new AccountSecurityDto(
            score,
            admin.IsTwoFactorEnabled,
            backupCodesRemaining,
            admin.PasswordLastChanged,
            daysUntilExpiry == 0,
            daysUntilExpiry,
            passkeyDtos,
            sudoActive,
            sudoExpiresAt,
            cidrs,
            _currentUser.IpAddress ?? "127.0.0.1",
            ipAllowed,
            secProfile?.RowVersion
        );
    }
}
