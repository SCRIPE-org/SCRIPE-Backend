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
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="CreateAccountIntegrationItemCommand"/>.
/// Creates a database-backed SHA-256 Personal Access Token (<c>scr_pat_...</c>) and dispatches a Security notification.
/// </summary>
public sealed class CreateAccountIntegrationItemCommandHandler
    : IRequestHandler<
        CreateAccountIntegrationItemCommand,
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

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAccountIntegrationItemCommandHandler"/>.
    /// </summary>
    public CreateAccountIntegrationItemCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        INotificationService? notificationService = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _notificationService = notificationService;
    }

    /// <summary>
    /// Handles creation of an integration item and returns its one-time token details.
    /// </summary>
    public async Task<Result<CreatedAccountIntegrationItemResultDto>> Handle(
        CreateAccountIntegrationItemCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var p = request.Payload;
        var rawPat =
            $"scr_pat_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
        var prefix = $"{rawPat[..14]}...";
        var scopes = p.Scopes?.ToList() ?? ["identity:read"];

        var pat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = _currentUser.TenantId,
            Name = p.Name.Trim(),
            TokenPrefix = prefix,
            TokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawPat),
            ScopesJson = JsonSerializer.Serialize(scopes),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(Math.Clamp(p.ExpiresInDays, 1, 365)),
        };

        await _sovereignRepository.AddPersonalAccessTokenAsync(pat, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "Account.PersonalAccessTokenCreated",
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId,
                    PatId = pat.Id,
                    pat.Name,
                    Scopes = scopes,
                }
            ),
            ct
        );

        if (_notificationService is not null)
        {
            await _notificationService.SendAsync(
                "Personal Access Token (PAT) Generated",
                $"A new API Personal Access Token '{pat.Name}' ({prefix}) was created on your account.",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: adminId,
                tenantId: _currentUser.TenantId,
                category: NotificationCategory.Security,
                actionUrl: "/account/integrations",
                ct: ct
            );
        }

        return new CreatedAccountIntegrationItemResultDto(
            _idEncryption.Encrypt(pat.Id),
            "PAT",
            pat.Name,
            prefix,
            rawPat,
            pat.CreatedAt
        );
    }
}
