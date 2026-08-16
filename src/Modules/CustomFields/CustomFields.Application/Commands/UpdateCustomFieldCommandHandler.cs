using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for <see cref="UpdateCustomFieldCommand"/>. Updates display/behaviour
/// metadata only — the entity-type key and machine key are immutable after
/// creation to keep already-stored values addressable.
/// </summary>
public sealed class UpdateCustomFieldCommandHandler : IRequestHandler<UpdateCustomFieldCommand, Result>
{
    private readonly ICustomFieldRepository _repository;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateCustomFieldCommandHandler(
        ICustomFieldRepository repository,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _repository = repository;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateCustomFieldCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customField") }]);
        }
        var id = decrypted.Value;

        // GetByIdAsync runs under the tenant global filter, so another tenant's PRIVATE
        // id resolves to null. But the filter also admits system-level (TenantId=null)
        // rows to every tenant, so a tenant-scoped admin could still resolve a shared
        // global definition by id.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Ownership guard: a tenant principal must only mutate its OWN tenant's rows —
        // never a shared global (TenantId=null) or another tenant's field. Treat as
        // NotFound to avoid leaking existence. System principals (no TenantId) may
        // manage global definitions.
        if (_currentUser.TenantId.HasValue && entity.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customField"));
        }

        // Select fields must keep their options; non-Select fields must not carry any.
        var hasOptions = !string.IsNullOrWhiteSpace(request.Options);
        if (entity.ValueType == CustomFieldValueType.Select && !hasOptions)
        {
            return Error.Validation(ErrorCodes.Required, _l["customFields.optionsRequired"]);
        }
        if (entity.ValueType != CustomFieldValueType.Select && hasOptions)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.optionsNotAllowed"]);
        }

        entity.LabelEn = request.LabelEn;
        entity.LabelAr = request.LabelAr;
        entity.PlaceholderEn = request.PlaceholderEn;
        entity.PlaceholderAr = request.PlaceholderAr;
        entity.IsRequired = request.IsRequired;
        entity.Options = entity.ValueType == CustomFieldValueType.Select ? request.Options : null;
        entity.SortOrder = request.SortOrder;
        entity.IsActive = request.IsActive;

        // Wave 1 Step 1.5 Part A (D25): mirror every edit above into the
        // FieldDefinition twin in the SAME SaveChangesAsync call. A field
        // that predates any backfill (no twin yet) is skipped silently --
        // same convention Step 1.4's delete-twin fix established.
        var twin = await _fieldDefinitions.GetByIdAsync(id, ct);
        if (twin is not null)
        {
            twin.LabelEn = entity.LabelEn;
            twin.LabelAr = entity.LabelAr;
            twin.IsRequired = entity.IsRequired;
            twin.SortOrder = entity.SortOrder;
            twin.IsActive = entity.IsActive; // D27: own column, never mapped onto Status
            _fieldDefinitions.Update(twin);

            var versions = await _fieldVersions.GetByDefinitionIdsAsync(new[] { twin.Id }, ct);
            var publishedVersion = versions
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();

            // No Published version on an already-existing twin shouldn't
            // happen (D7's backdated-Published convention stamps every
            // twin Published at creation) -- but if it ever does, mirror
            // only the definition-level fields above and skip the
            // version/options half rather than fail the whole request.
            if (publishedVersion is not null)
            {
                publishedVersion.PlaceholderEn = entity.PlaceholderEn;
                publishedVersion.PlaceholderAr = entity.PlaceholderAr;
                _fieldVersions.Update(publishedVersion);

                // D26: full replace, not an in-place diff -- FieldOption.Key
                // is positional with no stable identity to diff against.
                var existingOptions = await _fieldOptions.GetByVersionIdsAsync(new[] { publishedVersion.Id }, ct);
                if (existingOptions.Count > 0)
                {
                    _fieldOptions.DeleteRange(existingOptions);
                }
                if (entity.ValueType == CustomFieldValueType.Select)
                {
                    var newOptions = FieldDefinitionBundleBuilder.BuildOptions(
                        entity.Options, publishedVersion.Id, entity.TenantId);
                    await _fieldOptions.AddRangeAsync(newOptions, ct);
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
