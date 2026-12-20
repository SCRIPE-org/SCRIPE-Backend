using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using FluentValidation;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Updates the governed Tenant Command Center (<c>/overview</c>) widget layout on <c>TenantSettings</c>.
/// Enforces <c>tenant_settings.update</c>, <c>!IsImpersonating</c>, <c>RowVersion</c> concurrency,
/// semantic widget-ID allowlist validation (<c>WGT-DEC-02</c>), and durable audit logging.
/// </summary>
public sealed record UpdateCurrentTenantOverviewLayoutCommand(
    UpdateTenantOverviewLayoutRequest Payload,
    byte[]? RowVersion = null
) : ICommand<TenantOverviewLayoutDto>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";

    /// <summary>Idempotency key for deduplicating duplicate mutations.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Cache prefixes invalidated when tenant overview layout changes.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantSettings:"];
}

/// <summary>Validator for <see cref="UpdateCurrentTenantOverviewLayoutCommand"/>.</summary>
public sealed class UpdateCurrentTenantOverviewLayoutCommandValidator
    : AbstractValidator<UpdateCurrentTenantOverviewLayoutCommand>
{
    /// <summary>Initializes validation rules.</summary>
    public UpdateCurrentTenantOverviewLayoutCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(x => x.Payload).NotNull();
        RuleFor(x => x.Payload)
            .Custom(
                (payload, ctx) =>
                {
                    if (payload is null)
                        return;

                    var validation = OverviewLayoutPolicyHelper.ValidateAndCanonicalize(payload);
                    if (validation.IsFailure)
                        ctx.AddFailure(validation.Error.Message);
                }
            );
    }
}

/// <summary>Handles <see cref="UpdateCurrentTenantOverviewLayoutCommand"/>.</summary>
public sealed class UpdateCurrentTenantOverviewLayoutCommandHandler
    : IRequestHandler<UpdateCurrentTenantOverviewLayoutCommand, Result<TenantOverviewLayoutDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly ICustomizationRepository? _customizationRepository;
    private readonly IHttpContextInfo? _httpContextInfo;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>Initializes a new instance of <see cref="UpdateCurrentTenantOverviewLayoutCommandHandler"/>.</summary>
    public UpdateCurrentTenantOverviewLayoutCommandHandler(
        ITenantRepository tenantRepository,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        IAuditService? auditService = null,
        ICustomizationRepository? customizationRepository = null,
        IHttpContextInfo? httpContextInfo = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _auditService = auditService;
        _customizationRepository = customizationRepository;
        _httpContextInfo = httpContextInfo;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result<TenantOverviewLayoutDto>> Handle(
        UpdateCurrentTenantOverviewLayoutCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.EffectiveTenantId is not Guid tenantId || tenantId == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "An active tenant context is required to update tenant overview layout."
            );
        }

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Tenant overview layout cannot be modified while impersonating another admin."
            );
        }

        if (
            !_currentUser.HasPermission("tenant_settings.update")
            || !_currentUser.CanAccessTenant(tenantId)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
        }

        var validated = OverviewLayoutPolicyHelper.ValidateAndCanonicalize(request.Payload);
        if (validated.IsFailure)
            return validated.Error;

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var expectedRowVersion = tenant.Settings is not null
            ? tenant.Settings.RowVersion
            : tenant.RowVersion;
        var incomingRowVersion = request.Payload.RowVersion ?? request.RowVersion;
        if (
            expectedRowVersion is null or { Length: 0 }
            || incomingRowVersion is null or { Length: 0 }
            || !AccountConcurrencyHelper.MatchesVersion(expectedRowVersion, incomingRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "Overview layout settings were modified by another operation. Please refresh and retry."
            );
        }

        var createdLocalSettings = tenant.Settings is null;
        var settings = tenant.Settings
            ?? await TenantSecurityPolicyMutationHelper.ResolveOrInitializeLocalSettingsAsync(
                tenantId,
                tenant,
                _tenantRepository,
                _rlsElevation,
                ct
            );
        tenant.Settings = settings;

        settings.OverviewLayoutJson = validated.Value.CanonicalJson;
        settings.ModifiedAt = DateTime.UtcNow;
        settings.ModifiedBy = _currentUser.Id;
        settings.AdvanceRowVersion();

        var auditLog = new AuditLog
        {
            Id = Guid.NewGuid(),
            EventType = "Tenant.OverviewLayoutUpdated",
            EntityType = nameof(TenantSettings),
            EntityId = settings.Id.ToString(),
            TenantId = tenantId,
            UserId = _currentUser.Id,
            Username = Truncate(_currentUser.Username, 100),
            IsAdmin = _currentUser.IsAdmin,
            IpAddress = Truncate(_httpContextInfo?.IpAddress, 50),
            UserAgent = Truncate(_httpContextInfo?.UserAgent, 500),
            CorrelationId = Truncate(_httpContextInfo?.CorrelationId, 50),
            ModuleTag = "Identity",
            IsSuccess = true,
            Metadata = JsonSerializer.Serialize(
                new
                {
                    TargetTenantId = tenantId,
                    ActorId = _currentUser.Id,
                    WidgetCount = validated.Value.Widgets.Count,
                    WidgetIds = validated.Value.Widgets.Select(static w => w.WidgetId).ToArray(),
                }
            ),
            Timestamp = DateTime.UtcNow,
        };

        if (_customizationRepository != null)
            await _customizationRepository.StageAuditOutboxAsync(auditLog, ct);

        var requiresCrossTenantElevation =
            !_currentUser.EffectiveTenantId.HasValue
            || _currentUser.EffectiveTenantId.Value != tenantId;

        Error? conflictError;
        using (
            var rlsScope = requiresCrossTenantElevation
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "UpdateCurrentTenantOverviewLayoutCommandHandler.Persist"
                )
                : null
        )
        {
            conflictError =
                await TenantSecurityPolicyMutationHelper.SaveChangesOrUniqueConflictAsync(
                    _unitOfWork,
                    createdLocalSettings,
                    _l,
                    ct
                );
        }

        if (conflictError != null)
            return conflictError;

        var hasDurableOutbox = _customizationRepository != null;
        if (
            !_unitOfWork.HasActiveTransaction
            || (
                !_unitOfWork.TryRegisterPostCommitAction(postCommitCt =>
                    TenantSecurityPolicyMutationHelper.TryDeliverImmediateSecurityAuditAsync(
                        _auditService,
                        auditLog,
                        hasDurableOutbox,
                        postCommitCt
                    )
                ) && !hasDurableOutbox
            )
        )
        {
            await TenantSecurityPolicyMutationHelper.TryDeliverImmediateSecurityAuditAsync(
                _auditService,
                auditLog,
                hasDurableOutbox,
                ct
            );
        }

        return new TenantOverviewLayoutDto(
            validated.Value.Version,
            validated.Value.Widgets,
            validated.Value.CanonicalJson,
            settings.RowVersion
        );
    }

    private static string? Truncate(string? value, int maxLength) =>
        string.IsNullOrEmpty(value) || value.Length <= maxLength ? value : value[..maxLength];
}
