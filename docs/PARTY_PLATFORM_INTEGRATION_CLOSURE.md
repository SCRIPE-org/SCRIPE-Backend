# PartyKernel platform integration closure

**Local audit date:** 2026-10-09

**Checkout:** `codex/partykernel-p1-atomic-identity-2026-10-08` at `50a906470819aab9d034be80e799694c971dc83a`
**Delivery:** Local and uncommitted. No remote Git operation or database connection was used for this audit.

## Closure result

| Area | Result | Evidence / remaining boundary |
|---|---|---|
| Typed Person create | Implemented | `POST /api/v1/Parties/people`; same PartyKernel context persists Party, PartyPerson, idempotency receipt and quota mutation. SQLite failure-injection proves rollback. |
| Typed Organization create | Implemented | `POST /api/v1/Parties/organizations`; same context persists Party and PartyOrganization with one relational `SaveChanges`. SQLite failure-injection proves rollback. |
| Canonical profile read | Implemented | `GET /api/v1/Parties/{encryptedId}/profile`; tenant-filtered Party and matching child are projected to encrypted Party ID, type, display name and either full or legal name. |
| Stable type / subtype link | Application enforced | Party `Type`, PartyPerson `PartyId`, PartyOrganization `PartyId` are `init`-only; update handlers reject type or link reassignment. Child PartyId unique indexes prevent duplicates; create handlers reject a subtype whose root has the other type. There is no cross-table database constraint expressing Party.Type-to-child coherence. |
| Tenant ownership | Implemented for command paths | Create commands obtain TenantId from `ICurrentUser`, reject missing/empty context and stamp root/child from that value. BaseDbContext filters and repositories scope reads. Cross-tenant profile reads return NotFound. |
| FullName / Unicode | Implemented with additive local schema | `FullName` is persisted as entered; optional Given/Middle/Family fields remain nullable; legacy FirstName/LastName remain without fabricated backfill. DisplayName is separate. Organization LegalName remains distinct. |
| Person idempotency | Implemented | Tenant + SHA-256 key uniqueness and request hash. Same key/payload replays encrypted ID; different payload conflicts. |
| Organization idempotency | Open | No organization receipt/key contract exists; retrying a create can make a second Organization. Adding a durable cross-kind receipt needs a schema change, which this audit is not authorized to generate/apply. |
| Legacy root-only creation | Open system invariant | `POST /api/v1/Parties` remains compatible and can persist a Party without its matching profile. Party Directory generic create still uses that route. Do not claim system-wide typed identity closure or retire the route until callers migrate. |

## Transaction boundary

`CreatePersonCommandHandler` and `CreateOrganizationCommandHandler` stage root and matching child through repositories registered against the same scoped `PartyKernelDbContext`, then call `IPartyKernelUnitOfWork.SaveChangesAsync` once. EF Core wraps a relational SaveChanges batch in a transaction. Person also writes the idempotency receipt in that batch. `PartyTenantUsageStore` may first commit a baseline usage row when none exists; the reservation increment is staged and committed with the identity rows. The baseline alone creates no Party or receipt.

Failure-injection tests use relational SQLite and fail the child insert. They assert no Party, child, or Person receipt remains and the quota count is unchanged. This proves relational transaction rollback on SQLite; it does not prove a live PostgreSQL, SQL Server, or Oracle runtime.

## Caller handoff and retirement gate

- Venue `CustomerPickerService` calls the typed Person/Organization routes and reads the encrypted Party ID. Its optional phone create is a separate best-effort contact request, outside the identity transaction.
- Party Directory has typed create methods, but its generic `PartyService.create()` still posts to `/api/v1/Parties`.
- Preserve that generic route during cutover. First migrate Party Directory generic create to typed selection and require a distinct legal name for Organization. Ensure every supported Person client always sends `Idempotency-Key`. Inventory external clients/telemetry. Only then gate and retire root-only creation in a later integration slice.
- Do not silently treat Organization DisplayName as LegalName in a legacy adapter.

## Verification snapshot

- `scripe build backend`: PASS, 0 warnings / 0 errors.
- `dotnet test tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj --no-build --no-restore`: PASS, 304 tests.
- `dotnet test tests/API.IntegrationTests/API.IntegrationTests.csproj --no-build --no-restore --filter FullyQualifiedName~PartyIdentityAuthorizationHttpTests`: PASS, 4 refusal-path tests.
- `dotnet test tests/API.UnitTests/API.UnitTests.csproj --no-build --no-restore --filter FullyQualifiedName~PartyControllerContractTests`: PASS, 2 tests.
- `dotnet test tests/Core.Application.Tests/Core.Application.Tests.csproj --no-build --no-restore --filter FullyQualifiedName~PermissionAuthorizationHandlerTests`: PASS, 8 tests.
- No configured tenant database was queried; no migration, seed, repair, or database write was run.

See [PARTY_BACKEND_REMAINING_GAPS.md](PARTY_BACKEND_REMAINING_GAPS.md) for cutover and next-slice gates.
