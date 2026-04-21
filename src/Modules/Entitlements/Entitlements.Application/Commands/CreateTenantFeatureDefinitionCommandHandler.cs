using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// CREATE TENANT FEATURE DEFINITION
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
