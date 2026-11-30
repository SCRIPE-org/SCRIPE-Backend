using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

/// <summary>
/// Authoritative handler for Academy Fees and Receivables.
/// Preserves Finance as single financial source of truth: Academy consumes Finance read projections
/// and never infers payment from operational status or computes rogue ledger totals.
/// </summary>
public sealed class GetAcademyFeesReceivablesQueryHandler
    : IRequestHandler<GetAcademyFeesReceivablesQuery, Result<AcademyFeesReceivablesResponse>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IFinanceContract _financeContract;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetAcademyFeesReceivablesQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IFinanceContract financeContract,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _athleteRepository = athleteRepository;
        _financeContract = financeContract;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<AcademyFeesReceivablesResponse>> Handle(
        GetAcademyFeesReceivablesQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<AcademyFeesReceivablesResponse>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<AcademyFeesReceivablesResponse>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        // 1. Validate branch authorization if explicit branch requested
        if (
            request.BranchId.HasValue
            && request.BranchId.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedAdmin
        )
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<AcademyFeesReceivablesResponse>(
                    Error.Forbidden("Access to financial data in this branch is not authorized.")
                );
            }
        }

        // 2. Load offerings and filter to only branches authorized for this user
        var allOfferings = await _offeringRepository.FindAsync(
            o => o.TenantId == tenantId && !o.IsDeleted,
            ct
        );
        List<ProgramOffering> accessibleOfferings;
        if (_currentUser.IsSystemProtectedAdmin)
        {
            accessibleOfferings = allOfferings.ToList();
        }
        else
        {
            var candidateBranches = allOfferings.Select(o => o.BranchId).Distinct().ToList();
            var allowedBranches =
                candidateBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver!.GetAccessibleBranchIdsAsync(
                            tenantId,
                            candidateBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
            accessibleOfferings = allOfferings
                .Where(o => allowedBranches.Contains(o.BranchId))
                .ToList();
        }

        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.BranchId == request.BranchId.Value)
                .ToList();
        }

        if (request.ProgramId.HasValue && request.ProgramId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.ProgramId == request.ProgramId.Value)
                .ToList();
        }

        if (request.OfferingId.HasValue && request.OfferingId.Value != Guid.Empty)
        {
            accessibleOfferings = accessibleOfferings
                .Where(o => o.Id == request.OfferingId.Value)
                .ToList();
        }

        var asOfUtc = DateTime.UtcNow;
        var blockedCapabilities = new[]
        {
            "InstallmentSchedules: Pending Finance aggregate implementation (ADR-ACAD-A7-01)",
        };

        if (accessibleOfferings.Count == 0)
        {
            return Result<AcademyFeesReceivablesResponse>.Success(
                new AcademyFeesReceivablesResponse(
                    Array.Empty<AcademyFeeReceivableItemDto>(),
                    Array.Empty<AcademyFeesSummaryByCurrencyDto>(),
                    0,
                    page,
                    pageSize,
                    asOfUtc,
                    blockedCapabilities
                )
            );
        }

        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);

        // 3. Load enrollments for accessible offerings
        var enrollments = await _enrollmentRepository.FindAsync(
            e => e.TenantId == tenantId && !e.IsDeleted && offeringIds.Contains(e.OfferingId),
            ct
        );

        if (
            !_currentUser.IsSystemProtectedAdmin
            && _assignmentScopeGuard != null
            && _assignmentScopeGuard.IsAssignmentRestricted(
                "academy-enrollments.view",
                expansionPermission: null
            )
        )
        {
            var assignedAthleteIds = await _assignmentScopeGuard.GetAssignedAthleteIdsAsync(
                tenantId,
                ct
            );
            enrollments = enrollments.Where(e => assignedAthleteIds.Contains(e.AthleteId)).ToList();
        }

        if (request.PayerPartyId.HasValue && request.PayerPartyId.Value != Guid.Empty)
        {
            enrollments = enrollments
                .Where(e => e.PayerPartyId == request.PayerPartyId.Value)
                .ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.CurrencyCode))
        {
            var cur = request.CurrencyCode.Trim().ToUpperInvariant();
            enrollments = enrollments
                .Where(e => string.Equals(e.PriceCurrency, cur, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // 4. Resolve programs and athletes
        var programIds = accessibleOfferings.Select(o => o.ProgramId).Distinct().ToHashSet();
        var programs = (
            await _programRepository.FindAsync(
                p => p.TenantId == tenantId && !p.IsDeleted && programIds.Contains(p.Id),
                ct
            )
        ).ToDictionary(p => p.Id);

        var athleteIds = enrollments.Select(e => e.AthleteId).Distinct().ToHashSet();
        var athletes = (
            await _athleteRepository.FindAsync(
                a => a.TenantId == tenantId && !a.IsDeleted && athleteIds.Contains(a.Id),
                ct
            )
        ).ToDictionary(a => a.Id);

        // 5. Query Finance truth for invoiced references
        var invoiceReferences = enrollments
            .Where(e => !string.IsNullOrWhiteSpace(e.FinanceInvoiceReference))
            .Select(e => e.FinanceInvoiceReference!)
            .Distinct()
            .ToList();

        var financeReceivablesMap = new Dictionary<string, FinanceReceivableDetailsDto>(
            StringComparer.OrdinalIgnoreCase
        );
        if (invoiceReferences.Count > 0)
        {
            var financeResult = await _financeContract.GetReceivablesBySourceReferencesAsync(
                tenantId,
                invoiceReferences,
                ct
            );
            if (financeResult.IsSuccess && financeResult.Value != null)
            {
                foreach (var rec in financeResult.Value)
                {
                    if (!string.IsNullOrWhiteSpace(rec.InvoiceNumber))
                    {
                        financeReceivablesMap[rec.InvoiceNumber] = rec;
                    }
                    if (!string.IsNullOrWhiteSpace(rec.SourceReference))
                    {
                        financeReceivablesMap[rec.SourceReference] = rec;
                    }
                }
            }
        }

        // 6. Build Fee and Receivable items with canonical Finance reconciliation
        var allItems = new List<AcademyFeeReceivableItemDto>();

        foreach (var enrollment in enrollments)
        {
            offeringLookup.TryGetValue(enrollment.OfferingId, out var offering);
            if (offering == null)
                continue;

            programs.TryGetValue(offering.ProgramId, out var program);
            athletes.TryGetValue(enrollment.AthleteId, out var athlete);

            FinanceReceivableDetailsDto? financeDetails = null;
            if (!string.IsNullOrWhiteSpace(enrollment.FinanceInvoiceReference))
            {
                financeReceivablesMap.TryGetValue(
                    enrollment.FinanceInvoiceReference,
                    out financeDetails
                );
                if (financeDetails == null)
                {
                    var sourceKey = $"enrollment_{enrollment.Id}";
                    financeReceivablesMap.TryGetValue(sourceKey, out financeDetails);
                }
            }

            decimal totalInvoiced;
            decimal paidAmount;
            decimal outstandingAmount;
            DateTime? issuedAt;
            DateTime? dueAt;
            bool isOverdue;
            int daysOverdue;
            string reconciledBillingStatus;
            string? financeInvoiceStatus = financeDetails?.Status;
            IReadOnlyList<FinancePaymentAllocationSummaryDto> allocations =
                financeDetails?.Allocations ?? Array.Empty<FinancePaymentAllocationSummaryDto>();

            if (financeDetails != null)
            {
                totalInvoiced = financeDetails.TotalAmount;
                paidAmount = financeDetails.PaidAmount;
                outstandingAmount = financeDetails.OutstandingAmount;
                issuedAt = financeDetails.IssuedAtUtc;
                dueAt = financeDetails.DueAtUtc;
                isOverdue = financeDetails.IsOverdue;
                daysOverdue = financeDetails.DaysOverdue;

                reconciledBillingStatus = ReconcileBillingStatus(
                    enrollment.BillingStatus,
                    financeDetails
                );
            }
            else
            {
                if (enrollment.BillingStatus == BillingStatus.Waived)
                {
                    reconciledBillingStatus = "Waived";
                    totalInvoiced = 0m;
                    paidAmount = 0m;
                    outstandingAmount = 0m;
                    issuedAt = null;
                    dueAt = null;
                    isOverdue = false;
                    daysOverdue = 0;
                    financeInvoiceStatus = null;
                }
                else if (!string.IsNullOrWhiteSpace(enrollment.FinanceInvoiceReference))
                {
                    reconciledBillingStatus = "PendingFinanceSync";
                    totalInvoiced = 0m;
                    paidAmount = 0m;
                    outstandingAmount = enrollment.PriceAmount;
                    issuedAt = enrollment.InvoicedAt?.UtcDateTime;
                    dueAt = null;
                    isOverdue = false;
                    daysOverdue = 0;
                    financeInvoiceStatus = "Unsynchronized";
                }
                else
                {
                    reconciledBillingStatus = "Unbilled";
                    totalInvoiced = 0m;
                    paidAmount = 0m;
                    outstandingAmount = 0m;
                    issuedAt = null;
                    dueAt = null;
                    isOverdue = false;
                    daysOverdue = 0;
                    financeInvoiceStatus = null;
                }
            }

            var item = new AcademyFeeReceivableItemDto(
                enrollment.Id,
                enrollment.AthleteId,
                athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
                athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
                offering.Id,
                offering.NameEn,
                offering.NameAr,
                offering.ProgramId,
                program?.NameEn ?? "Unknown Program",
                offering.BranchId,
                enrollment.EnrollmentDate,
                enrollment.Status.ToString(),
                reconciledBillingStatus,
                enrollment.PriceAmount,
                enrollment.PriceCurrency,
                enrollment.FinanceInvoiceReference,
                financeInvoiceStatus,
                totalInvoiced,
                paidAmount,
                outstandingAmount,
                issuedAt,
                dueAt,
                isOverdue,
                daysOverdue,
                enrollment.PayerPartyId,
                enrollment.Notes,
                allocations,
                ProgramNameAr: program?.NameAr
            );

            allItems.Add(item);
        }

        // 7. Apply optional post-reconciliation filters
        var filteredItems = allItems;
        if (!string.IsNullOrWhiteSpace(request.BillingStatus))
        {
            var targetStatus = request.BillingStatus.Trim();
            filteredItems = filteredItems
                .Where(i =>
                    string.Equals(i.BillingStatus, targetStatus, StringComparison.OrdinalIgnoreCase)
                )
                .ToList();
        }

        if (request.OverdueOnly == true)
        {
            filteredItems = filteredItems.Where(i => i.IsOverdue).ToList();
        }

        // 8. Compute summaries grouped strictly by currency (never sum across different currencies)
        var summaries = filteredItems
            .GroupBy(i =>
                string.IsNullOrWhiteSpace(i.PriceCurrency)
                    ? "SAR"
                    : i.PriceCurrency.ToUpperInvariant()
            )
            .Select(g => new AcademyFeesSummaryByCurrencyDto(
                CurrencyCode: g.Key,
                TotalInvoiced: g.Sum(x => x.TotalInvoicedAmount),
                TotalPaid: g.Sum(x => x.PaidAmount),
                TotalOutstanding: g.Sum(x => x.OutstandingAmount),
                TotalOverdue: g.Where(x => x.IsOverdue).Sum(x => x.OutstandingAmount),
                InvoicedCount: g.Count(x => x.TotalInvoicedAmount > 0),
                PaidCount: g.Count(x =>
                    string.Equals(x.BillingStatus, "Paid", StringComparison.OrdinalIgnoreCase)
                ),
                OutstandingCount: g.Count(x => x.OutstandingAmount > 0),
                OverdueCount: g.Count(x => x.IsOverdue),
                WaivedCount: g.Count(x =>
                    string.Equals(x.BillingStatus, "Waived", StringComparison.OrdinalIgnoreCase)
                ),
                UnbilledCount: g.Count(x =>
                    string.Equals(x.BillingStatus, "Unbilled", StringComparison.OrdinalIgnoreCase)
                )
            ))
            .OrderBy(s => s.CurrencyCode)
            .ToList();

        // 9. Server-side pagination
        var totalCount = filteredItems.Count;
        var pagedItems = filteredItems.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return Result<AcademyFeesReceivablesResponse>.Success(
            new AcademyFeesReceivablesResponse(
                pagedItems,
                summaries,
                totalCount,
                page,
                pageSize,
                asOfUtc,
                blockedCapabilities
            )
        );
    }

    private static string ReconcileBillingStatus(
        BillingStatus enrollmentBillingStatus,
        FinanceReceivableDetailsDto financeDetails
    )
    {
        if (enrollmentBillingStatus == BillingStatus.Waived)
        {
            return "Waived";
        }

        var status = financeDetails.Status;
        if (
            string.Equals(status, "Voided", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Void", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "Voided";
        }

        if (
            string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "CreditBalance", StringComparison.OrdinalIgnoreCase)
            || (financeDetails.OutstandingAmount <= 0m && financeDetails.PaidAmount > 0m)
        )
        {
            return "Paid";
        }

        if (financeDetails.IsOverdue)
        {
            return "Overdue";
        }

        if (
            string.Equals(status, "PartiallyPaid", StringComparison.OrdinalIgnoreCase)
            || (financeDetails.PaidAmount > 0m && financeDetails.OutstandingAmount > 0m)
        )
        {
            return "PartiallyPaid";
        }

        if (string.Equals(status, "Draft", StringComparison.OrdinalIgnoreCase))
        {
            return "Unbilled";
        }

        if (
            string.Equals(status, "Issued", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Invoiced", StringComparison.OrdinalIgnoreCase)
        )
        {
            return "Invoiced";
        }

        return status;
    }
}
