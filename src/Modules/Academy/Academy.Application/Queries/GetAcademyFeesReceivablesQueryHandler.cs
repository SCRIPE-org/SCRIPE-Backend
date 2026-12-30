using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Application.Queries;

/// <summary>
/// Authoritative handler for Academy Fees and Receivables.
/// Preserves Finance as single financial source of truth: Academy consumes Finance read projections
/// when native Finance is available and reports non-commercial / external / unavailable states
/// transparently without ever inferring payment or computing rogue ledger totals.
/// </summary>
public sealed class GetAcademyFeesReceivablesQueryHandler
    : IRequestHandler<GetAcademyFeesReceivablesQuery, Result<AcademyFeesReceivablesResponse>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IFinanceContract? _financeContract;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetAcademyFeesReceivablesQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IFinanceContract? financeContract,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
        : this(
            enrollmentRepository,
            offeringRepository,
            programRepository,
            athleteRepository,
            currentUser,
            scopeResolver,
            assignmentScopeGuard,
            financeContract,
            capabilityResolver: null
        ) { }

    [ActivatorUtilitiesConstructor]
    public GetAcademyFeesReceivablesQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IFinanceContract? financeContract = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _athleteRepository = athleteRepository;
        _financeContract = financeContract;
        _capabilityResolver = capabilityResolver;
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

        if (!_currentUser.IsSystemProtectedUser && _scopeResolver == null)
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
            && !_currentUser.IsSystemProtectedUser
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
        if (_currentUser.IsSystemProtectedUser)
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
        var capabilities = await EnrollmentCommercialHelper.ResolveCapabilitiesAsync(
            tenantId,
            _capabilityResolver,
            hasCatalogPricingService: true,
            hasFinanceService: _financeContract is not null,
            ct
        );
        var canUseNativeFinance = capabilities.CanUseNativeFinance && _financeContract is not null;

        var blockedCapabilitiesList = new List<string>
        {
            "InstallmentSchedules: Pending Finance aggregate implementation (ADR-ACAD-A7-01)",
        };
        if (!canUseNativeFinance)
        {
            blockedCapabilitiesList.Add(
                "Finance.NativeBilling: Native Finance is unavailable or disabled for this tenant"
            );
        }
        var blockedCapabilities = blockedCapabilitiesList.ToArray();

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
            !_currentUser.IsSystemProtectedUser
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

        if (request.PayerContactId.HasValue && request.PayerContactId.Value != Guid.Empty)
        {
            enrollments = enrollments
                .Where(e => e.PayerContactId == request.PayerContactId.Value)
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

        // 5. Query Finance truth for invoiced / native-settlement references when Finance is available
        var financeReceivablesMap = new Dictionary<string, FinanceReceivableDetailsDto>(
            StringComparer.OrdinalIgnoreCase
        );
        if (canUseNativeFinance && _financeContract is not null)
        {
            var invoiceReferences = enrollments
                .Where(e =>
                    e.SettlementMode == CommercialSettlementMode.NativeFinance
                    || !string.IsNullOrWhiteSpace(e.FinanceInvoiceReference)
                )
                .SelectMany(e =>
                    new[]
                    {
                        e.FinanceInvoiceReference,
                        EnrollmentCommercialHelper.FormatSourceReference(e.Id),
                    }
                )
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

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
            if (canUseNativeFinance)
            {
                if (!string.IsNullOrWhiteSpace(enrollment.FinanceInvoiceReference))
                {
                    financeReceivablesMap.TryGetValue(
                        enrollment.FinanceInvoiceReference,
                        out financeDetails
                    );
                }

                financeDetails ??= financeReceivablesMap.GetValueOrDefault(
                    EnrollmentCommercialHelper.FormatSourceReference(enrollment.Id)
                );
                financeDetails ??= financeReceivablesMap.GetValueOrDefault(
                    $"enrollment_{enrollment.Id}"
                );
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
            else if (enrollment.SettlementMode == CommercialSettlementMode.FreeNonCommercial)
            {
                reconciledBillingStatus = "FreeNonCommercial";
                totalInvoiced = 0m;
                paidAmount = 0m;
                outstandingAmount = 0m;
                issuedAt = null;
                dueAt = null;
                isOverdue = false;
                daysOverdue = 0;
                financeInvoiceStatus = null;
            }
            else if (
                enrollment.SettlementMode == CommercialSettlementMode.ExternalSettlement
                && enrollment.ExternalSettlementStatus
                    == ExternalSettlementStatus.ExternallyConfirmed
                && !string.IsNullOrWhiteSpace(enrollment.ExternalSettlementReference)
            )
            {
                reconciledBillingStatus = "ExternallyConfirmed";
                totalInvoiced = 0m;
                paidAmount = 0m;
                outstandingAmount = 0m;
                issuedAt = enrollment.ExternalSettlementConfirmedAtUtc;
                dueAt = null;
                isOverdue = false;
                daysOverdue = 0;
                financeInvoiceStatus = "ExternallyConfirmed";
            }
            else if (enrollment.SettlementMode == CommercialSettlementMode.ExternalSettlement)
            {
                reconciledBillingStatus = "PendingExternalReference";
                totalInvoiced = 0m;
                paidAmount = 0m;
                outstandingAmount = enrollment.PriceAmount;
                issuedAt = null;
                dueAt = null;
                isOverdue = false;
                daysOverdue = 0;
                financeInvoiceStatus = "PendingExternalReference";
            }
            else if (enrollment.BillingStatus == BillingStatus.Waived)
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
            else if (!canUseNativeFinance)
            {
                reconciledBillingStatus = "FinanceUnavailable";
                totalInvoiced = !string.IsNullOrWhiteSpace(enrollment.FinanceInvoiceReference)
                    ? enrollment.PriceAmount
                    : 0m;
                paidAmount = 0m;
                outstandingAmount = enrollment.PriceAmount;
                issuedAt = enrollment.InvoicedAt?.UtcDateTime;
                dueAt = null;
                isOverdue = false;
                daysOverdue = 0;
                financeInvoiceStatus = "Unavailable";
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
                enrollment.PayerContactId,
                enrollment.Notes,
                allocations,
                ProgramNameAr: program?.NameAr,
                SettlementMode: enrollment.SettlementMode,
                ExternalSettlementStatus: enrollment.ExternalSettlementStatus,
                ExternalSettlementReference: enrollment.ExternalSettlementReference,
                ExternalSettlementConfirmedAtUtc: enrollment.ExternalSettlementConfirmedAtUtc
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

        // 8. Compute summaries grouped strictly by currency (never sum across different currencies
        // and never coerce missing legacy currency codes into a fabricated ISO currency).
        var summaries = filteredItems
            .GroupBy(i =>
                string.IsNullOrWhiteSpace(i.PriceCurrency)
                    ? "UNSPECIFIED"
                    : i.PriceCurrency.Trim().ToUpperInvariant()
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
