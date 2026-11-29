using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.CreateTenantFeatureDefinition;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateTenantFeatureDefinition"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateTenantFeatureDefinitionCommandHandler
    : IRequestHandler<CreateTenantFeatureDefinitionCommand, Result<string>>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public CreateTenantFeatureDefinitionCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateTenantFeatureDefinitionCommand request,
        CancellationToken ct
    )
    {
        var decryptedTenantId = _enc.TryDecrypt(request.TenantId);
        if (decryptedTenantId is null || decryptedTenantId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        var tenantId = decryptedTenantId.Value;

        if (await _repo.KeyExistsAsync(tenantId, request.Key, null, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = "Key" }]
            );

        if (!Enum.TryParse<FeatureValueType>(request.ValueType, true, out var valueType))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = "ValueType" }]
            );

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
