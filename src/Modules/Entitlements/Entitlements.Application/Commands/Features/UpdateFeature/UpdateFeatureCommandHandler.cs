using Entitlements.Application.Commands.Features.UpdateFeature;
using Entitlements.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Features.UpdateFeature;

/// <summary>
/// Handler for UpdateFeatureCommand
/// </summary>
public sealed class UpdateFeatureCommandHandler : IRequestHandler<UpdateFeatureCommand, Result>
{
    private readonly IFeatureRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateFeatureCommandHandler(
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

    public async Task<Result> Handle(UpdateFeatureCommand request, CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("feature") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));
        }

        // Check name uniqueness (exclude current entity)
        if (await _repository.NameExistsAsync(request.Name, id, ct))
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

        entity.Name = request.Name;
        entity.DisplayNameEn = request.DisplayNameEn;
        entity.DisplayNameAr = request.DisplayNameAr;
        entity.ValueType = valueType;
        entity.DefaultValue = request.DefaultValue;
        entity.Module = request.Module;
        entity.Description = request.Description;
        entity.Category = request.Category;
        entity.SortOrder = request.SortOrder;
        entity.IsMarketingOnly = request.IsMarketingOnly;
        entity.IsVisibleInUI = request.IsVisibleInUI;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
