# Identity.Application

## Overview
AstraFlow CQRS commands, queries, sovereign security pipeline behavior, workspace landing/navigation evaluators, event handlers, and cross-module entity lookup/FLS services for Identity (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddIdentityApplication` — registers `PreAuthRlsElevationBehavior<,>` and `SovereignAccountSecurityBehavior<,>` (`IPipelineBehavior<,>`), `ISovereignAccountSecurityEvaluator`, `IAccountPrincipalContextResolver`, `IRoleAuditService`, `LandingTargetValidator`, `UserLandingResolutionService`, `IWorkspaceEntryDiagnosticsService`, `IMenuAccessEvaluator`, `IMenuAccessEvaluationService`, `NavigationRedirectPostProcessor` (`ICachePostProcessor<GetAuthorizedNavigationQuery, Result<AuthorizedNavigationResponse>>`), `IAccountSetupService`, `IdentityWebhookEventCatalog`, `IdentityEntityTypeCatalog`, `IdentityEntityExistenceChecker`, `IdentityCustomerAccountLookupProvider`, `IdentityUserLookupProvider`, and `IFieldRestrictionQuery` (`FieldRestrictionQueryService`)
- **Commands & Queries (`./Commands/`, `./Queries/`, `./Features/`)**: Organized by bounded sub-domain (`Account`, `Audit`, `Auth`, `CustomerAccount`, `Dashboard`, `IdentityContext`, `IdentityProvider`, `Menu`, `OAuthApplication`, `Passkey`, `Permission`, `PlatformHealth`, `Public`, `QrLogin`, `RecycleBin`, `Role`, `Signup`, `Tenant`, `TenantDomain`, `User`, `UserGroup`, `Workspace`, plus OIDC server queries `GetOidcIdentity`, `GetOidcProfileClaims`, `ValidateOidcClientCredentials`, `ValidateOidcTokenPrincipal`, and email/notification features in `./Features/`)
- **Behaviors, Markers & Services (`./Behaviors/`, `./Abstractions/`, `./Services/`, `./Common/`, `./Validation/`)**: `PreAuthRlsElevationBehavior`, `IPreAuthRlsRequest` (opt-in marker for vetted `[AllowAnonymous]` pre-auth/signup/recovery/OIDC/domain-resolution requests), `SovereignAccountSecurityBehavior`, `ISovereignSelfAccountRequest` (explicit opt-in marker replacing namespace heuristics for self-service account requests), `ISovereignSudoProtectedCommand`, `AllowDelegatedExecutionAttribute`, `IUserSecurityService`, `IExternalUserSessionService`, `UserLandingResolutionService`, `AccountSetupService`, `AccountFeatureGateEvaluator`, `AccountScopePolicyHelper`, `AccountSsoProviderResolver`, `AuditExportRedactionHelper`, `ConstantTimePasswordVerificationHelper`, `ReservedSubdomainPolicy`, `DashboardThemeJsonValidator`
- **Event Handlers (`./Events/`, `./EventHandlers/`)**: `DeviceRevokedEventHandler`, subscription lifecycle cache/role-sync handlers (`SubscriptionChangedEventHandler`, `SubscriptionCanceledEventHandler`, `SubscriptionExpiredEventHandler`, `SubscriptionResumedEventHandler`, `SubscriptionSuspendedEventHandler`), `SignupCheckoutCompletedEventHandler`, `SignupCheckoutExpiredEventHandler`
- **Options & Mapping (`./Options/`, `./Mapping/`, `./Projections/`)**: `CentralFederationOptions`, `SecurityOptions`, AstraFlow compile-time `*Maps.cs` + `IdentityMappingRule` (auto-discovered by `AddAstraFlowMapper`)

## Invariants
- **Scoped Pre-Auth & Sovereign Account RLS Elevation**: `PreAuthRlsElevationBehavior` opens narrow `RlsElevationReason.PreAuthLookup` frames strictly for unauthenticated/vetted requests implementing `IPreAuthRlsRequest` (never `[Authorize]` tenant CRUD commands); `SovereignAccountSecurityBehavior` enforces `ISovereignSudoProtectedCommand`, delegation rules (`AllowDelegatedExecutionAttribute`), and explicit `ISovereignSelfAccountRequest` self-account elevation via `AccountPrincipalContextResolver`.
- **Distinct CustomerAccount vs. Operational User Entity Lookup Semantics**: `IdentityCustomerAccountLookupProvider` (`identity.customer-account`) respects the ambient tenant filter on non-nullable `CustomerAccount.TenantId`, whereas `IdentityUserLookupProvider` (`identity.user`) intentionally resolves nullable `User.TenantId` across platform/tenant boundaries; `identity.user-group` is excluded from generic pickers.
- **No Duplicate Mapper Registration**: `IdentityMappingRule` is auto-discovered by `AddAstraFlowMapper` via assembly scanning and must never be manually registered in `DependencyInjection.cs`.
- **Zero Peer Dependencies**: `Identity.Application.csproj` references only `Identity.Domain.csproj` and `Core.Application.csproj`.

## Side Effects
- Executes AstraFlow commands/queries via `IIdentityUnitOfWork`, invalidates tenant origin and subscription caches on entitlement events, dispatches setup/recovery emails and notifications, and evaluates/caches authorized navigation menus.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Identity.Application.Tests/Identity.Application.Tests.csproj`
