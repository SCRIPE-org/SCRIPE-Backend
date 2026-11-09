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
