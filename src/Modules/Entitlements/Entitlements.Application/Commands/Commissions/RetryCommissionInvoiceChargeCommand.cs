using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Entitlements.Application.Commands;

public record RetryCommissionInvoiceChargeCommand(string InvoiceId) : ICommand;

public class RetryCommissionInvoiceChargeCommandHandler : ICommandHandler<RetryCommissionInvoiceChargeCommand>
{
    private readonly ICommissionInvoiceRepository _repository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public RetryCommissionInvoiceChargeCommandHandler(ICommissionInvoiceRepository repository, IEntitlementsUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(RetryCommissionInvoiceChargeCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.InvoiceId, out var parsedId))
            return Result.Failure(Error.Validation("Invoice.InvalidId", "Invalid invoice ID."));

        var invoice = await _repository.GetByIdAsync(parsedId, ct);
        if (invoice == null)
            return Result.Failure(Error.NotFound("Invoice.NotFound", "Invoice not found."));

        if (invoice.Status is CommissionInvoiceStatus.Paid or CommissionInvoiceStatus.Waived)
            return Result.Failure(Error.Validation("Invoice.InvalidStatus", "Only pending or overdue invoices can be retried."));

        invoice.Status = CommissionInvoiceStatus.Pending;
        invoice.NextRetryAt = DateTime.UtcNow;
        invoice.AutoChargeAttempts = 0; // Reset attempts to allow background job to process

        _repository.Update(invoice);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
