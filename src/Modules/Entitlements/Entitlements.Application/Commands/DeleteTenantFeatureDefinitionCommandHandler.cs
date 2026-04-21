using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;


// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// DELETE TENANT FEATURE DEFINITION
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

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
