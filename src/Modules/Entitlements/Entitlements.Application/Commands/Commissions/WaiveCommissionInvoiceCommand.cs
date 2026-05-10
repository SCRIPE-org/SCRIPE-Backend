using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Entitlements.Application.Commands;

public record WaiveCommissionInvoiceCommand(string InvoiceId, string Reason) : ICommand;

public class WaiveCommissionInvoiceCommandHandler : ICommandHandler<WaiveCommissionInvoiceCommand>
{
    private readonly ICommissionInvoiceRepository _repository;
    private readonly ICommissionLedgerRepository _ledgerRepo;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public WaiveCommissionInvoiceCommandHandler(
        ICommissionInvoiceRepository repository,
        ICommissionLedgerRepository ledgerRepo,
        IEntitlementsUnitOfWork unitOfWork)
    {
        _repository = repository;
        _ledgerRepo = ledgerRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(WaiveCommissionInvoiceCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.InvoiceId, out var parsedId))
            return Result.Failure(Error.Validation("Invoice.InvalidId", "Invalid invoice ID."));

        if (string.IsNullOrWhiteSpace(request.Reason))
            return Result.Failure(Error.Validation("Invoice.InvalidReason", "Reason is required to waive an invoice."));

        var invoice = await _repository.GetByIdAsync(parsedId, ct);
        if (invoice == null)
            return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));

        if (invoice.Status == CommissionInvoiceStatus.Paid)
            return Result.Failure(Error.Validation("Invoice.InvalidStatus", "Cannot waive a paid invoice."));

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
