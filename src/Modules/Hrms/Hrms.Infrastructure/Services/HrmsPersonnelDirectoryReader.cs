using System.Collections.ObjectModel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Personnel;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Utilities;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Primary <see cref="IPersonnelDirectorySource"/> backed by HRMS staff records when
/// <c>Hrms.Enabled</c> is active for the tenant.
/// </summary>
public sealed class HrmsPersonnelDirectoryReader : IPersonnelDirectorySource
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 50;

    private readonly IUserReader _userReader;
    private readonly IStaffReader _staffReader;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffAssignmentRepository? _assignmentRepository;
    private readonly IIdEncryptionService? _idEncryption;

    /// <summary>
    /// Initializes a new instance of the <see cref="HrmsPersonnelDirectoryReader"/> class.
    /// </summary>
    public HrmsPersonnelDirectoryReader(
        IStaffReader staffReader,
        IStaffMemberRepository staffRepository,
        IUserReader userReader,
        IStaffAssignmentRepository? assignmentRepository = null,
        IIdEncryptionService? idEncryption = null
    )
    {
        _staffReader = staffReader;
        _userReader = userReader;
        _staffRepository = staffRepository;
        _assignmentRepository = assignmentRepository;
        _idEncryption = idEncryption;
    }

    /// <inheritdoc />
    public PersonnelSource Source => PersonnelSource.Hrms;

    /// <inheritdoc />
    public string? RequiredFeatureFlag => "Hrms.Enabled";

    /// <inheritdoc />
    public async Task<Result<PersonnelSummary>> GetByIdAsync(
        Guid tenantId,
        Guid personnelId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced personnel record was not found."
            );
        }

        var staff = await _staffRepository
            .AsNoTracking()
            .Where(s => s.Id == personnelId && s.TenantId == tenantId && !s.IsDeleted)
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.FirstName,
                s.LastName,
                s.Email,
                s.IsActive,
                s.IdentityUserId,
                s.HomeBranchId,
            })
            .FirstOrDefaultAsync(ct);

        if (staff is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced personnel record was not found."
            );
        }

        var eligible = await GetEligibleUsersAsync(
            tenantId,
            staff.IsActive && staff.IdentityUserId is Guid uid ? [(staff.Id, uid)] : [],
            ct
        );
        return new PersonnelSummary(
            staff.Id,
            tenantId,
            HrmsPersonnelLookupHelper.ResolveDisplayName(
                staff.FullName,
                staff.FirstName,
                staff.LastName
            ),
            staff.Email,
            staff.IsActive,
            PersonnelSource.Hrms,
            staff.IdentityUserId is Guid id && eligible.Contains((staff.Id, id)) ? id : null,
            ContactId: null,
            PrimaryBranchId: staff.HomeBranchId
        );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, PersonnelSummary>> GetByIdsAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || personnelIds is null || personnelIds.Count == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var distinctIds = personnelIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var rows = await _staffRepository
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted && distinctIds.Contains(s.Id))
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.FirstName,
                s.LastName,
                s.Email,
                s.IsActive,
                s.IdentityUserId,
                s.HomeBranchId,
            })
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return ReadOnlyDictionary<Guid, PersonnelSummary>.Empty;
        }

        var eligible = await GetEligibleUsersAsync(
            tenantId,
            rows.Where(row => row.IsActive && row.IdentityUserId.HasValue)
                .Select(row => (row.Id, row.IdentityUserId!.Value)),
            ct
        );
        var result = new Dictionary<Guid, PersonnelSummary>(rows.Count);
        foreach (var row in rows)
        {
            result[row.Id] = new PersonnelSummary(
                row.Id,
                tenantId,
                HrmsPersonnelLookupHelper.ResolveDisplayName(
                    row.FullName,
                    row.FirstName,
                    row.LastName
                ),
                row.Email,
                row.IsActive,
                PersonnelSource.Hrms,
                row.IsActive && row.IdentityUserId is Guid id && eligible.Contains((row.Id, id))
                    ? id
                    : null,
                ContactId: null,
                PrimaryBranchId: row.HomeBranchId
            );
        }

        return result;
    }

    /// <inheritdoc />
    public Task<Guid?> GetActivePersonnelIdForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => _staffReader.GetActiveStaffIdForUserAsync(tenantId, identityUserId, ct);

    /// <inheritdoc />
    public Task<IReadOnlyCollection<Guid>> GetAssignedOrganizationUnitIdsForUserAsync(
        Guid tenantId,
        Guid identityUserId,
        CancellationToken ct = default
    ) => _staffReader.GetAssignedOrganizationUnitIdsForUserAsync(tenantId, identityUserId, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<PersonnelSummary>> SearchActiveAsync(
        Guid tenantId,
        string? search = null,
        Guid? branchId = null,
        int pageSize = 20,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty)
        {
            return Array.Empty<PersonnelSummary>();
        }

        var boundedSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);
        IQueryable<StaffMember> query = _staffRepository
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted && s.IsActive);

        if (branchId.HasValue)
        {
            if (branchId.Value == Guid.Empty)
            {
                return Array.Empty<PersonnelSummary>();
            }

            var assignedStaffIds =
                await HrmsPersonnelLookupHelper.LoadAssignedStaffIdsForBranchAsync(
                    _assignmentRepository,
                    _idEncryption,
                    tenantId,
                    branchId.Value,
                    ct
                );
            query =
                assignedStaffIds.Count == 0
                    ? query.Where(s => s.HomeBranchId == branchId.Value)
                    : query.Where(s =>
                        s.HomeBranchId == branchId.Value || assignedStaffIds.Contains(s.Id)
                    );
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                (s.FullName != null && s.FullName.ToLower().Contains(term))
                || s.FirstName.ToLower().Contains(term)
                || s.LastName.ToLower().Contains(term)
                || (s.Email != null && s.Email.ToLower().Contains(term))
            );
        }

        var rows = await query
            .OrderBy(s => s.FirstName)
            .ThenBy(s => s.LastName)
            .ThenBy(s => s.FullName)
            .Take(boundedSize)
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.FirstName,
                s.LastName,
                s.Email,
                s.IsActive,
                s.IdentityUserId,
                s.HomeBranchId,
            })
            .ToListAsync(ct);

        var eligible = await GetEligibleUsersAsync(
            tenantId,
            rows.Where(row => row.IsActive && row.IdentityUserId.HasValue)
                .Select(row => (row.Id, row.IdentityUserId!.Value)),
            ct
        );
        return rows.Select(row => new PersonnelSummary(
                row.Id,
                tenantId,
                HrmsPersonnelLookupHelper.ResolveDisplayName(
                    row.FullName,
                    row.FirstName,
                    row.LastName
                ),
                row.Email,
                row.IsActive,
                PersonnelSource.Hrms,
                row.IsActive && row.IdentityUserId is Guid id && eligible.Contains((row.Id, id))
                    ? id
                    : null,
                ContactId: null,
                PrimaryBranchId: row.HomeBranchId
            ))
            .ToList();
    }

    public Task<IReadOnlyDictionary<Guid, IReadOnlySet<Guid>>> GetActiveBranchIdsByPersonnelAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> personnelIds,
        CancellationToken ct = default
    ) =>
        HrmsPersonnelLookupHelper.LoadActiveBranchIdsAsync(
            _staffRepository,
            _assignmentRepository,
            _idEncryption,
            tenantId,
            personnelIds,
            ct
        );

    private Task<IReadOnlySet<(Guid StaffId, Guid UserId)>> GetEligibleUsersAsync(
        Guid tenantId,
        IEnumerable<(Guid StaffId, Guid UserId)> links,
        CancellationToken ct
    ) =>
        StaffReader.RetainUniqueOperationalUsersAsync(
            _userReader,
            tenantId,
            _staffRepository
                .AsNoTracking()
                .Where(staff => staff.TenantId == tenantId && !staff.IsDeleted && staff.IsActive),
            links.ToHashSet(),
            ct
        );
}
