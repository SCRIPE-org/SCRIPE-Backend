# CustomFields.Domain

## Overview
Domain entities, value-type/encryption/lifecycle enums, repository contracts, and search specification for SCRIPE CustomFields (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `CustomField`, `CustomFieldValue`, `FieldDefinition`, `FieldVersion`, `FieldOption`, `FieldGroup`, `FieldVisibilityRule`, `EntityFieldValue`, `EntityFieldValueOption`, `FieldValueSnapshot`, `ExtensibleEntityType`, `OptionSet`, `OptionSetVersion`, `OptionSetItem`, `CustomFieldTenantEncryptionKey`, `CustomFieldMigrationSession`, `CustomFieldEncryptionAuditLog`
- **Enums (`./Enums/`)**: `CustomFieldValueType`, `FieldDefinitionStatus`, `FieldVersionStatus`, `FieldOptionStatus`, `FieldStatusTransitions`, `FieldSensitivity`, `FieldVisibilityRuleType`, `ValidatorKind`, `EncryptionKeyStatus`, `EncryptionPayloadFormat`, `KeyManagementProviderType`, `MigrationSessionStatus`
- **Interfaces (`./Interfaces/`)**: 16 repository interfaces (`ICustomFieldRepository`, `ICustomFieldValueRepository`, `IEntityFieldValueRepository`, `IEntityFieldValueOptionRepository`, `IFieldDefinitionRepository`, `IFieldVersionRepository`, `IFieldOptionRepository`, `IFieldGroupRepository`, `IFieldVisibilityRuleRepository`, `IFieldValueSnapshotRepository`, `IOptionSetRepository`, `IOptionSetVersionRepository`, `IOptionSetItemRepository`, `ITenantEncryptionKeyRepository`, `IMigrationSessionRepository`, `IEncryptionAuditLogRepository`)
- **Specifications (`./Specifications/`)**: `CustomFieldSearchSpec`

## Invariants
- **Global Availability Flag Uniqueness**: `CustomField` is the sole entity in SCRIPE carrying `bool IsGloballyAvailable`, governing `HybridGlobalInheritedRead` platform-global visibility alongside `TenantId == null`.
- **Lifecycle Transition Integrity**: Status transitions for field definitions/versions/options are constrained by `FieldStatusTransitions` and sensitivity/encryption metadata (`FieldSensitivity`, `EncryptionPayloadFormat`).
- **Zero Peer Dependencies**: `CustomFields.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, enums, specifications, and interfaces persisted by `CustomFieldsDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/CustomFields.Application.Tests/CustomFields.Application.Tests.csproj`
