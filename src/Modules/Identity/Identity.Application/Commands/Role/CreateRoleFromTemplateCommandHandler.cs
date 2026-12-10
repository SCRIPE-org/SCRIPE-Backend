using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Permission;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handles <see cref="CreateRoleFromTemplateCommand"/> by resolving tenant-entitled,
/// caller-ceiling-clamped template permissions and delegating atomic creation to <see cref="CreateRoleCommand"/>.
/// </summary>
public sealed class CreateRoleFromTemplateCommandHandler
    : IRequestHandler<CreateRoleFromTemplateCommand, Result<string>>
{
    private readonly ISender _mediator;
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    public CreateRoleFromTemplateCommandHandler(
        ISender mediator,
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _mediator = mediator;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    public async Task<Result<string>> Handle(
        CreateRoleFromTemplateCommand request,
        CancellationToken ct
    )
    {
        var template = RoleTemplateCatalog.FindByKey(request.TemplateKey);
        if (template is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                $"Role template '{request.TemplateKey}' was not found."
            );
        }

        Guid? targetTenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            targetTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!targetTenantId.HasValue || targetTenantId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant identifier.");
            }
        }
        else
        {
            var effective = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
            if (effective.HasValue && effective.Value != Guid.Empty)
                targetTenantId = effective.Value;
        }

        if (
            targetTenantId.HasValue
            && _featureChecker is not null
            && !string.IsNullOrWhiteSpace(template.RequiredFeatureName)
            && !await _featureChecker.IsEnabledAsync(
                targetTenantId.Value,
                template.RequiredFeatureName,
                ct
            )
        )
        {
            return Error.Forbidden(
                "FeatureNotEnabled",
                $"Feature '{template.RequiredFeatureName}' is not enabled for this tenant's edition."
            );
        }

        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        IEnumerable<Identity.Domain.Entities.Permission> candidatePool = allPermissions;

        if (targetTenantId.HasValue)
        {
            var tenantPermIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                targetTenantId.Value,
                ct
            );
            var tenantPermSet = tenantPermIds.ToHashSet();
            candidatePool = allPermissions.Where(p =>
                !p.PlatformOnly && tenantPermSet.Contains(p.Id)
            );

            if (_featureChecker is not null && _permissionCatalog is not null)
            {
                candidatePool =
                    await PermissionCatalogTenantScopeHelper.FilterForExplicitTenantAsync(
                        candidatePool,
                        targetTenantId.Value,
                        _featureChecker,
                        _permissionCatalog,
                        ct
                    );
            }
        }

        var callerPerms = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var assignments = new List<PermissionAssignment>();

        foreach (var permission in candidatePool)
        {
            var (included, templateScope) = template.ResolvePermission(permission);
            if (!included)
                continue;

            var code = $"{permission.Resource}.{permission.Action}";
            if (!callerPerms.Contains(code))
                continue;

            var effectiveScope = ClampRecordScopeToCallerCeiling(templateScope, code);
            assignments.Add(
                new PermissionAssignment(
                    PermissionId: _idEncryption.Encrypt(permission.Id),
                    ScopeOverride: null,
                    RestrictedFields: null,
                    RecordScope: effectiveScope
                )
            );
        }

        if (assignments.Count == 0)
        {
            return Error.Forbidden(
                "Identity.TemplateNoEntitledPermissions",
                "None of the permissions in this template are available to your account in the active tenant."
            );
        }

        var createCommand = new CreateRoleCommand(
            NameEn: string.IsNullOrWhiteSpace(request.NameEn)
                ? template.NameEn
                : request.NameEn.Trim(),
            NameAr: string.IsNullOrWhiteSpace(request.NameAr)
                ? template.NameAr
                : request.NameAr.Trim(),
            Code: string.IsNullOrWhiteSpace(request.Code)
                ? template.DefaultCode
                : request.Code.Trim(),
            DescriptionEn: string.IsNullOrWhiteSpace(request.DescriptionEn)
                ? template.DescriptionEn
                : request.DescriptionEn.Trim(),
            DescriptionAr: string.IsNullOrWhiteSpace(request.DescriptionAr)
                ? template.DescriptionAr
                : request.DescriptionAr.Trim(),
            TenantId: targetTenantId.HasValue ? _idEncryption.Encrypt(targetTenantId.Value) : null,
            Priority: request.Priority,
            DefaultLandingTarget: null,
            IsLandingEnforced: false,
            PermissionIds: null,
            Permissions: assignments
        )
        {
            StepUpToken = request.StepUpToken,
            IdempotencyKey = request.IdempotencyKey,
        };

        return await _mediator.Send(createCommand, ct);
    }

    private string? ClampRecordScopeToCallerCeiling(string? templateScope, string permissionCode)
    {
        if (_currentUser.IsSystemProtectedAdmin || _currentUser.IsSuperAdmin)
            return string.IsNullOrWhiteSpace(templateScope) ? null : templateScope;

        if (
            _currentUser.PermissionRecordScopes.TryGetValue(permissionCode, out var callerScopeRaw)
            && RecordScopeNames.TryParse(callerScopeRaw, out var callerScope)
            && callerScope != RecordScopeKind.None
        )
        {
            if (string.IsNullOrWhiteSpace(templateScope))
                return callerScopeRaw.Trim().ToLowerInvariant();

            if (
                RecordScopeNames.TryParse(templateScope, out var requestedScope)
                && !BoundGrantEvaluator.ScopeDominates(callerScope, requestedScope)
            )
            {
                return callerScopeRaw.Trim().ToLowerInvariant();
            }

            return templateScope;
        }

        return RecordScopeNames.Own;
    }
}
