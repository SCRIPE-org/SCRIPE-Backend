using Core.Application.Abstractions;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

/// <summary>
/// Legacy positional constructor overloads preserving backward-compatible test construction.
/// </summary>
public sealed partial class IssueCustomerInvoiceCommandHandler
{
    public IssueCustomerInvoiceCommandHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        IPriceSnapshotFinanceReader? priceSnapshots,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<IssueCustomerInvoiceCommandHandler> logger,
        IEntityTypeRegistry? entityTypes = null,
        IBranchReader? branches = null,
        ISiteReader? sites = null,
        IDepartmentReader? departments = null
    )
        : this(
            invoices,
            lines,
            unitOfWork,
            currentUser,
            ids,
            contacts,
            scope,
            localizer,
            logger,
            priceSnapshots,
            entityTypes,
            branches,
            sites,
            departments
        ) { }

    public IssueCustomerInvoiceCommandHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IContactReader contacts,
        IPriceSnapshotFinanceReader? priceSnapshots,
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
            contacts,
            scope,
            localizer,
            logger,
            priceSnapshots,
            null,
            null,
            null,
            null
        ) { }
}
