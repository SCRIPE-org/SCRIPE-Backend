using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Dsr;

public class ConfirmErasureCommandHandler(
    IDataSubjectRequestRepository dsrRepo,
    IComplianceUnitOfWork uow
) : ICommandHandler<ConfirmErasureCommand>
{
    public async Task<Result> Handle(ConfirmErasureCommand request, CancellationToken ct)
    {
        var dsr = await dsrRepo.GetByIdAsync(request.DsrId, ct);
        if (dsr is null) return Result.Failure(Error.NotFound("DSR not found"));
        if (dsr.RequestType != DsrRequestType.Erasure)
            return Result.Failure(Error.Validation("Confirmation gate only applies to Erasure DSRs"));
        if (dsr.Status != DsrStatus.Approved)
            return Result.Failure(Error.Validation("DSR must be approved before confirming erasure"));

        dsr.ErasureConfirmed = true;
        dsrRepo.Update(dsr);
        await uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
