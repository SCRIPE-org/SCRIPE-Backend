using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.UpdateTenantFeatureDefinition;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateTenantFeatureDefinition"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateTenantFeatureDefinitionCommandHandler
    : IRequestHandler<UpdateTenantFeatureDefinitionCommand, Result>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public UpdateTenantFeatureDefinitionCommandHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(
        UpdateTenantFeatureDefinitionCommand request,
        CancellationToken ct
    )
    {
        var decryptedId = _enc.TryDecrypt(request.Id);
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (
            decryptedId is null
            || decryptedId == Guid.Empty
            || decryptedTenantId is null
            || decryptedTenantId == Guid.Empty
        )
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("feature definition") }]
            );
        var id = decryptedId.Value;
        var tenantId = decryptedTenantId.Value;

        var definition = await _repo.GetByIdAsync(id, ct);
        if (definition == null || definition.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature definition"));

        if (await _repo.KeyExistsAsync(tenantId, request.Key, id, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Key" }]
            );

        if (!Enum.TryParse<FeatureValueType>(request.ValueType, true, out var valueType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "ValueType" }]
            );

        definition.Key = request.Key.Trim().ToLowerInvariant();
        definition.DisplayNameEn = request.DisplayNameEn?.Trim();
        definition.DisplayNameAr = request.DisplayNameAr?.Trim();
        definition.ValueType = valueType;
        definition.DefaultValue = request.DefaultValue.Trim();
        definition.Category = request.Category?.Trim();
        definition.Description = request.Description?.Trim();
        definition.SortOrder = request.SortOrder;
        definition.IsActive = request.IsActive;
        definition.ModifiedAt = DateTime.UtcNow;

        _repo.Update(definition);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
