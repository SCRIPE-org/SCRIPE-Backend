# Identity.Domain

## Overview
Domain entities, enums, domain events, repository contracts, Ardalis specifications, read models, and value objects for SCRIPE authentication, multi-tenancy, PBAC, SSO federation, and workspace governance (`net10.0`).

## Interface
- **Entities (`./Entities/`)**:
  - *Principals & Auth*: `User` (`User.cs`, `User.Authentication.cs`), `CustomerAccount`, `UserSecurityProfile`, `UserPreference`, `UserDelegation`, `UserPasskey`, `WebAuthnChallenge`, `QrLoginSession` (`QrSessionStatus`), `RefreshToken`, `OtpCode`, `PasswordHistory`, `PasswordResetToken`, `DeviceRegistration`, `PersonalAccessToken`, `ExternalLogin`, `IdentityProvider`, `OAuthApplication`
  - *Tenancy & Access Control*: `Tenant`, `TenantSettings` (`TenantSettings.Navigation.cs`), `TenantDomain`, `TenantMembership`, `TenantPermission`, `Role`, `Permission`, `UserRole`, `RolePermission`, `ScopeGrant`, `OperationalScopeGrant`, `UserGroup`, `UserGroupMembership`, `UserGroupRole`, `UserGroupRestriction`, `SignupSession` (`SignupSessionStatus`)
  - *Navigation, Workspaces & Customization*: `Workspace` (`WorkspaceContextScope`, `WorkspaceType`), `MenuItem`, `RoleMenuItem`, `MenuOverrideScope`, `UserWorkspacePin`, `RoleWorkspaceEntryPolicy`, `UserWorkspaceEntryPreference`, `SystemSettings`, `SettingsAuditLog`
- **Enums (`./Enums/`)**: `AuthProvider`, `Gender`, `OperationalScopeTargetKind`, `OtpPurpose`, `PasswordPrincipalType`, `TenantAuthenticationMode`, `TenantKind`, `ThemePricingType`, `VenueOperatorScopeMode`
- **Events (`./Events/`)**: `AdminCreatedEvent`, `AdminRoleAssignedEvent`, `AdminRolesSyncAuditEvent`, `CustomerAccountRegisteredEvent`, `DeviceRevokedEvent`, `PermissionCreatedEvent`, `RoleAssignmentAuditEvent`, `RoleCreatedEvent`, `RoleLifecycleAuditEvent`, `RolePermissionsAuditEvent`, `RoleRemovalAuditEvent`, `ScopedAccessGrantedEvent`, `ScopedAccessRevokedEvent`, `TenantContextSwitchedEvent`, `TenantCreatedEvent`
- **Interfaces (`./Interfaces/`)**: 42 files (36 repository interfaces + read models, including `IUserRepository` [`.cs`, `.AuthAndRecovery.cs`, `.BulkAndRoles.cs`], `ICustomerAccountRepository`, `ITenantRepository`, `ITenantDomainRepository`, `ITenantMembershipRepository`, `IRoleRepository`, `IPermissionRepository`, `IUserGroupRepository`, `IOperationalScopeGrantRepository`, `ISovereignAccountRepository`, `IIdentityProviderRepository`, `IOAuthApplicationRepository`, `ICustomizationRepository`, `IWorkspaceRepository`, `IMenuItemRepository`, `IAdminPasskeyRepository`, `IAdminWorkspacePinRepository`, `IAdminWorkspaceEntryPreferenceRepository`)
- **Specifications & ValueObjects (`./Specifications/`, `./ValueObjects/`, `./Models/`)**: 61 Ardalis specifications (`Admin*Spec` for operational `User` queries, `CustomerAccount*Spec` for customer principals, plus tenant/role/token specs), `BackupCodes`, `AdminActiveRoleSummariesLookup`, `ExpiringAdminRoleProjection`, `AdminExtensions`

## Invariants
- **Strict Principal Aggregate Separation (`User` vs `CustomerAccount`)**: Operational staff/platform principals (`User`, nullable `TenantId`, `HybridStrict` + `AllowSovereignHomeTenant`) and customer-facing principals (`CustomerAccount`, non-nullable `TenantId`, `StrictTenant`) are modeled as disjoint `AggregateRoot<Guid>` hierarchies and never share login tables or principal claims.
- **Cross-Tenant Entity Naming Discipline**: `TenantMembership` deliberately names its target column `MemberTenantId` (never `TenantId`) so `BaseDbContext.ApplyTenantFilters()` does not silently block standing cross-tenant memberships; `PasswordResetToken` omits `TenantId` and uses `ScopedTenantId` + `AllowedTenantIdsJson` for atomic multi-workspace recovery.
- **Sensitive Field Redaction**: Credentials, token hashes, and normalized recovery emails carry `[AuditRedacted]` (`PasswordResetToken.TokenHash`, `NormalizedEmail`, etc.) and enforce attempt caps (`PasswordResetToken.MaxVerificationAttempts = 5`).
- **Platform Catalog Separation**: Global navigation/authorization catalogs (`Tenant`, `Workspace`, `MenuItem`, `Permission`, `SystemSettings`) are `PlatformGlobalWriteFenced` (globally readable, writes fenced to platform scope), while tenant overrides/settings (`TenantSettings`, `TenantDomain`, `TenantPermission`) are strictly tenant-scoped (`StrictTenant`).
- **Zero Peer Dependencies**: `Identity.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain entities, events, specs, and contracts persisted by `IdentityDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Identity.Application.Tests/Identity.Application.Tests.csproj`
