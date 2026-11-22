using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Executes the business operations for processing the <see cref="AddConsentPurpose"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class AddConsentPurposeCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IConsentPurposeRepository repository,
    IRegulationProfileRepository regulationProfileRepository
) : IRequestHandler<AddConsentPurposeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        AddConsentPurposeCommand request,
        CancellationToken cancellationToken
    )
    {
        var regulationProfile = await regulationProfileRepository.GetByIdAsync(
            request.RegulationProfileId,
            cancellationToken
        );
        if (regulationProfile == null)
            return Error.NotFound("NotFound", "Regulation profile not found");

        var purpose = new ConsentPurpose
        {
            RegulationProfileId = request.RegulationProfileId,
            Key = request.Key,
            Name = request.Name,
            Description = request.Description,
            LegalBasis = request.LegalBasis,
            IsRequired = request.IsRequired,
            SortOrder = request.SortOrder,
            IsActive = true,
        };

        await repository.AddAsync(purpose, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(purpose.Id);
    }
}
