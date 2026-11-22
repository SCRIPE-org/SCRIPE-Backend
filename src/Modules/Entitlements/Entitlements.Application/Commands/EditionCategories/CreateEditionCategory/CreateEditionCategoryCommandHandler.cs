using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;

/// <summary>
/// Handler for creating an EditionCategory.
/// </summary>
public sealed class CreateEditionCategoryCommandHandler
    : IRequestHandler<CreateEditionCategoryCommand, Result<string>>
{
    private readonly IEditionCategoryRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateEditionCategoryCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateEditionCategoryCommand request,
        CancellationToken ct
    )
    {
        var slug = request.Name.Trim().ToLowerInvariant();

        if (await _repository.NameExistsAsync(slug, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("edition category"));
        }

        var category = new EditionCategory
        {
            Id = Guid.NewGuid(),
            Name = slug,
            DisplayNameEn = request.DisplayNameEn.Trim(),
            DisplayNameAr = request.DisplayNameAr?.Trim(),
            Description = request.Description?.Trim(),
            SortOrder = request.SortOrder,
            IsSystem = false,
            IsActive = true,
        };

        await _repository.AddAsync(category, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(category.Id);
    }
}
