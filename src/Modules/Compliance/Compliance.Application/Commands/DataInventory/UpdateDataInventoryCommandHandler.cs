using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateDataInventory"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateDataInventoryCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IDataInventoryRepository repository,
    ICurrentUser currentUser
) : IRequestHandler<UpdateDataInventoryCommand, Result>
{
    public async Task<Result> Handle(
        UpdateDataInventoryCommand request,
        CancellationToken cancellationToken
    )
    {
        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item == null)
            return Error.NotFound("NotFound", "Data inventory item not found");

        // A tenant-scoped caller may only edit their OWN tenant's rows -- never a shared/global
        // (TenantId = null) reference-data row, which the nullable-tenant query filter would
        // otherwise let any tenant silently overwrite. Platform/system-level callers (no
        // ambient tenant) retain unrestricted access, matching this system's convention
        // elsewhere (e.g. IDataScopeService returning null for "all tenants").
        if (currentUser.TenantId.HasValue)
        {
            if (item.TenantId != currentUser.TenantId)
            {
                return Error.Forbidden(
                    "Forbidden",
                    "Data inventory item does not belong to your tenant"
                );
            }
        }
        else if (!currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                "Forbidden",
                "Data inventory item does not belong to your tenant"
            );
        }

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
