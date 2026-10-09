# Party P1 security and integrity results

## Verification matrix

| Area | Evidence | Result |
|---|---|---|
| PartyKernel application / relational tests | `dotnet test tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj --no-restore --verbosity minimal` | PASS — 310 passed, 0 failed. This includes SQLite relational atomicity, quota races, receipt retry, soft-delete visibility, tenant filtering, encrypted identifiers, Unicode FullName, malformed IDs, and handler contracts. |
| Quota concurrency outcome | SQLite two-context last-slot race via `PartyKernelUnitOfWork.SavePartyCreateChangesAsync` | PASS — one save succeeds, the competing save returns `QuotaChangedConcurrently`; only one active root/subtype remains and usage is 1. |
| Unrelated concurrency | SQLite `SaveChangesInterceptor` injects an exception without a quota entry | PASS — exception propagates. Mixed conflict entries are also excluded by the implementation predicate (`All(entry => entry.Entity is PartyTenantUsage)`). |
| Person retry when quota is full | SQLite handler creates at quota 1, then repeats the same key and payload | PASS — same encrypted Party ID is returned; root count and usage remain 1. |
| Root soft-delete visibility | SQLite Person and Organization tests query child by ID, Party ID and paged list; then restore root | PASS — child is hidden while root is deleted; row is retained and visible after restore. |
| HTTP permission + safe profile + error status integration | `dotnet test tests/API.IntegrationTests/API.IntegrationTests.csproj --no-restore -c Release --filter FullyQualifiedName~PartyIdentityAuthorizationHttpTests --verbosity minimal` | PASS — 6 passed, 0 failed. This exercises the real API host, MVC, replay protection, permission pipeline, error serialization, and safe profile projection; the mediator sender is a test boundary. |
| Legacy Person detail field projection over HTTP | Probe of `GET /api/v1/PartyPeople/{id}` in the integration host | NOT_RUN — the probe returned an empty 404 before the field-projection assertion. Source confirms configured FLS removes case-insensitive fields, and the canonical profile omits DOB/minor/raw PartyId by DTO design. |
| PostgreSQL / SQL Server / Oracle runtime | No database opened; no migration generated/applied | NOT_RUN — this follow-up makes no schema change. |
| Full backend solution build | `scripe build backend` from the monorepo root | PASS — solution build succeeded, 0 warnings, 0 errors (1:04). |

## Security behavior confirmed in source

- Typed Person create requires authentication plus `parties.create` and `party-people.create`; Organization requires `parties.create` and `party-organizations.create`. Profile reads require `parties.view`; legacy Person detail uses `party-people.view`.
- Person, Organization, and legacy Party create commands require `PartyKernel.Enabled`, take tenant authority only from `ICurrentUser.TenantId`, and consult `PartyKernel.Parties.MaxPerTenant`. The provider defaults are `Enabled=false` and quota `0`; no feature state or permission grants were changed.
- The restricted-fields filter resolves `partypeople` for the `PartyPeopleController`. `FieldProjectionMiddleware` applies the case-insensitive restricted field set to successful JSON responses. It can remove `partyId`, `dateOfBirth`, and `isMinor` when those fields are configured as restricted. It does not mask them for a role with no such restrictions; the seeded role permissions default to an empty restriction list.
- Canonical Party identifiers use the existing encrypted ID service/mapper. `PartyPersonResponse.Id` remains encrypted and `EncryptedPartyId` is now an encrypted equivalent for the Party root. Foreign-tenant and missing roots are filtered/not found; encrypted ID decode failures preserve the handler's existing NotFound semantics.
- No PII is written to application logs by the added code. No delete, purge, cleanup, or cross-module cascade behavior changed.

## Idempotency

- Person durable idempotency is tenant-scoped by a unique `(TenantId, KeyHash)` receipt. Exact payload replay returns the prior encrypted Party ID; reusing a key with a changed payload returns `AlreadyExists` conflict. Relational tests cover concurrent identical same-key requests and the full-quota retry path.
- A request that loses the quota row concurrency race first checks for a same-key receipt winner, then returns `QuotaExceeded` validation if no winner exists. A different-key concurrent last-slot request gets quota exhaustion; its Party/subtype/receipt are rolled back together.
- Organization has no durable request idempotency. Recommend a tenant + create-kind + key-hash receipt with canonical request hash and Party ID, unique in the database; add only after approved provider-safe schema migrations. Do not use name-based deduplication.

## HTTP status contract

The controller error helper uses `ErrorResponse.FromError`: Validation → 422, NotFound → 404, Conflict → 409, Unauthorized → 401, Forbidden → 403, unexpected → 500. The HTTP host suite pins an actual quota `Validation` result to 422 and verifies the canonical safe Person projection excludes DOB, minor status, and raw PartyId. Configured field removal on the legacy Person detail response is source-confirmed but not host-verified because its probe returned an empty 404; do not treat that specific projection as an integration pass.
