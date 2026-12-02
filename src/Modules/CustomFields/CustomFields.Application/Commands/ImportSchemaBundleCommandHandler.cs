using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.SchemaPortability;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Commands;

using GroupEntity = CustomFields.Domain.Entities.FieldGroup;

/// <summary>
/// Fail-closed quarantine for the legacy v1 JSON schema-import contract. While
/// <see cref="SchemaPortabilityContainment.IsTemporarilyDisabled"/> is true, every request returns
/// the stable scope-safety conflict before bundle validation or any collaborator access. The
/// unreachable legacy implementation remains temporarily in place only to support a deliberate v2
/// replacement and must not be described or treated as an enabled import path.
/// </summary>
public sealed class ImportSchemaBundleCommandHandler
    : IRequestHandler<ImportSchemaBundleCommand, Result<ImportSchemaBundleResult>>
{
    private readonly IFieldGroupRepository _groups;
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ImportSchemaBundleValidator _validator;
    private readonly ImportSchemaBundleFieldCreator _fieldCreator;

    public ImportSchemaBundleCommandHandler(
        IFieldGroupRepository groups,
        ICustomFieldRepository fields,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _groups = groups;
        _fields = fields;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;

        _validator = new ImportSchemaBundleValidator(fields, registry, currentUser, localizer);
        _fieldCreator = new ImportSchemaBundleFieldCreator(
            fields,
            fieldDefinitions,
            fieldVersions,
            fieldOptions,
            bundleBuilder,
            registry
        );
    }

    public async Task<Result<ImportSchemaBundleResult>> Handle(
        ImportSchemaBundleCommand request,
        CancellationToken ct
    )
    {
        if (SchemaPortabilityContainment.IsTemporarilyDisabled)
        {
            return SchemaPortabilityContainment.CreateError(_l);
        }

        var shapeError = _validator.ValidateShape(request.Bundle);
        if (shapeError is not null)
        {
            return shapeError;
        }

        var isPlatformAuthoringContext = !_currentUser.TenantId.HasValue;
        var bundle = request.Bundle;
        var outcomes = new List<ImportedGroupResult>(bundle.Groups.Count);

        var stagedFieldKeys = new HashSet<(string EntityTypeKey, string Key)>();

        foreach (var group in bundle.Groups)
        {
            var canonicalEntityTypeKey =
                _entityTypes.Get(group.EntityTypeKey)?.Key ?? group.EntityTypeKey;

            if (
                await _groups.StableKeyExistsAsync(
                    canonicalEntityTypeKey,
                    group.StableKey,
                    null,
                    ct
                )
            )
            {
                outcomes.Add(
                    new ImportedGroupResult(
                        group.EntityTypeKey,
                        group.StableKey,
                        ImportedGroupOutcome.Skipped,
                        _l["customFields.groups.stableKeyExists", new { key = group.StableKey }],
                        0
                    )
                );
                continue;
            }

            if (!_entityTypes.IsRegistered(group.EntityTypeKey))
            {
                outcomes.Add(
                    Fail(
                        group,
                        _l["customFields.unknownEntityType", new { key = group.EntityTypeKey }]
                    )
                );
                continue;
            }

            if (group.IsGlobal && (!isPlatformAuthoringContext || !_currentUser.IsSuperAdmin))
            {
                outcomes.Add(Fail(group, _l["customFields.groups.globalRequiresSuperAdmin"]));
                continue;
            }

            var groupTenantId = isPlatformAuthoringContext ? null : _currentUser.TenantId;

            var groupDefinitions = bundle
                .Definitions.Where(d =>
                    d.EntityTypeKey == group.EntityTypeKey && d.GroupStableKey == group.StableKey
                )
                .ToList();

            var (failReason, prepared) = await _validator.ValidateAndPrepareFieldsAsync(
                group,
                canonicalEntityTypeKey,
                groupTenantId,
                isPlatformAuthoringContext,
                groupDefinitions,
                stagedFieldKeys,
                ct
            );
            if (failReason is not null)
            {
                outcomes.Add(Fail(group, failReason));
                continue;
            }

            var groupEntity = new GroupEntity
            {
                Id = Guid.NewGuid(),
                TenantId = groupTenantId,
                EntityTypeKey = canonicalEntityTypeKey,
                StableKey = group.StableKey,
                LabelEn = group.LabelEn,
                LabelAr = group.LabelAr,
                SortOrder = group.SortOrder,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            await _groups.AddAsync(groupEntity, ct);

            foreach (var field in prepared)
            {
                await _fieldCreator.CreateFieldAsync(field, groupEntity.Id, ct);
                stagedFieldKeys.Add((field.CanonicalEntityTypeKey, field.Source.Key));
            }

            outcomes.Add(
                new ImportedGroupResult(
                    group.EntityTypeKey,
                    group.StableKey,
                    ImportedGroupOutcome.Created,
                    null,
                    prepared.Count
                )
            );
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains(
                    "UNIQUE",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "duplicate",
                    StringComparison.OrdinalIgnoreCase
                ) == true
                || dbEx.InnerException?.Message.Contains(
                    "unique constraint",
                    StringComparison.OrdinalIgnoreCase
                ) == true
            )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["customFields.import.saveConflict"]);
        }

        return Result<ImportSchemaBundleResult>.Success(new ImportSchemaBundleResult(outcomes));
    }

    private static ImportedGroupResult Fail(SchemaGroup group, string reason) =>
        new(group.EntityTypeKey, group.StableKey, ImportedGroupOutcome.Failed, reason, 0);
}
