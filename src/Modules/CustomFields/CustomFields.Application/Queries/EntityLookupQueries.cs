using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CustomFields.Application.Queries;

/// <summary>One entity type a caller may reference in an entity lookup picker.</summary>
/// <param name="Key">The stable cross-module key to send back as <c>entityTypeKey</c>.</param>
/// <param name="OwningModule">Module owning the entity type.</param>
/// <param name="DisplayNameEn">English display label.</param>
/// <param name="DisplayNameAr">Arabic display label.</param>
public sealed record EntityLookupTypeResponse(
    string Key,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr
);

/// <summary>One selectable or resolved lookup record with an encrypted identifier.</summary>
/// <param name="Id">Encrypted record identifier.</param>
/// <param name="DisplayName">Primary display label.</param>
/// <param name="Secondary">Optional secondary disambiguator.</param>
/// <param name="IsActive">False when the record is dormant.</param>
public sealed record EntityLookupItemResponse(
    string Id,
    string DisplayName,
    string? Secondary,
    bool IsActive
);

/// <summary>Lists entity types currently backed and permitted for the caller's lookup picker.</summary>
public sealed record GetAvailableEntityLookupTypesQuery()
    : IQuery<Result<IReadOnlyList<EntityLookupTypeResponse>>>;

/// <summary>Searches one page of permitted lookup records for a registered entity type.</summary>
public sealed record SearchEntityLookupQuery(
    string EntityTypeKey,
    string? Search = null,
    int Page = 1,
    int PageSize = 20
) : IQuery<Result<PagedResult<EntityLookupItemResponse>>>;

/// <summary>Resolves one encrypted entity reference back to its display projection.</summary>
public sealed record ResolveEntityLookupQuery(string EntityTypeKey, string EncryptedId)
    : IQuery<Result<EntityLookupItemResponse>>;

/// <summary>Handles <see cref="GetAvailableEntityLookupTypesQuery"/>.</summary>
public sealed class GetAvailableEntityLookupTypesQueryHandler(IEntityLookupRegistry lookup)
    : IRequestHandler<
        GetAvailableEntityLookupTypesQuery,
        Result<IReadOnlyList<EntityLookupTypeResponse>>
    >
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<EntityLookupTypeResponse>>> Handle(
        GetAvailableEntityLookupTypesQuery request,
        CancellationToken ct
    )
    {
        IReadOnlyList<EntityLookupTypeResponse> types = lookup
            .GetAvailableTypes()
            .Select(t => new EntityLookupTypeResponse(
                t.Key,
                t.OwningModule,
                t.DisplayNameEn,
                t.DisplayNameAr
            ))
            .ToList();

        return Task.FromResult(Result.Success(types));
    }
}

/// <summary>Handles <see cref="SearchEntityLookupQuery"/>.</summary>
public sealed class SearchEntityLookupQueryHandler(
    IEntityLookupRegistry lookup,
    IIdEncryptionService idEncryption
) : IRequestHandler<SearchEntityLookupQuery, Result<PagedResult<EntityLookupItemResponse>>>
{
    /// <inheritdoc />
    public async Task<Result<PagedResult<EntityLookupItemResponse>>> Handle(
        SearchEntityLookupQuery request,
        CancellationToken ct
    )
    {
        var pageSize = Math.Min(request.PageSize, 100);
        var result = await lookup.SearchAsync(
            new EntityLookupRequest(request.EntityTypeKey, request.Search, request.Page, pageSize),
            ct
        );

        if (result.IsFailure)
            return Result.Failure<PagedResult<EntityLookupItemResponse>>(result.Error);

        return Result.Success(
            result.Value.Map(item => new EntityLookupItemResponse(
                idEncryption.Encrypt(item.Id),
                item.DisplayName,
                item.Secondary,
                item.IsActive
            ))
        );
    }
}

/// <summary>Handles <see cref="ResolveEntityLookupQuery"/>.</summary>
public sealed class ResolveEntityLookupQueryHandler(
    IEntityLookupRegistry lookup,
    IIdEncryptionService idEncryption
) : IRequestHandler<ResolveEntityLookupQuery, Result<EntityLookupItemResponse>>
{
    /// <inheritdoc />
    public async Task<Result<EntityLookupItemResponse>> Handle(
        ResolveEntityLookupQuery request,
        CancellationToken ct
    )
    {
        var entityId = idEncryption.TryDecrypt(request.EncryptedId);
        if (entityId is null || entityId == Guid.Empty)
        {
            return Result.Failure<EntityLookupItemResponse>(
                Error.Validation(ErrorCodes.InvalidId, "The record id is invalid.")
            );
        }

        var result = await lookup.ResolveAsync(request.EntityTypeKey, entityId.Value, ct);
        if (result.IsFailure)
            return Result.Failure<EntityLookupItemResponse>(result.Error);

        var item = result.Value;
        return Result.Success(
            new EntityLookupItemResponse(
                idEncryption.Encrypt(item.Id),
                item.DisplayName,
                item.Secondary,
                item.IsActive
            )
        );
    }
}
