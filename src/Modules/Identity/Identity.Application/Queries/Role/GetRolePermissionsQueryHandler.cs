using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRolePermissionsQuery
/// </summary>
public sealed class GetRolePermissionsQueryHandler
    : IRequestHandler<GetRolePermissionsQuery, Result<List<RolePermissionResponse>>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public GetRolePermissionsQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<List<RolePermissionResponse>>> Handle(
        GetRolePermissionsQuery request,
        CancellationToken ct
    )
    {
        Guid id;
        if (Guid.TryParse(request.RoleId, out var directGuid))
        {
            id = directGuid;
        }
        else
        {
            var idDecrypted = _idEncryption.TryDecrypt(request.RoleId);
            if (idDecrypted is null || idDecrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("role") }]
                );
            }
            id = idDecrypted.Value;
        }

        var role = await _roleRepository.GetWithPermissionsAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        if (!_currentUser.HasPermissionForTenant("roles.view", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        return _mapper.Map<List<RolePermissionResponse>>(role.RolePermissions.ToList());
    }
}
