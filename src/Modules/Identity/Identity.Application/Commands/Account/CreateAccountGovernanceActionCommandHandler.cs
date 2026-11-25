using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using AdminEntity = Identity.Domain.Entities.Admin;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Handles <see cref="CreateAccountGovernanceActionCommand"/> across colleague authority
/// delegations, succession custody rules, and strict policy-validated emergency Break-Glass.
/// </summary>
public sealed partial class CreateAccountGovernanceActionCommandHandler
    : IRequestHandler<CreateAccountGovernanceActionCommand, Result<AccountDelegationItemDto>>
{
    private const int MaxBreakGlassHours = 4;
    private const int MaxBreakGlassScopes = 15;
    private const int MaxDelegationDays = 90;

    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IAdminRepository _adminRepository;
    private readonly IPermissionRepository? _permissionRepository;
    private readonly ITenantPermissionRepository? _tenantPermissionRepository;
    private readonly INotificationService? _notificationService;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IAdminPermissionCache? _permissionCache;
    private readonly ILogger<CreateAccountGovernanceActionCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAccountGovernanceActionCommandHandler"/>.
    /// </summary>
    public CreateAccountGovernanceActionCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        IAdminRepository adminRepository,
        IPermissionRepository? permissionRepository = null,
        ITenantPermissionRepository? tenantPermissionRepository = null,
        INotificationService? notificationService = null,
        IFeatureChecker? featureChecker = null,
        ILogger<CreateAccountGovernanceActionCommandHandler>? logger = null,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
        _adminRepository = adminRepository;
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _notificationService = notificationService;
        _featureChecker = featureChecker;
        _logger = logger;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Handles creation of a policy-validated delegation or emergency Break-Glass action.
    /// </summary>
    public async Task<Result<AccountDelegationItemDto>> Handle(
        CreateAccountGovernanceActionCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId || adminId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Personal Access Tokens cannot execute governance escalation or authority delegation actions."
            );
        }

        var p = request.Payload;
        if (p is null || string.IsNullOrWhiteSpace(p.ActionType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Governance action type is required."
            );

        var actionType = p.ActionType.Trim();
        var isBreakGlass = IsBreakGlassAction(actionType);
        var isDelegation = !isBreakGlass && IsDelegationAction(actionType);

        if (!isBreakGlass && !isDelegation)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                $"Unsupported governance action type '{actionType}'."
            );
        }

        var caller = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (caller is null || caller.IsDeleted || !caller.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var capability = await AccountScopePolicyHelper.ResolveCallerCapabilitiesAsync(
            caller,
            _currentUser,
            _permissionRepository,
            _tenantPermissionRepository,
            ct
        );

        var grantorName = FormatDisplayName(caller);

        if (isBreakGlass)
        {
            return await HandleBreakGlassAsync(caller, grantorName, p, capability, ct);
        }

        return await HandleDelegationAsync(
            caller,
            grantorName,
            NormalizeDelegationType(actionType),
            p,
            capability,
            ct
        );
    }

    private static bool IsBreakGlassAction(string actionType) =>
        string.Equals(actionType, "BreakGlass", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "RequestBreakGlass", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "BreakGlassElevation", StringComparison.OrdinalIgnoreCase);

    private static bool IsDelegationAction(string actionType) =>
        string.Equals(actionType, "DelegateAuthority", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "VacationActingAs", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "SuccessionCustody", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "Delegation", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeDelegationType(string actionType)
    {
        if (string.Equals(actionType, "SuccessionCustody", StringComparison.OrdinalIgnoreCase))
            return "SuccessionCustody";
        return "VacationActingAs";
    }

    private static string FormatDisplayName(AdminEntity admin)
    {
        var fullName = $"{admin.FirstName} {admin.LastName}".Trim();
        return string.IsNullOrWhiteSpace(fullName) ? admin.Username : fullName;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
