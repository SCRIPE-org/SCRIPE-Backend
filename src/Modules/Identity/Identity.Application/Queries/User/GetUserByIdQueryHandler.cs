using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUserByIdQuery
/// </summary>
public sealed class GetUserByIdQueryHandler
    : IRequestHandler<GetUserByIdQuery, Result<UserResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetUserByIdQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying user entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetUserByIdQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetUserByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<UserResponse>> Handle(GetUserByIdQuery request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }
        var id = idDecrypted.Value;

        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(user.TenantId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        return _mapper.Map<UserResponse>(user);
    }
}
