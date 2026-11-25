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
// CREATE FOR MY TENANT
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="CreateCurrentTenantUserGroupCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateCurrentTenantUserGroupCommandHandler
    : IRequestHandler<CreateCurrentTenantUserGroupCommand, Result<string>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateCurrentTenantUserGroupCommandHandler"/> class.
    /// </summary>
    public CreateCurrentTenantUserGroupCommandHandler(
        IUserGroupRepository repo,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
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
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    /// <summary>
    /// Handles the create current tenant user group operation.
    /// </summary>
    public async Task<Result<string>> Handle(
        CreateCurrentTenantUserGroupCommand request,
        CancellationToken ct
    )
    {
        // Super admins (tenantId = null) create system-level groups.
        // Tenant admins create groups scoped to their own tenant.
        var tenantId = _currentUser.TenantId;

        if (!_currentUser.HasPermissionForTenant("user_groups.create", tenantId))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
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
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(
            async (cancellationToken) =>
            {
                // Only enforce quota for tenant-scoped groups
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
