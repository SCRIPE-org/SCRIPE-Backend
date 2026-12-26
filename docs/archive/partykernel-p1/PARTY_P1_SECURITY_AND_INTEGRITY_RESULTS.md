# Party P1 security and integrity results

> **Execution update (2026-10-11):** The table below is the earlier application/API-in-process checkpoint (312 application tests) and predates local PostgreSQL E2E. Latest verification is 335 PartyKernel application tests, 17 PartyKernel API integration tests, and authenticated persisted RUN2 HTTP checks; full solution build currently fails because 22 unrelated test projects lack restore assets. See `CONTACTS_REAL_API_E2E_RESULTS.md` and `CONTACTS_LOCAL_DB_PREFLIGHT_AND_MIGRATION_EVIDENCE.md` for current evidence, including provider NOT_RUN status.

## Verification matrix

| Area | Evidence | Result |
|---|---|---|
| PartyKernel application / relational tests | `dotnet test tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj --no-restore --verbosity minimal` | PASS — 312 passed, 0 failed. This includes SQLite relational atomicity, quota races, receipt retry, root/subtype delete visibility, repeat-delete quota accounting, foreign-tenant detail query, encrypted identifiers, Unicode FullName, malformed IDs, and handler contracts. |
| Quota concurrency outcome | SQLite two-context last-slot race via `PartyKernelUnitOfWork.SavePartyCreateChangesAsync` | PASS — one save succeeds, the competing save returns `QuotaChangedConcurrently`; only one active root/subtype remains and usage is 1. |
| Unrelated concurrency | SQLite `SaveChangesInterceptor` injects an exception without a quota entry | PASS — exception propagates. Mixed conflict entries are also excluded by the implementation predicate (`All(entry => entry.Entity is PartyTenantUsage)`). |
| Person retry when quota is full | SQLite handler creates at quota 1, then repeats the same key and payload | PASS — same encrypted Party ID is returned; root count and usage remain 1. |
| Root/subtype deletion | SQLite root delete, repeated root delete, subtype visibility, restoration visibility, subtype delete handlers | PASS — root delete hides (but retains) subtype; repeated delete returns NotFound and quota remains released once. Restoring the root in the repository test makes the retained subtype visible. Person/Organization subtype DELETE now returns Conflict without mutation; callers must delete the root. |
| HTTP Person detail authorization + FLS | `dotnet test tests/API.IntegrationTests/API.IntegrationTests.csproj --no-restore -c Release --filter FullyQualifiedName~PartyIdentityAuthorizationHttpTests --verbosity minimal` | PASS — 11 passed, 0 failed. The real API host verifies anonymous 401, missing permission 403, unrestricted 200, restricted 200, foreign-tenant 404 mapping, encrypted Party ID, and null projection of restricted raw PartyId/DOB/IsMinor. Mediator is a test boundary; the foreign-tenant handler itself is tested against SQLite query filters. |
| Legacy Person detail route | `GET /api/v1/party-people/{encryptedPersonId}` | PASS — the previous empty 404 was a test URL mismatch: the app-wide `SlugifyParameterTransformer` converts `[controller]` to `party-people`, not `PartyPeople`. `[Resource("party-people")]` now aligns the authorization FLS filter with the seeded permission resource. |
| PostgreSQL / SQL Server / Oracle runtime | No database opened; no migration generated/applied | NOT_RUN — this follow-up makes no schema change. |
| Full backend solution build | `dotnet build SCRIPE-Backend.slnx --no-restore -c Release --verbosity minimal` | PASS — solution build succeeded, 0 warnings, 0 errors (2:22). |

## Security behavior confirmed in source

- Typed Person create requires authentication plus `parties.create` and `party-people.create`; Organization requires `parties.create` and `party-organizations.create`. Profile reads require `parties.view`; legacy Person detail uses `party-people.view`.
- Person, Organization, and legacy Party create commands require `PartyKernel.Enabled`, take tenant authority only from `ICurrentUser.TenantId`, and consult `PartyKernel.Parties.MaxPerTenant`. The provider defaults are `Enabled=false` and quota `0`; no feature state or permission grants were changed.
- The restricted-fields filter resolves `party-people` for the Person controller and `UpdatePartyPersonCommand` now uses the same canonical resource key. `FieldProjectionMiddleware` sets restricted JSON fields to `null` (it does not omit the keys); tests verify raw `partyId`, `dateOfBirth`, and `isMinor` become null while `encryptedPartyId` remains available.
- Seed source inspection confirms system-super-admin and tenant-super-admin role sync assigns all applicable permissions with `RestrictedFieldsJson = "[]"`. Therefore authorized unrestricted readers do see raw PartyId, DOB, and IsMinor in the compatible detail response. No database was opened to inspect deployed role rows. Defaulting these fields to restricted would change existing role/API behavior and needs owner approval plus a deliberate permission-seed rollout; no global authorization policy or seeder was changed.
- Canonical Party identifiers use the existing encrypted ID service/mapper. `PartyPersonResponse.Id` remains encrypted and `EncryptedPartyId` is now an encrypted equivalent for the Party root. Foreign-tenant and missing roots are filtered/not found; encrypted ID decode failures preserve the handler's existing NotFound semantics.
- No PII is written to application logs by the added code. No delete, purge, cleanup, or cross-module cascade behavior changed.

## Idempotency

- Person durable idempotency is tenant-scoped by a unique `(TenantId, KeyHash)` receipt. Exact payload replay returns the prior encrypted Party ID; reusing a key with a changed payload returns `AlreadyExists` conflict. Relational tests cover concurrent identical same-key requests and the full-quota retry path.
- A request that loses the quota row concurrency race first checks for a same-key receipt winner, then returns `QuotaExceeded` validation if no winner exists. A different-key concurrent last-slot request gets quota exhaustion; its Party/subtype/receipt are rolled back together.
- Organization has no durable request idempotency. Recommend a tenant + create-kind + key-hash receipt with canonical request hash and Party ID, unique in the database; add only after approved provider-safe schema migrations. Do not use name-based deduplication.

## HTTP status contract

The controller error helper uses `ErrorResponse.FromError`: Validation → 422, NotFound → 404, Conflict → 409, Unauthorized → 401, Forbidden → 403, unexpected → 500. The HTTP host suite pins quota `Validation` to 422, proves the canonical safe profile omits sensitive facts, and proves configured legacy detail FLS nulls restricted fields. The unrestricted test intentionally verifies the current seeded-role behavior: those fields remain visible unless the role has field restrictions.

Party has no restore API/command. Repository tests restore the root directly only to verify the retained subtype becomes visible again; any future restore feature must reserve quota in the same transaction. No shared database was opened.
