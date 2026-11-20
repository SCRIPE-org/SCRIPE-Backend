using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Role;

/// <summary>
/// Handler for GetRoleAdminCountQuery
/// </summary>
public sealed class GetRoleAdminCountQueryHandler
    : IRequestHandler<GetRoleAdminCountQuery, Result<int>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetRoleAdminCountQueryHandler"/>.
    /// </summary>
    /// <param name="roleRepository">Repository for querying role and role-permission assignments.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    public GetRoleAdminCountQueryHandler(
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetRoleAdminCountQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<int>> Handle(GetRoleAdminCountQuery request, CancellationToken ct)
    {
        var decryptedIdDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (decryptedIdDecrypted is null || decryptedIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }
        var decryptedId = decryptedIdDecrypted.Value;

        var role = await _roleRepository.GetByIdIgnoringFiltersAsync(decryptedId, ct);
        if (role == null || !_currentUser.HasPermissionForTenant("roles.view", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        var count = await _roleRepository.CountAdminsWithRoleAsync(decryptedId, ct);
        return Result<int>.Success(count);
    }
}
