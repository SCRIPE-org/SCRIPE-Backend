using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;

using Core.Application.Common;
namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Executes the business operations for processing the <see cref="ConfirmErasure"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ConfirmErasureCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow
) : IRequestHandler<ConfirmErasureCommand, Result>
{
    public async Task<Result> Handle(ConfirmErasureCommand request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetWithHistoryForUpdateAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.RequestType != DsrRequestType.Erasure)
            return Result.Failure(Error.Validation("Confirmation gate only applies to Erasure DSRs"));
        if (dsr.Status != DsrStatus.Approved)
            return Result.Failure(Error.Validation("DSR must be approved before confirming erasure"));

        dsr.ErasureConfirmed = true;
        // No dsrRepo.Update() needed — tracked entity, SaveChangesAsync detects changes
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
