using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

// ──────────────────────────────────────────────────────────────────
// CREATE TENANT FEATURE DEFINITION
// ──────────────────────────────────────────────────────────────────

public sealed class CreateTenantFeatureDefinitionCommandHandler
    : ICommandHandler<CreateTenantFeatureDefinitionCommand, string>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantFeatureDefinitionCommandHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer)
    {
        _repo = repo;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateTenantFeatureDefinitionCommand request, CancellationToken ct)
    {
        var tenantId = _enc.Decrypt(request.TenantId);

        if (await _repo.KeyExistsAsync(tenantId, request.Key, null, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Key" }]);

        if (!Enum.TryParse<FeatureValueType>(request.ValueType, true, out var valueType))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "ValueType" }]);

        var definition = new TenantFeatureDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = request.Key.Trim().ToLowerInvariant(),
            DisplayNameEn = request.DisplayNameEn?.Trim(),
            DisplayNameAr = request.DisplayNameAr?.Trim(),
            ValueType = valueType,
            DefaultValue = request.DefaultValue.Trim(),
            Category = request.Category?.Trim(),
            Description = request.Description?.Trim(),
            SortOrder = request.SortOrder,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _repo.AddAsync(definition, ct);
        await _uow.SaveChangesAsync(ct);

        return _enc.Encrypt(definition.Id);
    }
}

// ──────────────────────────────────────────────────────────────────
// UPDATE TENANT FEATURE DEFINITION
// ──────────────────────────────────────────────────────────────────

public sealed class UpdateTenantFeatureDefinitionCommandHandler
    : ICommandHandler<UpdateTenantFeatureDefinitionCommand>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public UpdateTenantFeatureDefinitionCommandHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer)
    {
        _repo = repo;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateTenantFeatureDefinitionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var definition = await _repo.GetByIdAsync(id, ct);
        if (definition == null || definition.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature definition"));

        if (await _repo.KeyExistsAsync(tenantId, request.Key, id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Key" }]);

        if (!Enum.TryParse<FeatureValueType>(request.ValueType, true, out var valueType))
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "ValueType" }]);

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

// ──────────────────────────────────────────────────────────────────
// DELETE TENANT FEATURE DEFINITION
// ──────────────────────────────────────────────────────────────────

public sealed class DeleteTenantFeatureDefinitionCommandHandler
    : ICommandHandler<DeleteTenantFeatureDefinitionCommand>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public DeleteTenantFeatureDefinitionCommandHandler(
        ITenantFeatureDefinitionRepository repo,
        IIdEncryptionService enc,
        IEntitlementsUnitOfWork uow,
        ILocalizer localizer)
    {
        _repo = repo;
        _enc = enc;
        _uow = uow;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteTenantFeatureDefinitionCommand request, CancellationToken ct)
    {
        var id = _enc.Decrypt(request.Id);
        var tenantId = _enc.Decrypt(request.TenantId);

        var definition = await _repo.GetByIdAsync(id, ct);
        if (definition == null || definition.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature definition"));

        // Block deletion if referenced by any plan
        if (await _repo.IsReferencedByPlansAsync(id, ct))
            return Error.Conflict(ErrorCodes.AlreadyExists,
                _l["entity.cannotDelete", new { entity = _l["entities.featureDefinition"] }]);

        _repo.Delete(definition);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
