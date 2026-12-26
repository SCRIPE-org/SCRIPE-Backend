# PartyKernel data integrity and security report

## Read-only integrity audit

`GET /api/v1/Parties/integrity-audit` requires authenticated `parties.view`. Its handler rejects a missing tenant. `PartyIdentityAuditReader` disables global filters only to inspect mismatches, then applies explicit tenant predicates and excludes soft-deleted rows. It returns counts for:

- Active Person/Organization roots without their matching subtype.
- Active subtype profiles without a same-tenant root of the expected type, including type mismatch.
- Roots carrying both profile types.
- Root/profile tenant mismatches.

The audit is read-only and returns no names, contacts or IDs. It was not called against a configured database because this workspace may point to shared or production data and the active task forbids database access/modification. Therefore no tenant anomaly counts are certified here. Relational SQLite query tests exist and passed in the PartyKernel suite.

## Defense evidence

- Create commands take TenantId only from `ICurrentUser`, reject null/empty context and set matching root/child tenant ownership.
- `BaseDbContext` applies the ambient tenant filter. Repository queries retain that boundary; the profile handler maps foreign ID and missing ID to NotFound.
- Typed create routes require authentication plus both root and subtype create permissions. Profile and aggregate audit reads require `parties.view`.
- Person/Organization type coherence is checked in create/update handlers; type and child PartyId are init-only domain properties; unique child PartyId indexes stop duplicate subtype rows under races.
- `IPartyReader` returns the same NotFound for missing and foreign Party IDs.
- Person lookup scope is enforced through the entity lookup registry; its projection intentionally omits DOB and minor status.
- Safe Party profile projection returns only encrypted Party ID, type, DisplayName and FullName/LegalName. It excludes DOB, minor status and tax ID.
- HTTP tests use the real MVC/authorization pipeline and prove unauthenticated Person create, missing second create permission for Person/Organization, and missing view permission for profile are refused before mediator dispatch (4/4 pass).

## Integrity boundaries and risks

1. `POST /api/v1/Parties` is still root-only and is an intentional compatibility exception. Generic Party Directory create calls it. This means system-wide “every active Party has exactly one matching profile” is not closed.
2. Database FKs and unique indexes enforce child-to-root existence and one child per Party, but no provider-neutral cross-table constraint enforces the Party.Type discriminator or equal TenantId. Handler checks protect supported API paths; the read-only audit detects historical/direct-write violations.
3. The existing `PartyPersonResponse` contains raw `Guid PartyId`, `DateOfBirth` and `IsMinor`; it uses the `party-people.view` route. The new safe Party profile avoids those fields, but read-field-level authorization of the legacy child detail response is not proven by the HTTP refusal tests. Review the established FLS projection behavior and plan an additive encrypted PartyId contract before changing this legacy DTO.
4. Optimistic quota concurrency prevents a double last-slot commit. The loser currently raises `DbUpdateConcurrencyException`; result/status mapping is not covered by API integration tests.
5. Organization idempotency is absent; Person idempotency is present and relationally tested.

## Soft delete / purge impact

Party root soft delete releases one quota slot in the same unit of work and retains existing delete behavior. It does not cascade-soft-delete the Person/Organization profile. Active child rows can therefore remain visible through child list/read paths while the canonical Party root is soft deleted; the active-only audit can count such a child as profile-without-active-root. Child CRUD also retains legacy behavior. The PartyKernel cleanup job is auto-registered and later hard-purges soft-deleted entities; no purge or cleanup behavior was run or broadened here. Treat root/child delete semantics as an explicit follow-up, not as repaired data.

## Reversible remediation procedure (not executed)

1. Run the count-only endpoint per tenant and retain its timestamp, tenant and category totals.
2. For a deeper read-only review, create an owner-approved manifest keyed by encrypted Party ID and anomaly category; keep names/contacts out of routine logs.
3. Verify identity and intended Party.Type from trusted source evidence. Never retype an existing Party or infer a surname.
4. For a verified matching type, propose attaching only the missing matching profile while retaining PartyId. For a mismatch/ambiguous case, preserve both existing records and propose a new correctly typed Party plus explicit consumer-reference mapping.
5. Dry-run and review every affected consumer reference. Apply only in a separately approved, reversible change; do not mass-delete, merge, or repair automatically.

No audit data was read from a tenant database, and no remediation was executed.
