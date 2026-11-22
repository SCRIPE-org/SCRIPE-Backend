using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

/// <summary>
/// Handler for updating an EditionCategory.
/// </summary>
public sealed class UpdateEditionCategoryCommandHandler
    : IRequestHandler<UpdateEditionCategoryCommand, Result>
{
    private readonly IEditionCategoryRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateEditionCategoryCommandHandler(
        IEditionCategoryRepository repository,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateEditionCategoryCommand request, CancellationToken ct)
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

        var slug = request.Name.Trim().ToLowerInvariant();

        if (await _repository.NameExistsAsync(slug, id, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition category"));
        }

        category.Name = slug;
        category.DisplayNameEn = request.DisplayNameEn.Trim();
        category.DisplayNameAr = request.DisplayNameAr?.Trim();
        category.Description = request.Description?.Trim();
        category.SortOrder = request.SortOrder;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
