using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

/// <summary>
/// Creates a Finance-owned receivable. Enforces canonical entity-type provenance, multi-coordinate
/// operational scope across invoice header and lines, and idempotent replay safety.
/// </summary>
public sealed partial class IssueCustomerInvoiceCommandHandler
    : IRequestHandler<IssueCustomerInvoiceCommand, Result<string>>
{
    private const string Permission = "finance.receivables.create";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IPartyReader _parties;
    private readonly IPriceSnapshotFinanceReader _priceSnapshots;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<IssueCustomerInvoiceCommandHandler> _logger;
    private readonly IEntityTypeRegistry? _entityTypes;
    private readonly IBranchReader? _branches;
    private readonly ISiteReader? _sites;
    private readonly IDepartmentReader? _departments;

    [ActivatorUtilitiesConstructor]
    public IssueCustomerInvoiceCommandHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        IPriceSnapshotFinanceReader priceSnapshots,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<IssueCustomerInvoiceCommandHandler> logger,
        IEntityTypeRegistry? entityTypes = null,
        IBranchReader? branches = null,
        ISiteReader? sites = null,
        IDepartmentReader? departments = null
    )
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
        _priceSnapshots = priceSnapshots;
        _scope = scope;
        _l = localizer;
        _logger = logger;
        _entityTypes = entityTypes;
        _branches = branches;
        _sites = sites;
        _departments = departments;
    }

    public IssueCustomerInvoiceCommandHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        IPriceSnapshotFinanceReader priceSnapshots,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<IssueCustomerInvoiceCommandHandler> logger
    )
        : this(
            invoices,
            lines,
            unitOfWork,
            currentUser,
            ids,
            parties,
            priceSnapshots,
            scope,
            localizer,
            logger,
            null,
            null,
            null,
            null
        ) { }

    public async Task<Result<string>> Handle(
        IssueCustomerInvoiceCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var customer = await FinanceHandlerSupport.ResolvePartyAsync(
            tenant.Value,
            request.CustomerPartyId,
            _ids,
            _parties,
            _l,
            ct
        );
        if (!customer.IsSuccess)
            return customer.Error;

        var payer = await FinanceHandlerSupport.ResolvePartyAsync(
            tenant.Value,
            request.PayerPartyId,
            _ids,
            _parties,
            _l,
            ct
        );
        if (!payer.IsSuccess)
            return payer.Error;

        var references = FinanceHandlerSupport.ResolveReferences(
            request.ReservationId,
            request.PriceSnapshotId,
            request.SchedulableResourceId,
            request.FacilityResourceProfileId,
            _ids,
            _l
        );
        if (!references.IsSuccess)
            return references.Error;

        if (
            references.Value.SchedulableResourceId.HasValue
            && !references.Value.FacilityResourceProfileId.HasValue
        )
            return Error.Validation(ErrorCodes.Required, _l["finance.resourceProfileRequired"]);

        var headerScopeMeta = await FinanceHandlerSupport.ResolveScopeMetadataAsync(
            tenant.Value,
            request.ScopeLevel,
            request.BranchId,
            request.SiteId,
            request.DepartmentId,
            references.Value.FacilityResourceProfileId,
            request.SourceEntityTypeKey,
            request.SourceEntityId,
            _ids,
            _entityTypes,
            _branches,
            _sites,
            _departments,
            _l,
            ct
        );
        if (!headerScopeMeta.IsSuccess)
            return headerScopeMeta.Error;

        var hasHeaderCoordinates =
            headerScopeMeta.Value.BranchId.HasValue
            || headerScopeMeta.Value.SiteId.HasValue
            || headerScopeMeta.Value.DepartmentId.HasValue
            || references.Value.FacilityResourceProfileId.HasValue
            || references.Value.SchedulableResourceId.HasValue;

        if (
            headerScopeMeta.Value.ScopeLevel != Core.Domain.Enums.OperationalScopeLevel.Consolidated
            || hasHeaderCoordinates
        )
        {
            var headerAccess = await _scope.EnsureCanAccessScopeAsync(
                tenant.Value,
                headerScopeMeta.Value.BranchId,
                headerScopeMeta.Value.SiteId,
                headerScopeMeta.Value.DepartmentId,
                references.Value.FacilityResourceProfileId,
                references.Value.SchedulableResourceId,
                ct
            );
            if (!headerAccess.IsSuccess)
                return headerAccess.Error;
        }

        var currency = FinanceHandlerSupport.NormalizeCurrency(request.CurrencyCode, _l);
        if (!currency.IsSuccess)
            return currency.Error;

        var calculatedLines = await CalculateAndAuthorizeLinesAsync(
            tenant.Value,
            request.Lines,
            headerScopeMeta.Value,
            references.Value,
            ct
        );
        if (!calculatedLines.IsSuccess)
            return calculatedLines.Error;

        if (
            FinanceHandlerSupport.Exceeds(request.Source, 100)
            || FinanceHandlerSupport.Exceeds(request.SourceReference, 200)
            || FinanceHandlerSupport.Exceeds(request.IdempotencyKey, 120)
        )
            return Error.Validation(ErrorCodes.Range, _l["finance.sourceReferenceInvalid"]);

        var totals = CalculateTotals(calculatedLines.Value);
        if (
            !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Subtotal)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Discount)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Tax)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Total)
        )
            return Error.Validation(ErrorCodes.Range, _l["finance.invoiceLineInvalid"]);

        if (references.Value.PriceSnapshotId.HasValue)
        {
            var snapshot = await _priceSnapshots.GetConfirmedAsync(
                tenant.Value,
                references.Value.PriceSnapshotId.Value,
                ct
            );
            if (
                !snapshot.IsSuccess
                || snapshot.Value.PayerPartyId != payer.Value
                || snapshot.Value.CurrencyCode != currency.Value
                || snapshot.Value.GrandTotal != totals.Total
                || (
                    references.Value.ReservationId.HasValue
                    && snapshot.Value.ReservationId != references.Value.ReservationId.Value
                )
                || (
                    references.Value.SchedulableResourceId.HasValue
                    && snapshot.Value.ResourceId != references.Value.SchedulableResourceId.Value
                )
            )
                return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.snapshotMismatch"]);
        }

        return await SaveInvoiceAsync(
            tenant.Value,
            customer.Value,
            payer.Value,
            currency.Value,
            totals,
            references.Value,
            headerScopeMeta.Value,
            calculatedLines.Value,
            request,
            ct
        );
    }
}
