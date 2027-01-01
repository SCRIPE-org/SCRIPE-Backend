using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="RollPersonalAccessTokenCommand"/>.
/// Rotates an active Personal Access Token hash atomically while preserving metadata, scopes,
/// and CIDR IP bindings under Sudo protection.
/// </summary>
public sealed class RollPersonalAccessTokenCommandHandler
    : IRequestHandler<
        RollPersonalAccessTokenCommand,
        Result<CreatedAccountIntegrationItemResultDto>
    >
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly INotificationService? _notificationService;
    private readonly ILogger<RollPersonalAccessTokenCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="RollPersonalAccessTokenCommandHandler"/>.
    /// </summary>
    public RollPersonalAccessTokenCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null,
        ILogger<RollPersonalAccessTokenCommandHandler>? logger = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
        _logger = logger;
    }

    /// <summary>
    /// Rotates the secret hash for an owned, active Personal Access Token and returns the new secret once.
    /// </summary>
    public async Task<Result<CreatedAccountIntegrationItemResultDto>> Handle(
        RollPersonalAccessTokenCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (
            _idEncryption.TryDecrypt(request.EncryptedPatId) is not Guid patId
            || patId == Guid.Empty
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Invalid Personal Access Token identifier."
            );
        }

        var pat = await _sovereignRepository.GetPersonalAccessTokenByIdAsync(patId, ct);
        if (pat is null || pat.UserId != userId || pat.TenantId != _currentUser.TenantId)
            return Error.NotFound(ErrorCodes.NotFound, "Personal Access Token not found.");

        if (pat.IsRevoked)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot roll a revoked Personal Access Token; create a new token instead."
            );
        }

        if (pat.ExpiresAtUtc <= DateTime.UtcNow)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot roll an expired Personal Access Token; create a new token instead."
            );
        }

        var rawPat =
            $"scr_pat_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
        var prefix = $"{rawPat[..14]}...";

        pat.TokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawPat);
        pat.TokenPrefix = prefix;
        pat.AdvanceRowVersion();

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "Account.PersonalAccessTokenRolled",
            JsonSerializer.Serialize(
                new
                {
                    UserId = userId,
                    PatId = pat.Id,
                    pat.Name,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Personal Access Token (PAT) Rotated",
                    $"Secret rotated for Personal Access Token '{pat.Name}' ({prefix}). Any integrations using the previous secret must update immediately.",
                    NotificationType.Warning,
                    NotificationTarget.User,
                    userId: userId,
                    tenantId: _currentUser.TenantId,
                    category: NotificationCategory.Security,
                    actionUrl: "/account/integrations",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit PAT rotation notification failed for user {UserId}.",
                    userId
                );
            }
        }

        return new CreatedAccountIntegrationItemResultDto(
            _idEncryption.Encrypt(pat.Id),
            "PAT",
            pat.Name,
            prefix,
            rawPat,
            DateTime.UtcNow
        );
    }
}
