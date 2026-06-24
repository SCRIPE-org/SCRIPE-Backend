using Compliance.Application.Abstractions;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;

using Core.Application.Common;
namespace Compliance.Application.Commands.Regulations;

/// <summary>
/// Handles the execution of the <see cref="UpdateRegulation"/> command.
/// </summary>
public sealed class UpdateRegulationCommandHandler(IComplianceUnitOfWork uow, IRegulationProfileRepository repository) : IRequestHandler<UpdateRegulationCommand, Result>
{
    public async Task<Result> Handle(UpdateRegulationCommand request, CancellationToken cancellationToken)
    {
        var regulation = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (regulation == null)
            return Result.Failure(Error.NotFound("Regulation not found"));

        regulation.Code = request.Code;
        regulation.Name = request.Name;
        regulation.Jurisdiction = request.Jurisdiction;
        regulation.DsrDeadlineDays = request.DsrDeadlineDays;
        regulation.DefaultRetentionJson = request.DefaultRetentionJson;
        regulation.ReferenceUrl = request.ReferenceUrl;
        regulation.IsActive = request.IsActive;

        repository.Update(regulation);
        await uow.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
