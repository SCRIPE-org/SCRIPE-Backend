using Compliance.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateDataInventory"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateDataInventoryCommandHandler(IComplianceUnitOfWork unitOfWork, IDataInventoryRepository repository) : IRequestHandler<CreateDataInventoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDataInventoryCommand request, CancellationToken cancellationToken)
    {
        var item = new DataInventoryItem
        {
            TenantId = request.TenantId == Guid.Empty ? null : request.TenantId,
            ModuleName = request.ModuleName,
            EntityName = request.EntityName,
            FieldName = request.FieldName,
            DataCategory = request.Category,
            Description = request.Description,
            IsAnonymizedOnErasure = request.IsErasable,
            IsIncludedInExport = request.IsExportable,
            LegalBasis = request.LegalBasis
        };


        await repository.AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(item.Id);
    }
}
