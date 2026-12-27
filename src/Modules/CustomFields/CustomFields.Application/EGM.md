# CustomFields.Application

## Overview
AstraFlow CQRS commands/queries, 22 typed value handlers, visibility rule evaluator, field-level restriction resolver, shared option-set binding, field versioning, safe type-change/rollback workflows, and setup-account custom field services (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddCustomFieldsApplication` (registers `IValueTypeHandlerRegistry` + 22 `IValueTypeHandler`s as `Scoped`, `ICustomFieldRestrictionResolver`, `ICustomFieldRequiredFieldsQuery`, `ISetupAccountCustomFieldService`, `ITenantCryptographicProvisioner`, `ICustomFieldScopePolicy`, `IFieldVisibilityRuleLoader`, `IFieldVisibilityRuleValidator`, `IFieldUsageProbe` as `Scoped`, and `IFieldVisibilityEvaluator` as `Singleton`), `GetAssembly()`
- **Value Types (`./ValueTypes/`, 44 files)**: `ValueTypeHandlerRegistry` and 22 handlers (`Text`, `Number`, `Boolean`, `Date`, `Select`, `LongText`, `DateTime`, `MultiSelect`, `Email`, `Url`, `Phone`, `Percent`, `Rating`, `Currency`, `Duration`, `Time`, `Color`, `EntityReference`, `UserReference` [resolving `identity.customer-account` and `identity.user` via `IEntityLookupProvider`], `File`, `Image`, `RichText`)
- **Commands & Queries (`./Commands/`, `./Queries/`, `./OptionSets/`, `./FieldVersions/`, `./TypeChange/`)**: 75 command files, 35 query files, 30 OptionSet files (`OptionSetBindingApplier`), 7 FieldVersion draft/publish/discard files, and 9 TypeChange/Rollback files (`ChangeFieldTypeCommandHandler`, `RollbackFieldTypeChangeCommandHandler`)
- **Visibility, Security & Helpers (`./VisibilityRules/`, `./Policies/`, `./Services/`, `./Helpers/`, `./History/`, `./SchemaPortability/`)**: `FieldVisibilityEvaluator`, `FieldVisibilityRuleLoader`, `FieldVisibilityRuleValidator`, `CustomFieldScopePolicy`, `CustomFieldRestrictionResolver`, `FieldDefinitionBundleBuilder`, `FieldUsageProbe`, `SetupAccountCustomFieldService`, `TenantCryptographicProvisioner`, `SchemaPortabilityContainment`, `FieldHistoryClassifier`, `StableKeySlugifier`
- **Event Handlers (`./EventHandlers/`)**: Outbox-driven entity deletion reference cleanup handler

## Invariants
- **Compliance custom fields**: Inventory and DSR each retain their own registered view and update permissions. Combine restrictions for that resource, its legacy spelling and the shared `compliance` screen. A `cf:` prefix identifies a custom key. Preserve restricted values on replacement and reject explicit restricted writes. Apply the same scope to strict export lookups. A valid empty response is authoritative. If the policy service is unavailable, use the conservative query for strict exports or refuse the operation if verification is impossible.
- **Lifetime & Security Separation**: `IValueTypeHandler`s and `CustomFieldRestrictionResolver` MUST stay `Scoped` (they consume per-request `ILocalizer`, `ICurrentUser`, `IEntityReadAuthorizer`, and `IMediaFileOwnershipReader`); `FieldVisibilityEvaluator` MUST stay dependency-free `Singleton` so visibility evaluation never leaks per-caller identity.
- **Single Usage-Count Authority**: `IFieldUsageProbe` is shared by both usage preview queries and delete-refusal gates so displayed counts always match server refusal checks.
- **No Manual Mapping Registration**: `IObjectMappingRule` classes are auto-discovered by `AddAstraFlowMapper` (manual registration triggers duplicate-pair `AFD301`).
- **Zero Peer Dependencies**: References only `CustomFields.Domain` and `Core.Application`.

## Side Effects
- Persists field definitions, versions, option sets, encrypted entity field values, and migration sessions via `ICustomFieldsUnitOfWork`; cleans orphaned entity/user references on outbox deletion events.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/CustomFields.Application.Tests/CustomFields.Application.Tests.csproj`
