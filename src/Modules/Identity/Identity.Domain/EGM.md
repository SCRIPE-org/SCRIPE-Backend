# Identity.Domain

## Overview
Domain entities, enums, domain events, repository contracts, Ardalis specifications, read models, and value objects for SCRIPE authentication, multi-tenancy, PBAC, SSO federation, and workspace governance (`net10.0`).

## Interface
- **Entities (`./Entities/`)**:
  - *Principals & Auth*: `Admin` (`Admin.cs`, `Admin.Authentication.cs`), `User`, `AdminSecurityProfile`, `AdminPreference`, `AdminDelegation`, `AdminPasskey`, `WebAuthnChallenge`, `QrLoginSession`, `RefreshToken`, `OtpCode`, `PasswordHistory`, `PasswordResetToken`, `DeviceRegistration`, `PersonalAccessToken`, `ExternalLogin`, `IdentityProvider`, `OAuthApplication`
  - *Tenancy & Access Control*: `Tenant`, `TenantSettings` (`TenantSettings.Navigation.cs`), `TenantDomain`, `TenantMembership`, `TenantPermission`, `Role`, `Permission`, `AdminRole`, `RolePermission`, `ScopeGrant`, `OperationalScopeGrant`, `UserGroup`, `AdminUserGroup`, `UserGroupRole`, `UserGroupRestriction`, `SignupSession`
  - *Navigation, Workspaces & Customization*: `Workspace` (`WorkspaceContextScope`, `WorkspaceType`), `MenuItem`, `RoleMenuItem`, `TenantMenuOverride` (`MenuOverrideScope`), `AdminWorkspacePin`, `RoleWorkspaceEntryPolicy`, `AdminWorkspaceEntryPreference`, `DashboardPreset`, `SystemSettings`, `SettingsAuditLog`, `LoginTheme`, `LoginThemePurchase`, `TenantThemeFavorite`, `ThemeApplyLog`
- **Enums (`./Enums/`)**: `AuthProvider`, `Gender`, `OperationalScopeTargetKind`, `OtpPurpose`, `PasswordPrincipalType`, `TenantAuthenticationMode`, `TenantKind`, `ThemePricingType`, `VenueOperatorScopeMode`
- **Events (`./Events/`)**: `AdminCreatedEvent`, `AdminRoleAssignedEvent`, `AdminRolesSyncAuditEvent`, `DeviceRevokedEvent`, `PermissionCreatedEvent`, `RoleAssignmentAuditEvent`, `RoleCreatedEvent`, `RoleLifecycleAuditEvent`, `RolePermissionsAuditEvent`, `RoleRemovalAuditEvent`, `ScopedAccessGrantedEvent`, `ScopedAccessRevokedEvent`, `TenantContextSwitchedEvent`, `TenantCreatedEvent`, `UserRegisteredEvent`
- **Interfaces (`./Interfaces/`)**: 43 repository and read-model contracts (`IAdminRepository`, `IUserRepository`, `ITenantRepository`, `ITenantDomainRepository`, `ITenantMembershipRepository`, `IRoleRepository`, `IPermissionRepository`, `IUserGroupRepository`, `IOperationalScopeGrantRepository`, `ISovereignAccountRepository`, `IIdentityProviderRepository`, `IOAuthApplicationRepository`, `ILoginThemeRepository`, `ICustomizationRepository`, `IWorkspaceRepository`, `IMenuItemRepository`, etc.)
- **Specifications & ValueObjects (`./Specifications/`, `./ValueObjects/`, `./Models/`)**: 63 Ardalis specifications, `BackupCodes`, `AdminActiveRoleSummariesLookup`, `ExpiringAdminRoleProjection`, `AdminExtensions`

## Invariants
- **Cross-Tenant Entity Naming Discipline**: `TenantMembership` deliberately names its target column `MemberTenantId` (never `TenantId`) so `BaseDbContext.ApplyTenantFilters()` does not silently block standing cross-tenant memberships; `PasswordResetToken` omits `TenantId` and uses `ScopedTenantId` + `AllowedTenantIdsJson` for atomic multi-workspace recovery.
- **Sensitive Field Redaction**: Credentials, token hashes, and normalized recovery emails carry `[AuditRedacted]` (`PasswordResetToken.TokenHash`, `NormalizedEmail`, etc.) and enforce attempt caps (`PasswordResetToken.MaxVerificationAttempts = 5`).
- **Platform Catalog Separation**: `LoginTheme` carries no `TenantId` column (`PlatformGlobalWriteFenced`), while tenant purchases/favorites/apply logs (`LoginThemePurchase`, `TenantThemeFavorite`, `ThemeApplyLog`) are strictly tenant-scoped (`StrictTenant`).
- **Zero Peer Dependencies**: `Identity.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain entities, events, specs, and contracts persisted by `IdentityDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Identity.Application.Tests/Identity.Application.Tests.csproj`
