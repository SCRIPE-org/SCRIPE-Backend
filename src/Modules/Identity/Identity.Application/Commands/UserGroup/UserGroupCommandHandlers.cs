using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

// ═══════════════════════════════════════════════════════════════
// CREATE
// ═══════════════════════════════════════════════════════════════

public sealed class CreateUserGroupCommandHandler : ICommandHandler<CreateUserGroupCommand, string>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public CreateUserGroupCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateUserGroupCommand request, CancellationToken ct)
    {
        // TenantId is optional — null means a system-level group (like system roles)
        Guid? tenantId = request.TenantId;

        if (await _repo.CodeExistsInTenantAsync(request.Code, tenantId, ct: ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = "Code" }]
            );
        }

        // ===== QUOTA CHECK + CREATE =====
        try
        {
            await _unitOfWork.BeginTransactionAsync(ct);

            if (tenantId.HasValue)
            {
                var quotaResult = await _quotaService.CanCreateUserGroupAsync(tenantId.Value, ct);
                if (quotaResult.IsFailure)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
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

            await _repo.AddAsync(group, ct);

            // Process roles
            if (request.RoleIds != null && request.RoleIds.Count > 0)
            {
                var roleIds = request
                    .RoleIds.Select(id => _idEncryption.Decrypt(id))
                    .Where(id => id != Guid.Empty)
                    .ToList();
                await _repo.SetRolesAsync(group.Id, roleIds, ct);
            }

            await _unitOfWork.CommitTransactionAsync(ct);

            // Notify quota counter system of the new user group
            if (tenantId.HasValue)
                await _quotaService.OnResourceCreatedAsync(tenantId.Value, "usergroup", ct);

            return _idEncryption.Encrypt(group.Id);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}

// ═══════════════════════════════════════════════════════════════
// CREATE FOR MY TENANT
// ═══════════════════════════════════════════════════════════════

public sealed class CreateUserGroupForMyTenantCommandHandler
    : ICommandHandler<CreateUserGroupForMyTenantCommand, string>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public CreateUserGroupForMyTenantCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(
        CreateUserGroupForMyTenantCommand request,
        CancellationToken ct
    )
    {
        // Super admins (tenantId = null) create system-level groups.
        // Tenant admins create groups scoped to their own tenant.
        var tenantId = _currentUser.TenantId;

        if (await _repo.CodeExistsInTenantAsync(request.Code, tenantId, ct: ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = "Code" }]
            );
        }

        // ===== QUOTA CHECK + CREATE =====
        try
        {
            await _unitOfWork.BeginTransactionAsync(ct);

            // Only enforce quota for tenant-scoped groups
            if (tenantId.HasValue)
            {
                var quotaResult = await _quotaService.CanCreateUserGroupAsync(tenantId.Value, ct);
                if (quotaResult.IsFailure)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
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

            await _repo.AddAsync(group, ct);

            // Process roles
            if (request.RoleIds != null && request.RoleIds.Count > 0)
            {
                var roleIds = request
                    .RoleIds.Select(id => _idEncryption.Decrypt(id))
                    .Where(id => id != Guid.Empty)
                    .ToList();
                await _repo.SetRolesAsync(group.Id, roleIds, ct);
            }

            await _unitOfWork.CommitTransactionAsync(ct);

            // Notify quota counter system of the new user group
            if (tenantId.HasValue)
                await _quotaService.OnResourceCreatedAsync(tenantId.Value, "usergroup", ct);

            return _idEncryption.Encrypt(group.Id);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}

// ═══════════════════════════════════════════════════════════════
// UPDATE
// ═══════════════════════════════════════════════════════════════

public sealed class UpdateUserGroupCommandHandler : ICommandHandler<UpdateUserGroupCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public UpdateUserGroupCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateUserGroupCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(id, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        group.NameEn = request.NameEn;
        group.NameAr = request.NameAr;
        group.DescriptionEn = request.DescriptionEn;
        group.DescriptionAr = request.DescriptionAr;
        group.IsActive = request.IsActive;

        _repo.Update(group);

        // Process roles
        if (request.RoleIds != null)
        {
            var roleIds = request
                .RoleIds.Select(rid => _idEncryption.Decrypt(rid))
                .Where(rid => rid != Guid.Empty)
                .ToList();
            await _repo.SetRolesAsync(group.Id, roleIds, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// DELETE
// ═══════════════════════════════════════════════════════════════

public sealed class DeleteUserGroupCommandHandler : ICommandHandler<DeleteUserGroupCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantQuotaService _quotaService;
    private readonly ILocalizer _l;

    public DeleteUserGroupCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ITenantQuotaService quotaService,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _quotaService = quotaService;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteUserGroupCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(id, ct);
        var tenantId = group?.TenantId;

        var count = await _repo.BulkDeleteAsync(new[] { id }, request.CascadeAdmins, ct);

        if (count == 0)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        // Notify quota counter system of the deleted user group
        if (tenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(tenantId.Value, "usergroup", ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// ADD MEMBERS
// ═══════════════════════════════════════════════════════════════

public sealed class AddMembersToGroupCommandHandler : ICommandHandler<AddMembersToGroupCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public AddMembersToGroupCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(AddMembersToGroupCommand request, CancellationToken ct)
    {
        var groupId = _idEncryption.Decrypt(request.GroupId);
        if (groupId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        var adminIds = request
            .AdminIds.Select(id => _idEncryption.Decrypt(id))
            .Where(id => id != Guid.Empty)
            .ToList();

        if (adminIds.Count == 0)
            return Error.Validation(ErrorCodes.ValidationFailed, "No valid admin IDs provided");

        await _repo.AddMembersAsync(groupId, adminIds, ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// REMOVE MEMBER
// ═══════════════════════════════════════════════════════════════

public sealed class RemoveMemberFromGroupCommandHandler
    : ICommandHandler<RemoveMemberFromGroupCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;

    public RemoveMemberFromGroupCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(RemoveMemberFromGroupCommand request, CancellationToken ct)
    {
        var groupId = _idEncryption.Decrypt(request.GroupId);
        var adminId = _idEncryption.Decrypt(request.AdminId);

        if (groupId == Guid.Empty || adminId == Guid.Empty)
            return Error.Validation(ErrorCodes.InvalidId, "Invalid group or admin ID");

        var removed = await _repo.RemoveMemberAsync(groupId, adminId, ct);
        if (!removed)
            return Error.NotFound(ErrorCodes.NotFound, "Member not found in this group");

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// SET ROLES
// ═══════════════════════════════════════════════════════════════

public sealed class SetGroupRolesCommandHandler : ICommandHandler<SetGroupRolesCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SetGroupRolesCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(SetGroupRolesCommand request, CancellationToken ct)
    {
        var groupId = _idEncryption.Decrypt(request.GroupId);
        if (groupId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        var roleIds = request
            .RoleIds.Select(id => _idEncryption.Decrypt(id))
            .Where(id => id != Guid.Empty)
            .ToList();

        await _repo.SetRolesAsync(groupId, roleIds, ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
// SET RESTRICTIONS
// ═══════════════════════════════════════════════════════════════

public sealed class SetGroupRestrictionsCommandHandler
    : ICommandHandler<SetGroupRestrictionsCommand>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SetGroupRestrictionsCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(SetGroupRestrictionsCommand request, CancellationToken ct)
    {
        var groupId = _idEncryption.Decrypt(request.GroupId);
        if (groupId == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        var restrictions = request.Restrictions.Select(
            r => new Identity.Domain.Entities.UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = groupId,
                PermissionCode = r.PermissionCode,
                RestrictedFieldsJson = System.Text.Json.JsonSerializer.Serialize(
                    r.RestrictedFields
                ),
            }
        );

        await _repo.SetRestrictionsAsync(groupId, restrictions, ct);

        return Result.Success();
    }
}
