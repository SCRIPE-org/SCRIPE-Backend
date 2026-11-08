using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handler for <see cref="CreateAccountPlanActionCommand"/>.
/// Rotates the 6-digit Support Verification PIN or logs a Role / Edition Upgrade request.
/// </summary>
public sealed class CreateAccountPlanActionCommandHandler
    : IRequestHandler<CreateAccountPlanActionCommand, Result<string>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public CreateAccountPlanActionCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateAccountPlanActionCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;

        if (string.Equals(p.ActionType, "rotate-pin", StringComparison.OrdinalIgnoreCase))
        {
            var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, _currentUser.TenantId, ct);
            var newPin = RandomNumberGenerator.GetInt32(100000, 999999).ToString("D6");
            secProfile.SupportVerificationPin = newPin;
            secProfile.SupportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            await _unitOfWork.SaveChangesAsync(ct);
            return newPin;
        }

        await _auditService.LogSecurityEventAsync(
            "SOVEREIGN_ENTITLEMENT_REQUEST_SUBMITTED",
            $"{{\"action\":\"{p.ActionType}\",\"feature\":\"{p.TargetFeatureCode}\"}}",
            ct
        );

        return $"REQ-{DateTime.UtcNow:yyyyMMdd}-{adminId.ToString("N")[..6].ToUpperInvariant()}";
    }
}

/// <summary>
/// Handler for <see cref="CreateAccountBillingItemCommand"/>.
/// Persists a submitted B2B scouting/travel expense item into <see cref="AdminPreference.ExpenseLedgerJson"/>.
/// </summary>
public sealed class CreateAccountBillingItemCommandHandler
    : IRequestHandler<CreateAccountBillingItemCommand, Result<string>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public CreateAccountBillingItemCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateAccountBillingItemCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(adminId, _currentUser.TenantId, ct);
        var receipt = $"RCP-{DateTime.UtcNow:yyyyMMdd}-{RandomNumberGenerator.GetInt32(1000, 9999)}";

        JsonObject rootObj;
        try
        {
            rootObj = JsonNode.Parse(pref.ExpenseLedgerJson) as JsonObject ?? new JsonObject();
        }
        catch
        {
            rootObj = new JsonObject();
        }

        if (rootObj["expenses"] is not JsonArray expensesArray)
        {
            expensesArray = new JsonArray();
            rootObj["expenses"] = expensesArray;
        }

        var newExpense = new JsonObject
        {
            ["id"] = Guid.NewGuid().ToString("N"),
            ["category"] = string.IsNullOrWhiteSpace(request.Payload.Category) ? "Scouting & Travel" : request.Payload.Category.Trim(),
            ["description"] = request.Payload.Description?.Trim() ?? string.Empty,
            ["amount"] = request.Payload.AmountUsd,
            ["currency"] = string.IsNullOrWhiteSpace(request.Payload.Currency) ? "USD" : request.Payload.Currency.Trim(),
            ["status"] = "Submitted",
            ["occurredAtUtc"] = DateTime.UtcNow.ToString("O"),
            ["receiptCode"] = receipt,
        };
        expensesArray.Insert(0, newExpense);

        pref.ExpenseLedgerJson = rootObj.ToJsonString();
        pref.ModifiedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "SOVEREIGN_BILLING_EXPENSE_RECORDED",
            $"{{\"receipt\":\"{receipt}\",\"amount\":{request.Payload.AmountUsd}}}",
            ct
        );

        return receipt;
    }
}

