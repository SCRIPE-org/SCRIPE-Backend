using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetAdminRolesQuery
/// </summary>
public sealed class GetAdminRolesQueryHandler
    : IRequestHandler<GetAdminRolesQuery, Result<List<AdminRoleResponse>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAdminRolesQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetAdminRolesQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetAdminRolesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<AdminRoleResponse>>> Handle(
        GetAdminRolesQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.AdminId);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Data-scope check — mirrors GetAdminByIdQueryHandler (same "admins.view" permission,
        // same controller). GetWithRolesAsync uses IgnoreQueryFilters, so without this an admin
        // holding the ordinary admins.view permission could enumerate another tenant's admin's
        // full role list by ID. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-5.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            var adminTenantIds = admin
                .AdminRoles.Where(ar => !ar.IsDeleted && ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .ToList();

            if (
                adminTenantIds.Count == 0
                || !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid))
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        var activeRoles = admin
            .AdminRoles.Where(ar =>
                !ar.IsDeleted
                && (
                    accessibleTenantIds == null
                    || (ar.TenantId.HasValue && accessibleTenantIds.Contains(ar.TenantId.Value))
                )
            )
            .ToList();
        return _mapper.Map<List<AdminRoleResponse>>(activeRoles);
    }
}
