using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;

/// <summary>
/// Handler for soft-deleting an EditionCategory.
/// </summary>
public sealed class DeleteEditionCategoryCommandHandler
    : IRequestHandler<DeleteEditionCategoryCommand, Result>
{
    private readonly IEditionCategoryRepository _repository;
    private readonly IEditionRepository _editionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteEditionCategoryCommandHandler(
        IEditionCategoryRepository repository,
        IEditionRepository editionRepository,
        IIdEncryptionService idEncryption,
        IEntitlementsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _editionRepository = editionRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteEditionCategoryCommand request, CancellationToken ct)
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

        if (category.IsSystem)
        {
            return Error.Validation(
                "SystemCategoryCannotBeDeleted",
                "System-seeded edition categories cannot be deleted."
            );
        }

        var hasEditions = await _editionRepository
            .AsNoTracking()
            .AnyAsync(e => e.EditionCategoryId == id && !e.IsDeleted, ct);
        if (hasEditions)
        {
            return Error.Validation(
                "CategoryInUse",
                "Cannot delete an edition category that is in use by active editions."
            );
        }

        _repository.Delete(category);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
