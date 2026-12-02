using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteRegulation"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteRegulationCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IRegulationProfileRepository repository
) : IRequestHandler<DeleteRegulationCommand, Result>
{
    public async Task<Result> Handle(
        DeleteRegulationCommand request,
        CancellationToken cancellationToken
    )
    {
        var regulation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (regulation == null)
            return Error.NotFound("NotFound", "Regulation not found");

        repository.Delete(regulation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