/// <summary>
/// Handler for <see cref="CreateAccountIntegrationItemCommand"/>.
/// Creates SHA-256 hashed Personal Access Tokens, SSH/GPG signing keys, HMAC-SHA256 webhooks, or rotates CalDAV tokens.
/// </summary>
public sealed class CreateAccountIntegrationItemCommandHandler
    : IRequestHandler<CreateAccountIntegrationItemCommand, Result<CreateAccountIntegrationItemResponse>>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public CreateAccountIntegrationItemCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result<CreateAccountIntegrationItemResponse>> Handle(
        CreateAccountIntegrationItemCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var p = request.Payload;
        var kind = (p.IntegrationType ?? "pat").Trim().ToLowerInvariant();

        if (kind is "caldav" or "ical")
        {
            var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(adminId, _currentUser.TenantId, ct);
            var rawCalToken = $"caldav_{Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()}";
            secProfile.CalDavFeedTokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawCalToken);
            await _unitOfWork.SaveChangesAsync(ct);
            return new CreateAccountIntegrationItemResponse(secProfile.Id, "caldav", rawCalToken);
        }

        if (kind is "ssh" or "ssh_key")
        {
            var keyMat = string.IsNullOrWhiteSpace(p.PublicKeyMaterial)
                ? "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISovereignTacticalKey2026"
                : p.PublicKeyMaterial.Trim();
            var fp = $"SHA256:{SovereignAccountSecurityEvaluator.HashSha256(keyMat)[..32]}";
            var ssh = new AdminSshKey
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = _currentUser.TenantId,
                Title = string.IsNullOrWhiteSpace(p.Name) ? "Tactical Workstation Ed25519 Key" : p.Name,
                KeyType = string.IsNullOrWhiteSpace(p.KeyType) ? "ssh-ed25519" : p.KeyType,
                PublicKeyMaterial = keyMat,
                FingerprintSha256 = fp,
                CreatedAt = DateTime.UtcNow,
            };
            await _sovereignRepository.AddSshKeyAsync(ssh, ct);
            return new CreateAccountIntegrationItemResponse(ssh.Id, "ssh", null);
        }

        if (kind == "webhook")
        {
            var rawSecret = $"whsec_{Convert.ToHexString(RandomNumberGenerator.GetBytes(20)).ToLowerInvariant()}";
            var wh = new AdminWebhook
            {
                Id = Guid.NewGuid(),
                AdminId = adminId,
                TenantId = _currentUser.TenantId,
                Name = string.IsNullOrWhiteSpace(p.Name) ? "Personal Tactical Alert Webhook" : p.Name,
                TargetUrl = string.IsNullOrWhiteSpace(p.TargetUrl) ? "https://hooks.scripe.org/tactical-personal" : p.TargetUrl,
                SecretHash = SovereignAccountSecurityEvaluator.HashSha256(rawSecret),
                SubscribedEventsJson = p.SubscribedEvents is not null
                    ? JsonSerializer.Serialize(p.SubscribedEvents)
                    : "[\"tactics.approved\",\"medical.clearance.alert\"]",
                CreatedAt = DateTime.UtcNow,
            };
            await _sovereignRepository.AddWebhookAsync(wh, ct);
            return new CreateAccountIntegrationItemResponse(wh.Id, "webhook", rawSecret);
        }

        var rawPat = $"scr_pat_{Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant()}";
        var pat = new PersonalAccessToken
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            TenantId = _currentUser.TenantId,
            Name = string.IsNullOrWhiteSpace(p.Name) ? "Tactical Notebook CLI Token" : p.Name,
            TokenHash = SovereignAccountSecurityEvaluator.HashSha256(rawPat),
            TokenPrefix = rawPat[..14],
            ScopesJson = p.Scopes is not null ? JsonSerializer.Serialize(p.Scopes) : "[\"tactics:read\",\"telemetry:export\"]",
            ExpiresAtUtc = DateTime.UtcNow.AddDays(p.ExpiresInDays ?? 90),
            CreatedAt = DateTime.UtcNow,
        };

        await _sovereignRepository.AddPersonalAccessTokenAsync(pat, ct);
        await _auditService.LogSecurityEventAsync("SOVEREIGN_PAT_CREATED", $"{{\"patId\":\"{pat.Id}\"}}", ct);
        return new CreateAccountIntegrationItemResponse(pat.Id, "pat", rawPat);
    }
}

/// <summary>
/// Handler for <see cref="DeleteAccountIntegrationItemCommand"/>.
/// </summary>
public sealed class DeleteAccountIntegrationItemCommandHandler
    : IRequestHandler<DeleteAccountIntegrationItemCommand, Result>
{
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly ICurrentUser _currentUser;

    public DeleteAccountIntegrationItemCommandHandler(
        ISovereignAccountRepository sovereignRepository,
        ICurrentUser currentUser
    )
    {
        _sovereignRepository = sovereignRepository;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteAccountIntegrationItemCommand request, CancellationToken ct)
    {
        if (_currentUser.Id is null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication required.");
        }

        var adminId = _currentUser.Id.Value;
        var kind = request.Kind.Trim().ToLowerInvariant();
        var ok = kind switch
        {
            "ssh" or "ssh_key" => await _sovereignRepository.DeleteSshKeyAsync(adminId, request.ItemId, ct),
            "webhook" => await _sovereignRepository.DeleteWebhookAsync(adminId, request.ItemId, ct),
            _ => await _sovereignRepository.RevokePersonalAccessTokenAsync(adminId, request.ItemId, ct),
        };

        return ok
            ? Result.Success()
            : Error.NotFound(ErrorCodes.NotFound, "Integration record not found.");
    }
}
