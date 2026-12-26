# PartyKernel permissions, features and quotas

## Route and policy matrix

All Party controllers require authentication and `per-user` rate limiting. Permission checks are server-side `PermissionRequired` attributes backed by the production permission cache/authorization handler. Commands opt into `PartyKernel.Enabled` through AstraFlow `FeatureCheckBehavior`; writes also check the authoritative tenant limit before staging identity rows.

| Route | Permission(s) | Feature / tenant behavior | Result boundary |
|---|---|---|---|
| `POST /api/v1/Parties/people` | `parties.create` **and** `party-people.create` | `PartyKernel.Enabled`; TenantId from current user; Party quota | FullName validation and required `Idempotency-Key`; successful response contains encrypted Party ID. |
| `POST /api/v1/Parties/organizations` | `parties.create` **and** `party-organizations.create` | `PartyKernel.Enabled`; TenantId from current user; Party quota | LegalName required; DisplayName optional. No idempotency key yet. |
| `GET /api/v1/Parties/{id}/profile` | `parties.view` | Authenticated tenant global filters; foreign or missing ID becomes NotFound | Safe projection: encrypted Party ID, type, display name, Person FullName or Organization LegalName. No DOB, minor status or tax ID. |
| `GET /api/v1/Parties/integrity-audit` | `parties.view` | Handler requires non-empty current tenant; aggregate query explicitly predicates by that tenant | Counts only; it does not mutate or return names/contacts/IDs. |
| `POST /api/v1/Parties` (legacy) | `parties.create` | `PartyKernel.Enabled`; tenant and quota guarded | Intentionally compatible root-only result; remains a structural invariant bypass until consumer cutover. |
| Person / Organization CRUD controllers | corresponding `party-people.*` / `party-organizations.*` | request commands opt into `PartyKernel.Enabled`; reads use tenant filters | Existing child DTOs and workflows remain for compatibility. See security report for legacy DTO review. |

The FeatureCheck bypass for system-protected/platform super-admin identities does not create a tenant: typed create handlers independently reject absent or empty TenantId. Request bodies do not choose the owning tenant.

## Registered permission and feature surface

`PartyKernelPermissionProvider` declares view/create/update/delete for `parties`, `party-people`, `party-organizations`, and the PartyKernel roles, relationships, contact points and merge candidates. `PartyKernelFeatureProvider` declares:

| Feature | Default | Meaning |
|---|---:|---|
| `PartyKernel.Access` | `false` | Party workspace/menu access. |
| `PartyKernel.Enabled` | `false` | Command/query feature gate for PartyKernel functions. |
| `PartyKernel.Parties.MaxPerTenant` | `0` | Active Party root quota; `0` means no creates, `-1` means unlimited. |

Tenant provisioning/plan assignment must deliberately enable access and module functions and set a positive/unlimited quota. A permission grant alone does not bypass the feature or quota gate.

## Quota enforcement and concurrency

`PartyTenantUsage` is unique per TenantId and carries an optimistic concurrency `Revision`. It initializes the count from active Party roots, then reserves/releases a slot in the same SaveChanges as the corresponding root create/soft delete. Its store refuses a tenant argument different from `ICurrentUser.TenantId`. Person, Organization and legacy root creates all invoke the quota path; root soft delete releases exactly once through the Party concurrency token.

Relational SQLite coverage proves an exceeded quota refuses the create, existing roots seed the count, a last-slot race cannot commit two roots, and delete releases quota in the same transaction. The losing concurrent SaveChanges is currently an EF concurrency exception rather than a proven quota-specific Result/HTTP error. Treat error mapping/retry policy as an open operational gap; do not weaken the row concurrency token.

Person idempotency is tenant scoped and stores only key/request hashes plus the Party link. Exact replay returns the original encrypted ID. Key reuse with changed payload returns `AlreadyExists` conflict. Different keys permit same-name people. Organization create has no equivalent receipt and may duplicate on retry.

## Cache invalidation and audit

Typed create commands implement `IInvalidatesCache` for Party and subtype prefixes; existing mutations preserve their declared prefixes. `AuditBehavior` remains in the registered AstraFlow pipeline. This report did not inspect tenant role assignment outcomes or mutate the permission cache.
