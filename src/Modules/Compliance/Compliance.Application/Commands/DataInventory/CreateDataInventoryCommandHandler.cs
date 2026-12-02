using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateDataInventory"/> command.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateDataInventoryCommandHandler(
    IComplianceUnitOfWork unitOfWork,
    IDataInventoryRepository repository,
    ICurrentUser currentUser
) : IRequestHandler<CreateDataInventoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        CreateDataInventoryCommand request,
        CancellationToken cancellationToken
    )
    {
        // Only a genuine platform-level caller (no ambient tenant) may mint a global reference
        // row (TenantId == null) -- mirrors UpdateDataInventoryCommandHandler's ownership guard.
        // compliance_data_inventory.manage is an ordinary (non-PlatformOnly) permission any
        // tenant admin can hold, so the handler must not take request.TenantId's word for who is
        // allowed to go global: trusting a Guid.Empty sentinel in the request would let any
        // future/alternate caller of this command mint a shared row visible to every tenant. The
        // caller's own ambient tenant always wins when present and overrides whatever the
        // request carried; only a true no-tenant caller can fall through to what was requested.
        var requestedTenantId = request.TenantId == Guid.Empty ? (Guid?)null : request.TenantId;
        var tenantId = currentUser.TenantId ?? requestedTenantId;

        var item = new DataInventoryItem
        {
            TenantId = tenantId,
            ModuleName = request.ModuleName,
            EntityName = request.EntityName,
            FieldName = request.FieldName,
            DataCategory = request.Category,
            Description = request.Description,
            IsAnonymizedOnErasure = request.IsErasable,
            IsIncludedInExport = request.IsExportable,
            LegalBasis = request.LegalBasis,
        };

        await repository.AddAsync(item, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(item.Id);
    }
}
