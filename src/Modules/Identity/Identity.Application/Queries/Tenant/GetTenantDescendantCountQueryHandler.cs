using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantDescendantCountQuery
/// </summary>
public sealed class GetTenantDescendantCountQueryHandler
    : IRequestHandler<GetTenantDescendantCountQuery, Result<int>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantDescendantCountQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetTenantDescendantCountQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetTenantDescendantCountQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<int>> Handle(
        GetTenantDescendantCountQuery request,
        CancellationToken ct
    )
    {
        var decryptedIdDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (decryptedIdDecrypted is null || decryptedIdDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var decryptedId = decryptedIdDecrypted.Value;

        if (
            !_currentUser.HasPermission("tenants.view")
            || !_currentUser.CanAccessTenant(decryptedId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds is not null && !accessibleTenantIds.Contains(decryptedId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var count = await _tenantRepository.GetDescendantCountAsync(decryptedId, ct);
        return Result<int>.Success(count);
    }
}
