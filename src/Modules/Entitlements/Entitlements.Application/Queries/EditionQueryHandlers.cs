using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>Handler for GetEditionsQuery.</summary>
public sealed class GetEditionsQueryHandler
    : IQueryHandler<GetEditionsQuery, PagedResult<EditionListResponse>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionsQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<EditionListResponse>>> Handle(
        GetEditionsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _editionRepo.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IncludeRetired,
            ct
        );

        var mapped = items
            .Select(e => new EditionListResponse(
                _idEncryption.Encrypt(e.Id),
                e.Name,
                e.DisplayNameEn,
                e.DisplayNameAr,
                e.IsSystem,
                e.IsRetired,
                e.Features?.Count(ef => !ef.IsDeleted) ?? 0,
                e.CreatedAt
            ))
            .ToList();

        return new PagedResult<EditionListResponse>(
            mapped,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>Handler for GetEditionByIdQuery.</summary>
public sealed class GetEditionByIdQueryHandler : IQueryHandler<GetEditionByIdQuery, EditionResponse>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetEditionByIdQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<EditionResponse>> Handle(
        GetEditionByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );

        var edition = await _editionRepo.GetWithFeaturesAsync(id, ct);
        if (edition == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        var features = edition
            .Features.Where(ef => !ef.IsDeleted)
            .Select(ef => new EditionFeatureDto(
                _idEncryption.Encrypt(ef.FeatureId),
                ef.Feature.Name,
                ef.Value,
                ef.Feature.ValueType.ToString()
            ))
            .ToList();

        return new EditionResponse(
            _idEncryption.Encrypt(edition.Id),
            edition.Name,
            edition.DisplayNameEn,
            edition.DisplayNameAr,
            edition.Description,
            edition.IsSystem,
            edition.IsRetired,
            edition.CreatedByTenantId?.ToString(),
            features,
            edition.CreatedAt,
            edition.ModifiedAt
        );
    }
}
