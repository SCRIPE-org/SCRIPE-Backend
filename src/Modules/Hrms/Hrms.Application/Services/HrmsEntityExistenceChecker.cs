using Core.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Answers existence checks for the 7 Hrms entity types registered in
/// <see cref="Core.Application.CoreEntityTypeCatalog"/>. Tenant scoping is handled by
/// each repository's underlying DbContext (automatic EF query filter on the entity's
/// own <c>TenantId</c> column, same as every other read in this module) -- the
/// explicit <c>tenantId</c> parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement.
/// </summary>
public sealed class HrmsEntityExistenceChecker(
    IStaffMemberRepository staffMembers,
    IEmploymentRecordRepository employmentRecords,
    IStaffAssignmentRepository staffAssignments,
    IStaffCompetencyRepository staffCompetencies,
    IQualificationRepository qualifications,
    ICertificationRepository certifications,
    IStaffAvailabilityRepository staffAvailabilities,
    ICandidateRepository? candidates = null
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "hrms.staff-member",
        "hrms.employment-record",
        "hrms.staff-assignment",
        "hrms.staff-competency",
        "hrms.qualification",
        "hrms.certification",
        "hrms.staff-availability",
        "hrms.candidate",
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "hrms.staff-member" => await staffMembers.GetByIdAsync(entityId, ct) is not null,
            "hrms.employment-record" => await employmentRecords.GetByIdAsync(entityId, ct)
                is not null,
            "hrms.staff-assignment" => await staffAssignments.GetByIdAsync(entityId, ct)
                is not null,
            "hrms.staff-competency" => await staffCompetencies.GetByIdAsync(entityId, ct)
                is not null,
            "hrms.qualification" => await qualifications.GetByIdAsync(entityId, ct) is not null,
            "hrms.certification" => await certifications.GetByIdAsync(entityId, ct) is not null,
            "hrms.staff-availability" => await staffAvailabilities.GetByIdAsync(entityId, ct)
                is not null,
            "hrms.candidate" => candidates is not null
                && await candidates.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "hrms.staff-member" => (await staffMembers.FindAsync(e => entityIds.Contains(e.Id), ct))
                .Select(e => e.Id)
                .ToList(),
            "hrms.employment-record" => (
                await employmentRecords.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.staff-assignment" => (
                await staffAssignments.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.staff-competency" => (
                await staffCompetencies.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.qualification" => (
                await qualifications.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.certification" => (
                await certifications.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.staff-availability" => (
                await staffAvailabilities.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "hrms.candidate" => candidates is not null
                ? (await candidates.FindAsync(e => entityIds.Contains(e.Id), ct))
                    .Select(e => e.Id)
                    .ToList()
                : [],
            _ => [],
        };

        return found.ToHashSet();
    }
}
