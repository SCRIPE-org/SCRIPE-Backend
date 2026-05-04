using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;

namespace Compliance.Application.Queries.DataInventory;

public class GetDataInventoryQueryHandler(
    IDataInventoryRepository inventoryRepo,
    IIdEncryptionService enc
) : IQueryHandler<GetDataInventoryQuery, object>
{
    public async Task<Result<object>> Handle(
        GetDataInventoryQuery request, CancellationToken ct)
    {
        var all = await inventoryRepo.FindAsync(
            i => string.IsNullOrWhiteSpace(request.Search)
                || i.EntityName.Contains(request.Search)
                || i.FieldName.Contains(request.Search)
                || i.ModuleName.Contains(request.Search), ct);

        var total = all.Count;
        var paged = all
            .OrderBy(i => i.ModuleName)
            .ThenBy(i => i.EntityName)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new DataInventoryItemResponse(
                enc.Encrypt(i.Id), i.ModuleName, i.EntityName, i.FieldName,
                i.Description, i.DataCategory, i.IsAnonymizedOnErasure,
                i.IsIncludedInExport, i.LegalBasis
            )).ToList();

        return Result.Success<object>(new
        {
            items = paged,
            totalCount = total,
            page = request.Page,
            pageSize = request.PageSize
        });
    }
}
