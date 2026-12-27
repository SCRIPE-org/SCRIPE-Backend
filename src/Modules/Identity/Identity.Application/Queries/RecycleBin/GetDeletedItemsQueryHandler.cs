using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.DTOs.RecycleBin;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Queries.RecycleBin;

/// <summary>
/// Handler for GetDeletedItemsQuery
/// Returns all soft-deleted Tenants, Users, CustomerAccounts, and Roles
/// </summary>
public sealed class GetDeletedItemsQueryHandler
    : IRequestHandler<GetDeletedItemsQuery, Result<DeletedItemsResponse>>
{
    private readonly IRecycleBinRepository _recycleBinRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly int _retentionDays;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetDeletedItemsQueryHandler"/>.
    /// </summary>
    /// <param name="recycleBinRepository">Repository for retrieving soft-deleted entities in the recycle bin.</param>
    /// <param name="idEncryption">Service for encrypting internal entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="configuration">Application configuration provider for retention policy settings.</param>
    /// <param name="dataScopeService">Optional data-scope service for multi-tenant recycle-bin scoping.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for verified platform super-user global recycle-bin queries.</param>
    public GetDeletedItemsQueryHandler(
        IRecycleBinRepository recycleBinRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IConfiguration configuration,
        IDataScopeService? dataScopeService = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _recycleBinRepository = recycleBinRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _rlsElevation = rlsElevation;
        _retentionDays = configuration.GetValue(
            "BackgroundJobs:SoftDeleteCleanup:RetentionDays",
            30
        );
    }

    /// <summary>
    /// Handles <see cref="GetDeletedItemsQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<DeletedItemsResponse>> Handle(
        GetDeletedItemsQuery request,
        CancellationToken ct
    )
    {
        // Every Get*Async call below is IgnoreQueryFilters-based and otherwise returns every
        // tenant's deleted rows. tenantId scopes Users/CustomerAccounts/Roles/UserGroups to the caller's
        // own tenant; a platform user (TenantId == null) keeps seeing everything. Deleted
        // Tenants themselves have no tenant to scope by and are platform-user only.
        // See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-9.
        var callerTenantId = _currentUser.TenantId;
        var isProtected = AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser);
        IReadOnlyList<Guid?> queryTenantIds = [callerTenantId];

        if (!callerTenantId.HasValue && !isProtected)
        {
            if (_dataScopeService == null)
            {
                return Error.Forbidden(ErrorCodes.Forbidden, "Access denied.");
            }

            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "recycle_bin.view",
                ct
            );
            var distinctTenantIds = accessibleTenantIds
                ?.Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();
            if (distinctTenantIds == null || distinctTenantIds.Count == 0)
            {
                return Error.Forbidden(ErrorCodes.Forbidden, "Access denied.");
            }

            queryTenantIds = distinctTenantIds.Select(id => (Guid?)id).ToList();
        }

        // Fetch all deleted items sequentially (DbContext is not thread-safe).
        // Elevate ONLY for verified platform super-users operating without a tenant filter.
        using var rlsScope =
            !callerTenantId.HasValue && isProtected
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "GetDeletedItems.PlatformScope"
                )
                : null;
        var deletedTenants =
            callerTenantId.HasValue || !isProtected
                ? []
                : await _recycleBinRepository.GetDeletedTenantsAsync(ct);
        var deletedUsers = (
            await _recycleBinRepository.GetDeletedUsersAsync(queryTenantIds[0], ct)
        ).ToList();
        var deletedCustomerAccounts = (
            await _recycleBinRepository.GetDeletedCustomerAccountsAsync(queryTenantIds[0], ct)
        ).ToList();
        var deletedRoles = (
            await _recycleBinRepository.GetDeletedRolesAsync(queryTenantIds[0], ct)
        ).ToList();
        var deletedUserGroups = (
            await _recycleBinRepository.GetDeletedUserGroupsAsync(queryTenantIds[0], ct)
        ).ToList();

        if (queryTenantIds.Count > 1)
        {
            for (var i = 1; i < queryTenantIds.Count; i++)
            {
                var scopedTenantId = queryTenantIds[i];
                deletedUsers.AddRange(
                    await _recycleBinRepository.GetDeletedUsersAsync(scopedTenantId, ct)
                );
                deletedCustomerAccounts.AddRange(
                    await _recycleBinRepository.GetDeletedCustomerAccountsAsync(scopedTenantId, ct)
                );
                deletedRoles.AddRange(
                    await _recycleBinRepository.GetDeletedRolesAsync(scopedTenantId, ct)
                );
                deletedUserGroups.AddRange(
                    await _recycleBinRepository.GetDeletedUserGroupsAsync(scopedTenantId, ct)
                );
            }

            deletedUsers = deletedUsers.DistinctBy(x => x.Id).ToList();
            deletedCustomerAccounts = deletedCustomerAccounts.DistinctBy(x => x.Id).ToList();
            deletedRoles = deletedRoles.DistinctBy(x => x.Id).ToList();
            deletedUserGroups = deletedUserGroups.DistinctBy(x => x.Id).ToList();
        }

        var now = DateTime.UtcNow;

        var tenants = deletedTenants
            .Select(t => new DeletedItemDto(
                Id: _idEncryption.Encrypt(t.Id),
                EntityType: "Tenant",
                Name: $"{t.Name} ({t.Code})",
                Email: null,
                TenantName: t.ParentTenant?.Name,
                DeletedAt: t.DeletedAt,
                DeletedByName: null, // Could be resolved via user lookup, but keeping it simple
                DaysUntilPermanent: CalculateDaysRemaining(t.DeletedAt, now)
            ))
            .ToList();

        var users = deletedUsers
            .Select(a => new DeletedItemDto(
                Id: _idEncryption.Encrypt(a.Id),
                EntityType: "User",
                Name: $"{a.FirstName} {a.LastName}".Trim(),
                Email: string.IsNullOrWhiteSpace(a.Email) ? a.Username : a.Email,
                TenantName: a.Tenant?.Name,
                DeletedAt: a.DeletedAt,
                DeletedByName: null,
                DaysUntilPermanent: CalculateDaysRemaining(a.DeletedAt, now)
            ))
            .ToList();

        var customerAccounts = deletedCustomerAccounts
            .Select(u => new DeletedItemDto(
                Id: _idEncryption.Encrypt(u.Id),
                EntityType: "CustomerAccount",
                Name: $"{u.FirstName} {u.LastName}".Trim(),
                Email: u.Email ?? u.Username,
                TenantName: u.Tenant?.Name,
                DeletedAt: u.DeletedAt,
                DeletedByName: null,
                DaysUntilPermanent: CalculateDaysRemaining(u.DeletedAt, now)
            ))
            .ToList();

        var roles = deletedRoles
            .Select(r => new DeletedItemDto(
                Id: _idEncryption.Encrypt(r.Id),
                EntityType: "Role",
                Name: $"{r.NameEn} ({r.Code})",
                Email: null,
                TenantName: r.Tenant?.Name,
                DeletedAt: r.DeletedAt,
                DeletedByName: null,
                DaysUntilPermanent: CalculateDaysRemaining(r.DeletedAt, now)
            ))
            .ToList();

        var userGroups = deletedUserGroups
            .Select(ug => new DeletedItemDto(
                Id: _idEncryption.Encrypt(ug.Id),
                EntityType: "UserGroup",
                Name: $"{ug.NameEn} ({ug.Code})",
                Email: null,
                TenantName: ug.Tenant?.Name,
                DeletedAt: ug.DeletedAt,
                DeletedByName: null,
                DaysUntilPermanent: CalculateDaysRemaining(ug.DeletedAt, now)
            ))
            .ToList();

        return new DeletedItemsResponse(
            Tenants: tenants,
            Users: users,
            CustomerAccounts: customerAccounts,
            Roles: roles,
            UserGroups: userGroups,
            TotalCount: tenants.Count + users.Count + customerAccounts.Count + roles.Count + userGroups.Count
        );
    }

    private int CalculateDaysRemaining(DateTime? deletedAt, DateTime now)
    {
        if (deletedAt == null)
            return _retentionDays;
        var daysSinceDeletion = (int)(now - deletedAt.Value).TotalDays;
        return Math.Max(0, _retentionDays - daysSinceDeletion);
    }
}
