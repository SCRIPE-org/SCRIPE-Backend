using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.TenantFeatureDefinitions.DeleteTenantFeatureDefinition;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteTenantFeatureDefinition"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteTenantFeatureDefinitionCommandHandler
    : IRequestHandler<DeleteTenantFeatureDefinitionCommand, Result>
{
    private readonly ITenantFeatureDefinitionRepository _repo;
    private readonly IIdEncryptionService _enc;
    private readonly IEntitlementsUnitOfWork _uow;
    private readonly ILocalizer _l;

    public DeleteTenantFeatureDefinitionCommandHandler(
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
        DeleteTenantFeatureDefinitionCommand request,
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

        // Block deletion if referenced by any plan
        if (await _repo.IsReferencedByPlansAsync(id, ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.cannotDelete", new { entity = _l["entities.featureDefinition"] }]
            );

        _repo.Delete(definition);
        await _uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
