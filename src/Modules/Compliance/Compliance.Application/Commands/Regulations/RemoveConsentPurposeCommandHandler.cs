using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Executes the business operations for processing the <see cref="RemoveConsentPurpose"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RemoveConsentPurposeCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IConsentPurposeRepository repository
) : IRequestHandler<RemoveConsentPurposeCommand, Result>
{
    public async Task<Result> Handle(
        RemoveConsentPurposeCommand request,
        CancellationToken cancellationToken
    )
    {
        var purpose = await repository.GetByIdAsync(request.PurposeId, cancellationToken);

        if (purpose == null)
            return Error.NotFound("NotFound", "Consent purpose not found");

        repository.Delete(purpose);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
