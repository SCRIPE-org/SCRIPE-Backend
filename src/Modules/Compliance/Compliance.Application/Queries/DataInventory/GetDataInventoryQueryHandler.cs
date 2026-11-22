using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Compliance.Domain.Specifications;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.DataInventory;

/// <summary>
/// Executes read operations to resolve the <see cref="GetDataInventory"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetDataInventoryQueryHandler(
    IDataInventoryRepository inventoryRepo,
    IIdEncryptionService enc
) : IRequestHandler<GetDataInventoryQuery, Result<object>>
{
    public async Task<Result<object>> Handle(GetDataInventoryQuery request, CancellationToken ct)
    {
        // Use spec-based server-side filtering — no in-memory load
        var spec = new DataInventorySearchSpec(request.TenantId, request.Search);
        var (items, total) = await inventoryRepo.ListPagedAsync(
            spec,
            request.Page,
            request.PageSize,
            ct
        );

        var paged = items
            .Select(i => new DataInventoryItemResponse(
                enc.Encrypt(i.Id),
                i.ModuleName,
                i.EntityName,
                i.FieldName,
                i.Description,
                i.DataCategory,
                i.IsAnonymizedOnErasure,
                i.IsIncludedInExport,
                i.LegalBasis,
                i.TenantId == null
            ))
            .ToList();

        return Result.Success<object>(
            new
            {
                items = paged,
                totalCount = total,
                page = request.Page,
                pageSize = request.PageSize,
            }
        );
    }
}
