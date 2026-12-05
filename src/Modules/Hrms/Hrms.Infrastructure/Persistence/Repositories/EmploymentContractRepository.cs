using Core.Infrastructure.Persistence;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Infrastructure.Persistence.Repositories;

public class EmploymentContractRepository
    : Repository<EmploymentContract, Guid>,
        IEmploymentContractRepository
{
    public EmploymentContractRepository(HrmsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<EmploymentContract>> GetByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<EmploymentContract>()
            .AsNoTracking()
            .Where(c => c.StaffMemberId == staffMemberId)
            .OrderByDescending(c => c.IsActive)
            .ThenByDescending(c => c.StartDate)
            .ThenByDescending(c => c.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<EmploymentContract?> GetActiveContractByStaffMemberIdAsync(
        Guid staffMemberId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<EmploymentContract>()
            .FirstOrDefaultAsync(c => c.StaffMemberId == staffMemberId && c.IsActive, ct);
    }

    public async Task<IReadOnlyList<EmploymentContract>> GetExpiringContractsAsync(
        Guid? tenantId,
        int withinDays,
        CancellationToken ct = default
    )
    {
        var today = DateTime.UtcNow.Date;
        var threshold = today.AddDays(withinDays);

        return await Context
            .Set<EmploymentContract>()
            .AsNoTracking()
            .Where(c =>
                c.IsActive
                && c.EndDate.HasValue
                && c.EndDate.Value >= today
                && c.EndDate.Value <= threshold
            )
            .OrderBy(c => c.EndDate)
            .ToListAsync(ct);
    }

    public async Task<bool> ContractNumberExistsAsync(
        Guid? tenantId,
        string contractNumber,
        Guid? excludeContractId = null,
        CancellationToken ct = default
    )
    {
        var query = Context
            .Set<EmploymentContract>()
            .AsNoTracking()
            .Where(c => c.ContractNumber == contractNumber);

        if (excludeContractId.HasValue)
        {
            query = query.Where(c => c.Id != excludeContractId.Value);
        }

        return await query.AnyAsync(ct);
    }

    public async Task<string> GenerateNextContractNumberAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        var year = DateTime.UtcNow.Year;
        var prefix = $"CNT-{year}-";

        var latestNumber = await Context
            .Set<EmploymentContract>()
            .AsNoTracking()
            .Where(c => c.ContractNumber.StartsWith(prefix))
            .OrderByDescending(c => c.ContractNumber)
            .Select(c => c.ContractNumber)
            .FirstOrDefaultAsync(ct);

        var nextSequence = 1;
        if (!string.IsNullOrEmpty(latestNumber) && latestNumber.Length >= prefix.Length + 4)
        {
            var seqPart = latestNumber[prefix.Length..];
            if (int.TryParse(seqPart, out var currentSeq))
            {
                nextSequence = currentSeq + 1;
            }
        }

        return $"{prefix}{nextSequence:D4}";
    }
}
