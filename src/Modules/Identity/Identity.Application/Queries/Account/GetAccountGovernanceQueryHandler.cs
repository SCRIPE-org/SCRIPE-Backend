using System.Text.Json;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.User;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountGovernanceQuery"/>.
/// Loads assigned roles, effective permissions grouped by B2B module with provenance traces,
/// allowed OrgCore branches, and feature-flagged Vacation Delegation records.
/// </summary>
public sealed class GetAccountGovernanceQueryHandler
    : IRequestHandler<GetAccountGovernanceQuery, Result<AccountGovernanceDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountGovernanceQueryHandler"/>.
    /// </summary>
    public GetAccountGovernanceQueryHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _featureChecker = featureChecker;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <summary>
    /// Loads effective permissions, role personas, allowed branches, and authority delegations.
    /// </summary>
    public async Task<Result<AccountGovernanceDto>> Handle(
        GetAccountGovernanceQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid userId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var user = await _userRepository.GetWithRolesAsync(userId, ct);
        if (user is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var mapped = AccountPrincipalContextResolver.ApplySessionScope(
            _mapper.Map<UserResponse>(user),
            _currentUser
        );
        var isScoped = AccountPrincipalContextResolver.IsScopedSession(_currentUser);
        var isSuperUser = user.IsSuperUser && !isScoped;
        var delegations = (
            await _sovereignRepository.GetDelegationsAsync(userId, user.TenantId, ct)
        ) ?? [];
        var personas = (await _sovereignRepository.GetTenantRolePersonasAsync(user.TenantId, ct))
            ?? [];

        var isPlatformUser = !user.TenantId.HasValue || user.TenantId.Value == Guid.Empty;
        var activeTenantGuid = isPlatformUser
            ? (Guid?)null
            : (
                _currentUser.IsMembershipContext
                && _currentUser.EffectiveTenantId is { } effTenantId
                && effTenantId != Guid.Empty
                    ? effTenantId
                    : user.TenantId
            );

        var branchResolution =
            await Services.AccountPrincipalContextResolver.ResolveAccessibleBranchesAsync(
                activeTenantGuid,
                user.ActiveBranchName,
                _branchReader,
                _scopeAccessResolver,
                _idEncryption,
                ct
            );

        var primaryRoleName = mapped.Roles.FirstOrDefault()?.RoleNameEn
            ?? (isSuperUser ? "System Super User" : "Enterprise Operator");
        var scopeLabel =
            isSuperUser && isPlatformUser
                ? "Global Platform"
                : (branchResolution.ActiveBranchName ?? mapped.TenantName ?? "Organization Scope");
        var editionLabel =
            user.TenantId == null
                ? "Platform Sovereign Tier"
                : (mapped.EditionName ?? "Enterprise Edition");

        var effectivePerms = mapped
            .Permissions.Select(code =>
            {
                var parts = code.Split('.', 2);
                var resource = parts[0];
                var action = parts.Length > 1 ? parts[1] : "access";
                var module = ClassifyB2BModule(resource);
                var provenance = $"{editionLabel} → {scopeLabel} → {primaryRoleName} → {code}";
                return new AccountEffectivePermissionDto(
                    code,
                    module,
                    resource,
                    action,
                    primaryRoleName,
                    scopeLabel,
                    provenance
                );
            })
            .Take(80)
            .ToList();

        var personaDtos = personas
            .Select(p => new AccountRolePersonaOptionDto(
                _idEncryption.Encrypt(p.RoleId),
                p.RoleName,
                p.Description,
                p.IsSystemRole,
                p.PermissionCodes.Count,
                p.PermissionCodes.Take(8).ToList()
            ))
            .ToList();

        var delegationDtos = new List<AccountDelegationItemDto>();
        foreach (var d in delegations)
        {
            var grantorName = await _sovereignRepository.ResolveUserDisplayNameAsync(
                d.PrincipalUserId,
                ct
            ) ?? "Grantor User";
            var delegateName = !string.IsNullOrWhiteSpace(d.DelegateDisplayName)
                ? d.DelegateDisplayName
                : (
                    await _sovereignRepository.ResolveUserDisplayNameAsync(d.DelegateUserId, ct)
                    ?? "Delegate User"
                );

            List<string> perms = [];
            try
            {
                perms = JsonSerializer.Deserialize<List<string>>(d.GrantedScopesJson) ?? [];
            }
            catch (JsonException) { }

            var status =
                d.RevokedAtUtc.HasValue ? "Revoked"
                : d.ExpiresAtUtc <= DateTime.UtcNow ? "Expired"
                : "Active";

            delegationDtos.Add(
                new AccountDelegationItemDto(
                    _idEncryption.Encrypt(d.Id),
                    _idEncryption.Encrypt(d.PrincipalUserId),
                    grantorName,
                    _idEncryption.Encrypt(d.DelegateUserId),
                    delegateName,
                    perms,
                    d.StartsAtUtc,
                    d.ExpiresAtUtc,
                    status,
                    d.Justification
                )
            );
        }

        var allowedBranches = branchResolution
            .AvailableBranches.Select(b => b.BranchName)
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (isPlatformUser && !isScoped && allowedBranches.Count == 0)
        {
            allowedBranches.Add("All Platform Branches (Unrestricted)");
        }

        var isVacationDelegationEnabled = false;
        if (_featureChecker is not null && user.TenantId.HasValue)
        {
            isVacationDelegationEnabled = await _featureChecker.IsEnabledAsync(
                user.TenantId.Value,
                "Identity.VacationDelegation",
                ct
            );
        }

        return new AccountGovernanceDto(
            isSuperUser,
            user.IsProtected,
            isVacationDelegationEnabled,
            mapped.TenantName
                ?? (user.TenantId == null ? "SCRIPE Platform Root" : "Enterprise Organization"),
            branchResolution.ActiveBranchName,
            allowedBranches,
            mapped.Roles,
            effectivePerms,
            personaDtos,
            delegationDtos,
            mapped.RestrictedFields
        );
    }

    private static string ClassifyB2BModule(string resource)
    {
        var r = resource.ToLowerInvariant();
        if (
            r.Contains("crm")
            || r.Contains("lead")
            || r.Contains("opportunit")
            || r.Contains("pipeline")
            || r.Contains("deal")
            || r.Contains("contact")
            || r.Contains("account")
        )
            return "CRM";
        if (
            r.Contains("hr")
            || r.Contains("staff")
            || r.Contains("payroll")
            || r.Contains("attendance")
            || r.Contains("department")
            || r.Contains("employee")
        )
            return "HRMS";
        if (
            r.Contains("venue")
            || r.Contains("court")
            || r.Contains("facility")
            || r.Contains("booking")
            || r.Contains("maintenance")
            || r.Contains("pricing")
        )
            return "Venue";
        if (
            r.Contains("academy")
            || r.Contains("program")
            || r.Contains("roster")
            || r.Contains("term")
            || r.Contains("enrollment")
            || r.Contains("athlete")
        )
            return "Academy";
        if (r.Contains("custom") || r.Contains("field") || r.Contains("schema"))
            return "CustomFields";
        if (
            r.Contains("notification")
            || r.Contains("email")
            || r.Contains("announcement")
            || r.Contains("template")
            || r.Contains("comm")
        )
            return "Communication";
        return "Identity";
    }
}
