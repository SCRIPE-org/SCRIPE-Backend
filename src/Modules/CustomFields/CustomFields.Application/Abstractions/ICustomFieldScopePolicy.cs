using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Abstractions;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Resolves immutable custom-field scope from trusted actor context and persisted source columns.
/// </summary>
public interface ICustomFieldScopePolicy
{
    Result<CustomFieldScopeDecision> ResolveCreateScope(
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    );

    CustomFieldScopeDecision ResolveExistingScope(Entity field);

    Result ValidateUpdateScope(
        Entity field,
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    );
}
