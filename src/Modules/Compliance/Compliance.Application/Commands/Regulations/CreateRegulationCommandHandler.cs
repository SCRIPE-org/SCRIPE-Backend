using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateRegulation"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateRegulationCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IRegulationProfileRepository repository
) : IRequestHandler<CreateRegulationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        CreateRegulationCommand request,
        CancellationToken cancellationToken
    )
    {
        var regulation = new RegulationProfile
        {
            Code = request.Code,
            Name = request.Name,
            Jurisdiction = request.Jurisdiction,
            DsrDeadlineDays = request.DsrDeadlineDays,
            DefaultRetentionJson = request.DefaultRetentionJson,
            ReferenceUrl = request.ReferenceUrl,
            IsActive = request.IsActive,
        };

        await repository.AddAsync(regulation, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(regulation.Id);
    }
}
