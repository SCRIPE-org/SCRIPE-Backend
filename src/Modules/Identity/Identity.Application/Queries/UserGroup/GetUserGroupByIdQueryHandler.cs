using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.UserGroup;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.UserGroup;

// ═══════════════════════════════════════════════════════════════
// GET BY ID (with full details)
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes read operations to resolve the <see cref="GetUserGroupById"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetUserGroupByIdQueryHandler
    : IRequestHandler<GetUserGroupByIdQuery, Result<UserGroupDetailResponse>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetUserGroupByIdQueryHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<UserGroupDetailResponse>> Handle(
        GetUserGroupByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );
        var id = idDecrypted.Value;

        var group = await _repo.GetByIdWithDetailsAsync(id, ct);
        if (group == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (!_currentUser.HasPermissionForTenant("user_groups.view", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        var members =
            group
                .AdminUserGroups?.Where(aug => aug.Admin != null && !aug.IsDeleted)
                .Select(aug => new UserGroupMemberResponse(
                    _idEncryption.Encrypt(aug.AdminId),
                    aug.Admin!.FirstName,
                    aug.Admin!.LastName,
                    aug.Admin!.Username,
                    aug.Admin!.Email,
                    aug.Admin!.IsActive
                ))
                .ToList()
            ?? [];

        var roles =
            group
                .UserGroupRoles?.Where(ugr => ugr.Role != null && !ugr.IsDeleted)
                .Select(ugr => new UserGroupRoleResponse(
                    _idEncryption.Encrypt(ugr.RoleId),
                    ugr.Role!.NameEn,
                    ugr.Role!.NameAr,
                    ugr.Role!.Code,
                    ugr.Role!.RolePermissions?.Count ?? 0
                ))
                .ToList()
            ?? [];

        var restrictions =
            group
                .UserGroupRestrictions?.Where(r => !r.IsDeleted)
                .Select(r => new UserGroupRestrictionResponse(
                    r.PermissionCode,
                    string.IsNullOrEmpty(r.RestrictedFieldsJson)
                        ? []
                        : System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                            r.RestrictedFieldsJson
                        ) ?? []
                ))
                .ToList()
            ?? [];

        return new UserGroupDetailResponse(
            _idEncryption.Encrypt(group.Id),
            group.NameEn,
            group.NameAr,
            group.Code,
            group.DescriptionEn,
            group.DescriptionAr,
            group.TenantId.HasValue ? _idEncryption.Encrypt(group.TenantId.Value) : null,
            group.Tenant?.Name,
            group.IsActive,
            group.CreatedAt,
            group.ModifiedAt,
            members,
            roles,
            restrictions
        );
    }
}
