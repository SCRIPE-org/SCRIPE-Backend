using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Commissions.WaiveCommissionInvoice;

/// <summary>
/// Executes the business operations for processing the <see cref="WaiveCommissionInvoice"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class WaiveCommissionInvoiceCommandHandler
    : IRequestHandler<WaiveCommissionInvoiceCommand, Result>
{
    private readonly ICommissionInvoiceRepository _repository;
    private readonly ICommissionLedgerRepository _ledgerRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public WaiveCommissionInvoiceCommandHandler(
        ICommissionInvoiceRepository repository,
        ICommissionLedgerRepository ledgerRepo,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _ledgerRepo = ledgerRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(WaiveCommissionInvoiceCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.InvoiceId);
        if (decryptedId is null)
            return Result.Failure(Error.Validation("Invoice.InvalidId", "Invalid invoice ID."));
        var parsedId = decryptedId.Value;

        if (string.IsNullOrWhiteSpace(request.Reason))
            return Result.Failure(
                Error.Validation("Invoice.InvalidReason", "Reason is required to waive an invoice.")
            );

        var invoice = await _repository.GetByIdAsync(parsedId, ct);
        if (invoice == null)
            return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));

        if (invoice.Status == CommissionInvoiceStatus.Paid)
            return Result.Failure(
                Error.Validation("Invoice.InvalidStatus", "Cannot waive a paid invoice.")
            );

        invoice.Status = CommissionInvoiceStatus.Waived;
        invoice.Notes = $"Waived: {request.Reason}";

        _repository.Update(invoice);

        var entries = await _ledgerRepo.GetByInvoiceAsync(parsedId, ct);

        // We can just use the repository's batch method
        await _ledgerRepo.MarkAsWaivedAsync(entries.Select(x => x.Id), request.Reason, ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
