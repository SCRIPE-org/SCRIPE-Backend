using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for DeleteCustomFieldCommand.
///
/// GATED DELETION, AS A DATA-INTEGRITY REFUSAL (Wave 6 row 6.3)
/// ------------------------------------------------------------
/// A delete that would destroy stored values is refused unless the caller passes <c>Force</c>. The
/// delete itself is soft, which is exactly why the guard is needed: the retention job purges the
/// values by database cascade once the window passes, so an accidental delete is a data-loss event
/// that shows no symptom at the moment it happens and cannot be undone by the time it does.
///
/// It is NOT an authorization gate. Anyone who may delete the field may force it. The distinction
/// matters because "gated" invites the other reading, and an authorization framing would ship a
/// guard nothing here can prove -- no integration test in any module exercises the ASP.NET
/// authorization pipeline.
///
/// The counts quoted in the refusal come from the same <see cref="IFieldUsageProbe"/> the usage
/// endpoint reports, so the number an admin was shown before confirming is the number the server
/// refused on.
/// </summary>
public sealed class DeleteCustomFieldCommandHandler
    : IRequestHandler<DeleteCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IFieldUsageProbe _usage;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    public DeleteCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IFieldUsageProbe usage,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _usage = usage;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    public async Task<Result> Handle(DeleteCustomFieldCommand request, CancellationToken ct)
    {
        // Defence in depth, and FIRST -- before the id is decrypted and before any read.
        //
        // The controller carries [PermissionRequired("custom-fields.delete")], but every value read and
        // write handler in this module re-checks server-side and definition CRUD did not. That
        // asymmetry was surfaced by the P-7 authorization harness: any caller reaching this handler by
        // another route -- the mediator directly, a background job, a controller added later -- was
        // guarded by nothing but the tenant check, and "it is guarded elsewhere" is exactly the
        // assumption that produced the media-authorization gap this programme spent a package fixing.
        //
        // Ordered before the entity load deliberately. A caller without the permission must not cause a
        // database read, and must not be able to tell "you may not do this" from "no such field" by
        // which error comes back -- placing it after the load returns NotFound for a row that exists.
        if (!_currentUser.HasPermission("custom-fields.delete"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.forbiddenDelete"]);
        }

        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Ownership guard: the global tenant filter admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin can resolve a shared/global
        // definition by id. A tenant principal must only mutate its OWN tenant's rows —
        // never a shared global or another tenant's field. Treat as NotFound to avoid
        // leaking existence.
        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        if (!request.Force)
        {
            // Cross-tenant for a platform-owned definition, and only reachable by a Super Admin: the
            // ownership guard directly above refuses any tenant principal on a field it does not own,
            // so a platform field can only get here with TenantId == null on the caller. That matters
            // because a platform field's VALUES belong to tenants -- a caller-scoped count would
            // return roughly zero while thousands of rows exist, and the gate would wave through the
            // most destructive delete the product offers.
            using var rlsScope =
                entity.TenantId is null
                && !_currentUser.TenantId.HasValue
                && (
                    _currentUser.IsSystemProtectedAdmin
                    || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
                )
                    ? _rlsElevation?.Begin(
                        RlsElevationReason.PlatformCrossTenant,
                        "CustomFields.DeleteCustomField.UsageProbe"
                    )
                    : null;

            var snapshot = entity.TenantId is null
                ? await _usage.ProbePlatformWideAsync(entity, ct)
                : await _usage.ProbeCallerScopedAsync(entity, ct);

            if (snapshot.HasValues)
            {
                return Error.Conflict(
                    ErrorCodes.HasDependentChildren,
                    _l[
                        "customFields.usage.deleteWouldDestroyValues",
                        new
                        {
                            key = entity.Key,
                            values = snapshot.TotalValueCount + snapshot.LegacyValueCount,
                            entityTypes = snapshot.ByEntityType.Count,
                        }
                    ]
                );
            }
        }

        _repository.Delete(entity);

        // Wave 1 Step 1.4 (D20): soft-delete the FieldDefinition twin in the SAME
        // SaveChangesAsync call. A field created before Step 1.2's backfill (or before
        // Step 1.3's dual-write shipped) may have no twin yet -- skip silently, nothing
        // to propagate. Reused Id -- FieldDefinition.Id equals CustomField.Id (Step
        // 1.2's D2) -- so this is a direct lookup, no join. The module's soft-delete
        // cleanup job auto-discovers FieldDefinition via reflection already; marking it
        // deleted here is the only change needed for the existing cascade
        // (FieldVersion -> EntityFieldValue, both ON DELETE CASCADE) to purge the whole
        // twin automatically once the retention window passes.
        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is not null && !twin.IsDeleted)
        {
            _fieldDefinitions.SoftDeleteWithConcurrencyToken(twin);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
