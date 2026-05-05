using Compliance.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.Regulations;

public class RemoveConsentPurposeCommandHandler(IComplianceUnitOfWork unitOfWork, IConsentPurposeRepository repository) : ICommandHandler<RemoveConsentPurposeCommand>
{
    public async Task<Result> Handle(RemoveConsentPurposeCommand request, CancellationToken cancellationToken)
    {
        
        var purpose = await repository.GetByIdAsync(request.PurposeId, cancellationToken);

        if (purpose == null)
            return Error.NotFound("NotFound", "Consent purpose not found");

        repository.Delete(purpose);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
