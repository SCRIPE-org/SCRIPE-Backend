using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Services;

/// <summary>
/// Default <see cref="IStaffReader"/>: delegates to <see cref="IStaffMemberRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>staff.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>staffId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class StaffReader : IStaffReader
{
    private readonly IStaffMemberRepository _repository;

    public StaffReader(IStaffMemberRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<StaffSummary>> GetByIdAsync(
        Guid tenantId,
        Guid staffId,
        CancellationToken ct = default
    )
    {
        var staff = await _repository.GetByIdAsync(staffId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (staff is null || staff.TenantId != tenantId)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "The referenced staff member was not found."
            );
        }

        var fullName = $"{staff.FirstName} {staff.LastName}".Trim();
        return new StaffSummary(staff.Id, tenantId, fullName, staff.Email, staff.IsActive, staff.IdentityUserId);
    }

    public async Task<Guid?> GetActiveStaffIdForUserAsync(Guid tenantId, Guid identityUserId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || identityUserId == Guid.Empty)
            return null;

        var links = await _repository.AsNoTracking()
            .Where(staff => staff.TenantId == tenantId && staff.IdentityUserId == identityUserId
                && staff.IsActive && !staff.IsDeleted)
            .Select(staff => staff.Id)
            .Take(2)
            .ToListAsync(ct);
        return links.Count == 1 ? links[0] : null;
    }
}
