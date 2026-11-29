using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetAdminsByTenantIdQuery - returns admins for a specific tenant
/// </summary>
public sealed class GetAdminsByTenantIdQueryHandler
    : IRequestHandler<GetAdminsByTenantIdQuery, Result<PagedResult<AdminListResponse>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAdminsByTenantIdQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetAdminsByTenantIdQueryHandler(
        IAdminRepository adminRepository,
        IDataScopeService dataScopeService,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _dataScopeService = dataScopeService;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetAdminsByTenantIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetAdminsByTenantIdQuery request,
        CancellationToken ct
    )
    {
        // Decrypt and validate tenant ID
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var tenantId = tenantIdDecrypted.Value;

        // Verify the user has access to view admins for this tenant
        var userAccessibleTenants = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );
        if (userAccessibleTenants != null && !userAccessibleTenants.Contains(tenantId))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        // Filter by the specific tenant only
        var result = await _adminRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            new[] { tenantId },
            systemAdminsOnly: false,
            ct
        );

        var dtos = _mapper.Map<List<AdminListResponse>>(result.Items);

        // Compute CanModify — all admins are in the same tenant
        var tenantAdminCount = await _adminRepository.CountByTenantIdAsync(tenantId, ct);
        for (var i = 0; i < dtos.Count; i++)
        {
            var entity = result.Items[i];
            if (entity.IsProtected || tenantAdminCount <= 1)
            {
                dtos[i] = dtos[i] with { CanModify = false };
            }
        }

        return new PagedResult<AdminListResponse>(
            dtos,
            result.TotalCount,
            request.Page,
            request.PageSize
        );
    }
}
