using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Behaviors;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;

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

        var fields = RestrictedFieldsResolver.Resolve(currentUser, request.RestrictableResource);
        // Compare actual flag changes, including true to false, before mutating any field.
        if (
            FieldRestrictionWriteValidator.HasRestrictedWriteViolation(request, fields)
            || (
                request.IsErasable.HasValue
                && fields.Contains(nameof(request.IsErasable))
                && item.IsAnonymizedOnErasure != request.IsErasable
            )
            || (
                request.IsExportable.HasValue
                && fields.Contains(nameof(request.IsExportable))
                && item.IsIncludedInExport != request.IsExportable
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.FieldRestricted,
                "Write access denied for restricted fields on compliance_data_inventory."
            );
        }

        // GetByIdAsync returns a tracked row. DbSet.Update would also write stale
        // protected values if another editor changed them after this read.
        if (!fields.Contains(nameof(request.ModuleName)))
            item.ModuleName = request.ModuleName;
        if (!fields.Contains(nameof(request.EntityName)))
            item.EntityName = request.EntityName;
        if (!fields.Contains(nameof(request.FieldName)))
            item.FieldName = request.FieldName;
        if (!fields.Contains(nameof(request.Category)))
            item.DataCategory = request.Category;
        if (!request.DescriptionOmitted && !fields.Contains(nameof(request.Description)))
            item.Description = request.Description;
        if (request.IsErasable is bool erase && !fields.Contains(nameof(request.IsErasable)))
            item.IsAnonymizedOnErasure = erase;
        if (request.IsExportable is bool export && !fields.Contains(nameof(request.IsExportable)))
            item.IsIncludedInExport = export;
        if (!fields.Contains(nameof(request.LegalBasis)))
            item.LegalBasis = request.LegalBasis;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
