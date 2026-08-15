using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for GetBulkEntityCustomFieldValuesQuery. Same three security gates
/// as the single-owner query (entity type registered, caller holds the owner
/// resource's view permission, each owner id exists in the caller's tenant),
/// gate 3 applied as ONE batched existence query via
/// IEntityExistenceRegistry.ExistsBatchAsync rather than N per-id round trips
/// (fanning out concurrently over one scoped DbContext previously threw
/// InvalidOperationException on any page with 2+ rows).
/// </summary>
public sealed class GetBulkEntityCustomFieldValuesQueryHandler
    : IRequestHandler<GetBulkEntityCustomFieldValuesQuery, Result<BulkEntityCustomFieldValuesResponse>>
{
    // Mirrors the pagination page-size cap used elsewhere in this codebase
    // (CustomFieldsController caps pageSize to 100) -- a table page is never
    // remotely this large; this exists to reject abuse, not real usage.
    private const int MaxOwnerIds = 100;

    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetBulkEntityCustomFieldValuesQueryHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _definitions = definitions;
        _values = values;
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<BulkEntityCustomFieldValuesResponse>> Handle(
        GetBulkEntityCustomFieldValuesQuery request,
        CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        if (request.OwnerIds.Count > MaxOwnerIds)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["customFields.values.tooManyOwnerIds", new { max = MaxOwnerIds }]);
        }

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);
        if (request.OwnerIds.Count == 0 || definitions.Count == 0)
        {
            // No columns to show, or nothing to show them for -- skip the
            // decrypt/existence/values round trip entirely.
            return new BulkEntityCustomFieldValuesResponse(
                definitions.Select(ToColumn).ToList(),
                new Dictionary<string, IReadOnlyDictionary<string, object?>>());
        }

        // Decrypt every requested id up front, remembering which raw string each
        // decrypted Guid came from so the response can be keyed by the caller's
        // own id strings. A malformed id is dropped silently here (not failed) --
        // same "one bad id doesn't sink the whole request" reasoning as gate 3.
        var idsByGuid = new Dictionary<Guid, string>();
        foreach (var raw in request.OwnerIds)
        {
            var decrypted = _idEncryption.TryDecrypt(raw);
            if (decrypted is { } guid && guid != Guid.Empty && !idsByGuid.ContainsKey(guid))
            {
                idsByGuid[guid] = raw;
            }
        }

        var tenantId = _currentUser.EffectiveTenantId;
        // Skip the registry dispatch entirely when every requested id was malformed
        // (idsByGuid empty) -- same "don't do a wasted round trip for nothing" reasoning
        // as the empty-OwnerIds/no-definitions short-circuit above, and preserves the old
        // Task.WhenAll-over-zero-items behavior (zero existence-check calls, not one call
        // with an empty id list).
        var existingIds = idsByGuid.Count == 0
            ? new HashSet<Guid>()
            : await _existence.ExistsBatchAsync(request.EntityTypeKey, idsByGuid.Keys.ToList(), tenantId, ct);
        var verifiedIds = idsByGuid.Keys.Where(existingIds.Contains).ToList();

        var valueRows = verifiedIds.Count == 0
            ? []
            : await _values.GetByOwnersAsync(request.EntityTypeKey, verifiedIds, ct);

        // Same TenantId-wins-over-global convention as the single-owner handler,
        // grouped per owner first, then per field within that owner's rows.
        var valuesByOwner = valueRows
            .GroupBy(v => v.OwnerEntityId)
            .ToDictionary(
                ownerGroup => ownerGroup.Key,
                ownerGroup => ownerGroup
                    .GroupBy(v => v.CustomFieldId)
                    .ToDictionary(fieldGroup => fieldGroup.Key, fieldGroup => fieldGroup
                        .OrderByDescending(v => v.TenantId.HasValue)
                        .First()));

        var response = new Dictionary<string, IReadOnlyDictionary<string, object?>>();
        foreach (var ownerId in verifiedIds)
        {
            var rawId = idsByGuid[ownerId];
            var valuesByFieldId = valuesByOwner.GetValueOrDefault(ownerId)
                ?? new Dictionary<Guid, CustomFieldValue>();

            var byKey = new Dictionary<string, object?>();
            foreach (var definition in definitions)
            {
                byKey[definition.Key] = ToScalar(definition, valuesByFieldId.GetValueOrDefault(definition.Id));
            }
            response[rawId] = byKey;
        }

        return new BulkEntityCustomFieldValuesResponse(definitions.Select(ToColumn).ToList(), response);
    }

    private CustomFieldColumnResponse ToColumn(CustomField definition) => new(
        _idEncryption.Encrypt(definition.Id),
        definition.Key,
        definition.LabelEn,
        definition.LabelAr,
        definition.ValueType,
        definition.ValueType == CustomFieldValueType.Select
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null,
        definition.SortOrder);

    private static object? ToScalar(CustomField definition, CustomFieldValue? value)
    {
        if (value is null)
        {
            return null;
        }

        return definition.ValueType switch
        {
            CustomFieldValueType.Text or CustomFieldValueType.Select => value.ValueText,
            CustomFieldValueType.Number => value.ValueNumber,
            CustomFieldValueType.Boolean => value.ValueBoolean,
            CustomFieldValueType.Date => value.ValueDate,
            _ => null,
        };
    }
}
