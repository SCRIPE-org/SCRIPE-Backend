using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CREATE
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="CreateUserGroupCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateUserGroupCommandHandler
    : IRequestHandler<CreateUserGroupCommand, Result<string>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateUserGroupCommandHandler"/> class.
    /// </summary>
    public CreateUserGroupCommandHandler(
        IUserGroupRepository repo,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the create user group operation.
    /// </summary>
    public async Task<Result<string>> Handle(CreateUserGroupCommand request, CancellationToken ct)
    {
        // TenantId is optional — null means a system-level group (like system roles)
        Guid? tenantId = request.TenantId;

        // Data scope does not establish target access when it resolves to null. Enforce
        // the shared permission + tenant policy for both tenant and system-level targets.
        if (!_currentUser.HasPermissionForTenant("user_groups.create", tenantId))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Data-scope guard: this endpoint accepts an explicit client-supplied TenantId (unlike
        // the safer current-tenant sibling, which always uses the caller's own ambient
        // tenant) -- without this check, any admin holding the ordinary user_groups.create
        // permission could create a group under ANY tenant, or a global (TenantId=null) group
        // even without unrestricted scope.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "user_groups.create",
            ct
        );
        if (tenantId.HasValue)
        {
            if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId.Value))
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }
        }
        else if (accessibleTenantIds != null)
        {
            return Error.Validation(
                ErrorCodes.RoleInsufficientPriority,
                _l["role.fallbackMustBeSameTenant"]
            );
        }

        if (await _repo.CodeExistsInTenantAsync(request.Code, tenantId, ct: ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = "Code" }]
            );
        }

        if (
            !EncryptedIdListResolver.TryResolveAll(
                request.RoleIds ?? [],
                _idEncryption,
                out var roleIds
            )
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }

        var roleValidation = await RoleAssignabilityGuard.ValidateRoleIdsAsync(
            _roleRepository,
            _adminRepository,
            _currentUser,
            roleIds,
            tenantId,
            _l,
            ct
        );
        if (roleValidation.IsFailure)
            return roleValidation.Error;

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        Guid groupId = Guid.Empty;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                if (tenantId.HasValue)
                {
                    var quotaResult = await _quotaService.CanCreateUserGroupAsync(
                        tenantId.Value,
                        cancellationToken
                    );
                    if (quotaResult.IsFailure)
                    {
                        return Error.Validation(quotaResult.Error.Message);
                    }
                }

                var group = new Identity.Domain.Entities.UserGroup
                {
                    Id = Guid.NewGuid(),
                    NameEn = request.NameEn,
                    NameAr = request.NameAr,
                    Code = request.Code,
                    DescriptionEn = request.DescriptionEn,
                    DescriptionAr = request.DescriptionAr,
                    TenantId = tenantId,
                    IsActive = true,
                };

                await _repo.AddAsync(group, cancellationToken);

                if (roleIds.Count > 0)
                    await _repo.SetRolesAsync(group.Id, roleIds, cancellationToken);

                await _unitOfWork.SaveChangesAsync(cancellationToken);

                groupId = group.Id;
                return _idEncryption.Encrypt(group.Id);
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        // Notify quota counter system of the new user group (outside transaction, after commit)
        if (tenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(tenantId.Value, "usergroup", ct);

        return txResult;
    }
}
