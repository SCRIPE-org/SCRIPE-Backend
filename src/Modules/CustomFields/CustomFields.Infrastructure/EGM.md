# CustomFields.Infrastructure

## Overview
Multi-provider EF Core persistence (`customfields` schema) with global-inheritance query filters and scope check constraints, AES-256-GCM envelope encryption, key rewrap/purge workers, DataTransfer reporting providers, DSR participants, DataExchange bridge, and PBAC/menu/feature providers.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddCustomFieldsModule(IServiceCollection, IConfiguration)` — registers `AddCustomFieldsApplication`, `CustomFieldsCutoverOptions` (`CustomFields:Cutover`), multi-provider `CustomFieldsDbContext` (`SqlServerCustomFieldsDbContext`, `OracleCustomFieldsDbContext`, `PostgreSqlCustomFieldsDbContext`), `AddOutboxProcessing<CustomFieldsDbContext>()`, `AddModuleReceiptContext<CustomFieldsDbContext>("CustomFields")`, `ICustomFieldsUnitOfWork`, 16 repositories, `IFieldDefinitionBundleBuilder`, `OptionSetBindingApplier`, `IAutoRegisteredJob` workers (`CustomFieldsSoftDeleteCleanupJob`, `TenantKeyRewrapJob`), `CustomFieldsModuleRegistration` (`/api/v1/custom-fields`), seeders (`CustomFieldsModuleSeeder`, `CustomFieldsDevDataSeeder`, `PlatformOptionSetSeeder`), dual permission providers (`CustomFieldsPermissionProvider`, `CustomFieldOptionSetsPermissionProvider`), `CustomFieldsMenuProvider`, `CustomFieldsFeatureProvider`, `IReportDatasetProvider` implementations (`custom-fields.definitions`, `custom-fields.values`), `IEntityReferenceCleanupService`, `IKeyManagementProvider` (`LocalKeyManagementProvider`), `IFieldEncryptionService` (`FieldEncryptionService`), DSR participants (`CustomFieldsUserDataProvider`, `CustomFieldsUserDataAnonymizer`), and `ICustomFieldBatchDataExchangeBridge` (`CustomFieldBatchDataExchangeBridge`)
- **Persistence (`./Persistence/`)**: `CustomFieldsDbContext` (`ModuleName = "CustomFields"`, `Schema = "customfields"`, `IncludeOutboxInMigrations = true`), `ProviderDbContexts.cs`, `CustomFieldsUnitOfWork`, 16 repositories, entity configurations, and seeders
- **Background Jobs (`./BackgroundJobs/`)**: `TenantKeyRewrapJob` (`TenantKeyRewrapJob.cs`, `Cluster`, `Tenant`), `FieldValueSnapshotPurgeJob`, `CustomFieldsSoftDeleteCleanupJob`
- **Services, Reporting & Compliance (`./Services/`, `./Reporting/`, `./Compliance/`)**: `FieldEncryptionService` (`Codec`, `Decrypt`), `EntityReferenceCleanupService`, `CustomFieldBatchDataExchangeBridge`, `CustomFieldDefinitionsReportDatasetProvider`, `CustomFieldValuesReportDatasetProvider`, `CustomFieldsUserDataProvider`, `CustomFieldsUserDataAnonymizer`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`customfields` schema, `CustomFieldsDbContext`, 20/20 RLS-protected)**:
  - **`HybridStrict` (7, nullable `Guid? TenantId`)**: `CustomFieldValue` (`custom_field_values`), `EntityFieldValue` (`entity_field_values`), `EntityFieldValueOption` (`entity_field_value_options`), `FieldValueSnapshot` (`field_value_snapshots`), `CustomFieldTenantEncryptionKey` (`custom_field_tenant_encryption_keys`), `CustomFieldMigrationSession` (`custom_field_migration_sessions`), `CustomFieldEncryptionAuditLog` (`custom_field_encryption_audit_logs`) — strict platform-or-tenant isolation.
  - **`HybridGlobalInheritedRead` (9, nullable `Guid? TenantId` — EF DbContext-enforced)**:
    - `CustomField` (`custom_fields`, `GlobalFlagClrName = "IsGloballyAvailable"`) — `BaseDbContext.ApplyTenantFilters` enforces `TenantId == CurrentTenantId || (TenantId == null && IsGloballyAvailable == true)`, reinforced by provider-aware DB check constraint `CK_custom_fields_tenant_scope` (`tenant_id IS NULL OR is_globally_available = FALSE`).
    - 8 metadata tables with explicit `HasQueryFilter`s in `CustomFieldsDbContext` (`OptionSet`, `OptionSetVersion`, `OptionSetItem`, `FieldGroup`, `FieldDefinition`, `FieldVersion`, `FieldOption`, `FieldVisibilityRule`) — `SELECT` allows tenant reads of `tenant_id IS NULL` shared templates; writes stay strictly fenced.
  - **`PlatformGlobalWriteFenced` (1)**: `ExtensibleEntityType` (`extensible_entity_types`) — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
  - **Pre-Auth Lookup Surface**: `customfields.custom_fields` and `customfields.field_definitions` are accessed pre-auth during account setup (`AccountSetupController`) under scoped `RlsElevationReason.PreAuthLookup`.
- **Provider-Aware Concurrency & Check Constraints**: `CustomFieldsDbContext` quotes `CK_custom_fields_tenant_scope` per provider and populates `RowVersion` in `SaveChanges`/`SaveChangesAsync` on PostgreSQL and Oracle for `CustomFieldMigrationSession` and `CustomFieldTenantEncryptionKey`.
- **Zero Peer `<ProjectReference>`**: References only `CustomFields.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and mutations in `"customfields"` across SQL Server, PostgreSQL, and Oracle; rewraps encrypted tenant ciphertexts via `TenantKeyRewrapJob`; exposes `IReportDatasetProvider` datasets for DataTransfer reporting; participates in Compliance DSR access/erasure and DataTransfer batch exchange.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
