# CustomFields Blueprint

## System Overview
Sovereign extensible metadata and encrypted entity-attribute platform (`net10.0`) supporting global and tenant-scoped custom field definitions, versioned schemas, shared option sets, 22 typed value handlers, conditional visibility rules, field-level security, safe type changes/rollbacks, and AES-256-GCM per-tenant envelope encryption with zero-downtime key rewrapping.

## Subdirectories & System Boundaries
- **CustomFields.Domain**: [./CustomFields.Domain/EGM.md](./CustomFields.Domain/EGM.md) - 17 domain entities (`CustomField`, `FieldDefinition`, `FieldVersion`, `FieldOption`, `FieldGroup`, `FieldVisibilityRule`, `OptionSet`/`Version`/`Item`, `EntityFieldValue`/`Option`, `FieldValueSnapshot`, `ExtensibleEntityType`, encryption key/migration/audit entities), 12 enums, 16 repository interfaces, and `CustomFieldSearchSpec`.
- **CustomFields.Application**: [./CustomFields.Application/EGM.md](./CustomFields.Application/EGM.md) - 75 command files, 35 query files, 22 `IValueTypeHandler` implementations, `FieldVisibilityEvaluator`, `CustomFieldRestrictionResolver`, `CustomFieldScopePolicy`, `FieldUsageProbe`, `SetupAccountCustomFieldService`, `TenantCryptographicProvisioner`, OptionSets, FieldVersions, and TypeChange/Rollback workflows.
- **CustomFields.Infrastructure**: [./CustomFields.Infrastructure/EGM.md](./CustomFields.Infrastructure/EGM.md) - Multi-provider `CustomFieldsDbContext` (`"customfields"` schema) with 8 explicit global-inheritance filters and `CK_custom_fields_tenant_scope`, `FieldEncryptionService` + `LocalKeyManagementProvider`, `TenantKeyRewrapJob`, DataTransfer `IReportDatasetProvider` reporting (`custom-fields.definitions`, `custom-fields.values`), DSR participants, DataExchange bridge, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"customfields"` schema via `CustomFieldsDbContext` (`SqlServerCustomFieldsDbContext`, `OracleCustomFieldsDbContext`, `PostgreSqlCustomFieldsDbContext`) with `IncludeOutboxInMigrations = true`, 8 explicit global-inheritance `HasQueryFilter`s, `ApplyTenantFilters(modelBuilder)`, and provider-aware check constraint `CK_custom_fields_tenant_scope` (`tenant_id IS NULL OR is_globally_available = FALSE`) (20 mapped entities total, 20/20 RLS-protected).
  - **`HybridStrict` (7, nullable `Guid? TenantId`)**: `CustomFieldValue` (`custom_field_values`), `EntityFieldValue` (`entity_field_values`), `EntityFieldValueOption` (`entity_field_value_options`), `FieldValueSnapshot` (`field_value_snapshots`), `CustomFieldTenantEncryptionKey` (`custom_field_tenant_encryption_keys`), `CustomFieldMigrationSession` (`custom_field_migration_sessions`), `CustomFieldEncryptionAuditLog` (`custom_field_encryption_audit_logs`) — strict platform-or-tenant isolation on `USING` and `WITH CHECK`.
  - **`HybridGlobalInheritedRead` (9, nullable `Guid? TenantId` — EF DbContext-enforced)**:
    - `CustomField` (`custom_fields`, `GlobalFlagClrName = "IsGloballyAvailable"`) — `SELECT` enforces `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND (tenant_id = current_tenant_id OR (tenant_id IS NULL AND is_globally_available = TRUE)))`; writes remain strictly fenced and `CK_custom_fields_tenant_scope` forbids tenant-owned rows from setting `IsGloballyAvailable = true`.
    - `OptionSet` (`option_sets`), `OptionSetVersion` (`option_set_versions`), `OptionSetItem` (`option_set_items`), `FieldGroup` (`field_groups`), `FieldDefinition` (`field_definitions`), `FieldVersion` (`field_versions`), `FieldOption` (`field_options`), `FieldVisibilityRule` (`field_visibility_rules`) — `SELECT` allows tenant read of `tenant_id IS NULL` shared platform templates; writes remain strictly fenced.
  - **`PlatformGlobalWriteFenced` (1)**: `ExtensibleEntityType` (`extensible_entity_types`) — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
  - **Pre-Auth Lookup Surface**: `customfields.custom_fields` and `customfields.field_definitions` are queried during pre-auth account setup (`AccountSetupController` / `SetupAccountCustomFieldService`) under scoped `RlsElevationReason.PreAuthLookup`.
- **Scoped Captive-Dependency & Envelope Encryption Discipline**: All 22 `IValueTypeHandler`s and `CustomFieldRestrictionResolver` are strictly `Scoped` (never `Singleton` due to per-request `ILocalizer`, `ICurrentUser`, `IEntityReadAuthorizer`, and `IMediaFileOwnershipReader`), whereas `FieldVisibilityEvaluator` is deliberately dependency-free `Singleton`; sensitive fields use AES-256-GCM envelope encryption.
- **Zero Peer `<ProjectReference>`**: Integrates with Media, Compliance, DataTransfer, and Identity strictly via Core contracts (`IMediaFileOwnershipReader`, `IEntityReadAuthorizer`, `IUserDataProvider`, `IUserDataAnonymizer`, `ICustomFieldBatchDataExchangeBridge`).

## Global Side Effects
- Persists custom-field schemas, option sets, encrypted values, snapshots, encryption keys, and outbox records to `"customfields"` across SQL Server, PostgreSQL, and Oracle; runs `TenantKeyRewrapJob`, `FieldValueSnapshotPurgeJob`, and `CustomFieldsSoftDeleteCleanupJob`; handles `EntityDeleted` outbox events via `EntityReferenceCleanupService` (including `contacts.*` keys and `contacts.person` emitted with `PersonProfile.Id`); registers `/api/v1/custom-fields`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/CustomFields.Application.Tests/CustomFields.Application.Tests.csproj`
