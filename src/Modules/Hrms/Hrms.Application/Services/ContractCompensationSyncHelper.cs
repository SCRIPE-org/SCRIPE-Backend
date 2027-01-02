using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Keeps effective-dated <see cref="CompensationRecord"/> rows synchronized with active
/// <see cref="EmploymentContract"/> base salaries and provides a zero-double-counting fallback
/// for payroll runs when legacy active contracts predate compensation record synchronization.
/// </summary>
public static class ContractCompensationSyncHelper
{
    public static async Task SyncFromActiveContractAsync(
        ICompensationRecordRepository? compensationRepository,
        EmploymentContract contract,
        string changeReason,
        CancellationToken ct
    )
    {
        if (
            compensationRepository is null
            || contract.Status != EmploymentContractStatus.Active
            || !contract.IsActive
            || contract.BaseSalary is null
            || contract.BaseSalary.Value <= 0m
        )
        {
            return;
        }

        var effectiveFrom = DateOnly.FromDateTime(contract.StartDate.Date);
        var effectiveTo = contract.EndDate.HasValue
            ? DateOnly.FromDateTime(contract.EndDate.Value.Date)
            : (DateOnly?)null;
        var currency = string.IsNullOrWhiteSpace(contract.Currency)
            ? "EGP"
            : contract.Currency.Trim().ToUpperInvariant();

        var existingRecords = await compensationRepository.GetByStaffMemberIdAsync(
            contract.StaffMemberId,
            ct
        );

        // Idempotent guard: already synced for this exact contract or exact effective date + rate
        if (
            existingRecords.Any(r =>
                !r.IsDeleted
                && (
                    r.SourceContractId == contract.Id
                    || (
                        r.EffectiveFrom == effectiveFrom
                        && r.BaseRate == contract.BaseSalary.Value
                        && r.WageBasis == WageBasis.Monthly
                    )
                )
            )
        )
        {
            return;
        }

        // Do not silently overwrite a manually registered record that starts on the same date
        // with a different rate — only close prior records that strictly precede this contract start.
        var hasSameDateManual = existingRecords.Any(r =>
            !r.IsDeleted && r.EffectiveFrom == effectiveFrom
        );
        if (hasSameDateManual)
        {
            return;
        }

        foreach (
            var prior in existingRecords.Where(r =>
                !r.IsDeleted
                && r.EffectiveFrom < effectiveFrom
                && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= effectiveFrom)
            )
        )
        {
            prior.EffectiveTo = effectiveFrom.AddDays(-1);
            compensationRepository.Update(prior);
        }

        var newRecord = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = contract.TenantId,
            StaffMemberId = contract.StaffMemberId,
            WageBasis = WageBasis.Monthly,
            BaseRate = contract.BaseSalary.Value,
            Currency = currency,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            SourceContractId = contract.Id,
            ChangeReason = changeReason,
        };

        await compensationRepository.AddAsync(newRecord, ct);
    }

    /// <summary>
    /// For employees who have NO <see cref="CompensationRecord"/> overlapping the payroll period,
    /// resolves non-double-counted base rate records from active/overlapping <see cref="EmploymentContract"/>s
    /// with <c>BaseSalary &gt; 0</c>.
    /// </summary>
    public static async Task<IReadOnlyList<CompensationRecord>> MergeContractFallbacksAsync(
        IEmploymentContractRepository? contractRepository,
        IReadOnlyCollection<StaffMember> eligibleStaff,
        IReadOnlyList<CompensationRecord> existingCompRecords,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken ct
    )
    {
        if (contractRepository is null || eligibleStaff.Count == 0)
        {
            return existingCompRecords;
        }

        var staffWithCompInPeriod = existingCompRecords
            .Where(r =>
                !r.IsDeleted
                && r.EffectiveFrom <= periodEnd
                && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= periodStart)
            )
            .Select(r => r.StaffMemberId)
            .ToHashSet();

        var missingStaff = eligibleStaff
            .Where(s => !staffWithCompInPeriod.Contains(s.Id))
            .ToList();

        if (missingStaff.Count == 0)
        {
            return existingCompRecords;
        }

        var merged = new List<CompensationRecord>(existingCompRecords);
        foreach (var staff in missingStaff)
        {
            var contracts = await contractRepository.GetByStaffMemberIdAsync(staff.Id, ct);
            var overlappingContracts = contracts
                .Where(c =>
                    !c.IsDeleted
                    && c.Status != EmploymentContractStatus.Draft
                    && c.BaseSalary is > 0m
                    && DateOnly.FromDateTime(c.StartDate.Date) <= periodEnd
                    && (
                        !c.EndDate.HasValue
                        || DateOnly.FromDateTime(c.EndDate.Value.Date) >= periodStart
                    )
                )
                .OrderByDescending(c => c.IsActive)
                .ThenByDescending(c => c.StartDate)
                .ToList();

            var chosen = overlappingContracts.FirstOrDefault();
            if (chosen is null)
            {
                continue;
            }

            merged.Add(
                new CompensationRecord
                {
                    Id = chosen.Id,
                    TenantId = staff.TenantId ?? chosen.TenantId,
                    StaffMemberId = staff.Id,
                    WageBasis = WageBasis.Monthly,
                    BaseRate = chosen.BaseSalary!.Value,
                    Currency = string.IsNullOrWhiteSpace(chosen.Currency)
                        ? "EGP"
                        : chosen.Currency.Trim().ToUpperInvariant(),
                    EffectiveFrom = DateOnly.FromDateTime(chosen.StartDate.Date),
                    EffectiveTo = chosen.EndDate.HasValue
                        ? DateOnly.FromDateTime(chosen.EndDate.Value.Date)
                        : null,
                    SourceContractId = chosen.Id,
                    ChangeReason = $"Resolved from Employment Contract {chosen.ContractNumber}",
                }
            );
        }

        return merged;
    }
}
