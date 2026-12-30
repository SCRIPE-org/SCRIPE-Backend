using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUserRolesQuery
/// </summary>
public sealed class GetUserRolesQueryHandler
    : IRequestHandler<GetUserRolesQuery, Result<List<UserRoleResponse>>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUserRolesQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetUserRolesQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetUserRolesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<UserRoleResponse>>> Handle(
        GetUserRolesQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.UserId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var id = idDecrypted.Value;

        var user = await _userRepository.GetWithRolesAsync(id, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Data-scope check — mirrors GetUserByIdQueryHandler (same "users.view" permission,
        // same controller). GetWithRolesAsync uses IgnoreQueryFilters, so without this a user
        // holding the ordinary users.view permission could enumerate another tenant's user's
        // full role list by ID. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-5.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }

            var userTenantIds = user
                .UserRoles.Where(ar => !ar.IsDeleted && ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .ToList();

            if (
                userTenantIds.Count == 0
                || !userTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        var activeRoles = user
            .UserRoles.Where(ar =>
                !ar.IsDeleted
                && (
                    accessibleTenantIds == null
                    || (ar.TenantId.HasValue && accessibleTenantIds.Contains(ar.TenantId.Value))
                )
            )
            .ToList();
        return _mapper.Map<List<UserRoleResponse>>(activeRoles);
    }
}
