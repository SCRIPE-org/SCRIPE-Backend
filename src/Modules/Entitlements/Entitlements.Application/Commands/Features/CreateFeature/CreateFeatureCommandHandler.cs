using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Features.CreateFeature;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entity = Entitlements.Domain.Entities.Feature;

namespace Entitlements.Application.Commands.Features.CreateFeature;

/// <summary>
/// Handler for CreateFeatureCommand
/// </summary>
public sealed class CreateFeatureCommandHandler
    : IRequestHandler<CreateFeatureCommand, Result<string>>
{
    private readonly IFeatureRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateFeatureCommandHandler(
        IFeatureRepository repository,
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

    public async Task<Result<string>> Handle(CreateFeatureCommand request, CancellationToken ct)
    {
        // Check name uniqueness
        if (await _repository.NameExistsAsync(request.Name, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("feature"));
        }

        // Parse ValueType
        if (!Enum.TryParse<FeatureValueType>(request.ValueType, true, out var valueType))
        {
            return Error.Validation(
                "InvalidValueType",
                "ValueType must be Boolean, Numeric, or String."
            );
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            DisplayNameEn = request.DisplayNameEn,
            DisplayNameAr = request.DisplayNameAr,
            ValueType = valueType,
            DefaultValue = request.DefaultValue,
            Module = request.Module,
            Description = request.Description,
            Category = request.Category,
            SortOrder = request.SortOrder,
            IsMarketingOnly = request.IsMarketingOnly,
            IsVisibleInUI = request.IsVisibleInUI,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
