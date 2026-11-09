using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.EditionCategories.GetEditionCategoryById;

/// <summary>
/// Handler for getting an EditionCategory by ID.
/// </summary>
public sealed class GetEditionCategoryByIdQueryHandler
    : IRequestHandler<GetEditionCategoryByIdQuery, Result<EditionCategoryResponse>>
{
    private readonly IEditionCategoryRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetEditionCategoryByIdQueryHandler(
        IEditionCategoryRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<EditionCategoryResponse>> Handle(
        GetEditionCategoryByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition category") }]
            );
        }
        var id = decryptedId.Value;

        var category = await _repository.GetByIdAsync(id, ct);
        if (category == null || category.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition category"));
        }

        return _mapper.Map<EditionCategoryResponse>(category);
    }
}
