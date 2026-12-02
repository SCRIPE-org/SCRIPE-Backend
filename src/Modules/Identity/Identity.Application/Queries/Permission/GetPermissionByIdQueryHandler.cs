using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Handler for GetPermissionByIdQuery
/// </summary>
public sealed class GetPermissionByIdQueryHandler
    : IRequestHandler<GetPermissionByIdQuery, Result<PermissionResponse>>
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetPermissionByIdQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    public GetPermissionByIdQueryHandler(
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Handles <see cref="GetPermissionByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PermissionResponse>> Handle(
        GetPermissionByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("permission") }]
            );
        }
        var id = idDecrypted.Value;

        var permission = await _permissionRepository.GetByIdAsync(id, ct);
        if (permission == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
        }

        var scoped = await PermissionCatalogTenantScopeHelper.FilterCatalogForCallerAsync(
            [permission],
            _currentUser,
            _featureChecker,
            _permissionCatalog,
            ct
        );
        if (scoped.Count == 0)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("permission"));
        }

        return _mapper.Map<PermissionResponse>(scoped[0]);
    }
}
