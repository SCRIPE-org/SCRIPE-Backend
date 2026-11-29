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

    /// <summary>
    /// Initializes a new instance of <see cref="GetRolePermissionsQueryHandler"/>.
    /// </summary>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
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

    /// <summary>
    /// Handles <see cref="GetRolePermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
