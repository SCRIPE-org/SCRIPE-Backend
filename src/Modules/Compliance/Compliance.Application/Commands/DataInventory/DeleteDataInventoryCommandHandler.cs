using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteDataInventory"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteDataInventoryCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IDataInventoryRepository repository,
    ICurrentUser currentUser
) : IRequestHandler<DeleteDataInventoryCommand, Result>
{
    public async Task<Result> Handle(
        DeleteDataInventoryCommand request,
        CancellationToken cancellationToken
    )
    {
        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item == null)
            return Error.NotFound("NotFound", "Data inventory item not found");

        // Same tenant-ownership guard as UpdateDataInventoryCommandHandler: a tenant-scoped
        // caller may only delete their OWN tenant's rows, never a shared/global (TenantId =
        // null) reference-data row or another tenant's row that the nullable-tenant query
        // filter would otherwise let them reach and soft-delete/hide with no ownership check.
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

        // Removing a tracked entity marks every column modified during soft deletion.
        // Persist only deletion metadata so concurrent inventory edits survive.
        item.IsDeleted = true;
        item.DeletedAt = DateTime.UtcNow;
        item.DeletedBy = currentUser.Id;
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
