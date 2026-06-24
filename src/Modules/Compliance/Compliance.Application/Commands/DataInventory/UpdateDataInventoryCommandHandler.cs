using Compliance.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateDataInventory"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateDataInventoryCommandHandler(IComplianceUnitOfWork unitOfWork, IDataInventoryRepository repository) : IRequestHandler<UpdateDataInventoryCommand, Result>
{
    public async Task<Result> Handle(UpdateDataInventoryCommand request, CancellationToken cancellationToken)
    {

        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item == null)
            return Error.NotFound("NotFound", "Data inventory item not found");

        item.ModuleName = request.ModuleName;
        item.EntityName = request.EntityName;
        item.FieldName = request.FieldName;
        item.DataCategory = request.Category;
        item.Description = request.Description;
        item.IsAnonymizedOnErasure = request.IsErasable;
        item.IsIncludedInExport = request.IsExportable;
        item.LegalBasis = request.LegalBasis;

        repository.Update(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
