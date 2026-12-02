using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateConsentPurpose"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateConsentPurposeCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IConsentPurposeRepository repository
) : IRequestHandler<UpdateConsentPurposeCommand, Result>
{
    public async Task<Result> Handle(
        UpdateConsentPurposeCommand request,
        CancellationToken cancellationToken
    )
    {
        var purpose = await repository.GetByIdAsync(request.PurposeId, cancellationToken);

        if (purpose == null)
            return Error.NotFound("NotFound", "Consent purpose not found");

        purpose.Key = request.Key;
        purpose.Name = request.Name;
        purpose.Description = request.Description;
        purpose.LegalBasis = request.LegalBasis;
        purpose.IsRequired = request.IsRequired;
        purpose.SortOrder = request.SortOrder;

        repository.Update(purpose);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
