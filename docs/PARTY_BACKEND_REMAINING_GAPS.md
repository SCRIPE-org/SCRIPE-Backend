# PartyKernel backend remaining gaps and handoff

## Fixed / verified in current local P1 source

- Atomic typed Person and Organization create routes and canonical profile query.
- Person raw FullName plus optional structured names; existing legacy FirstName/LastName columns are retained without guessed backfill. Party DisplayName is separate; Organization LegalName remains separate.
- Immutable Party.Type and subtype PartyId on ordinary update paths; matching type/tenant checks and unique PartyId indexes.
- Tenant-derived ownership, feature/limit enforcement, per-user endpoint throttling, encrypted canonical Party ID and tenant-scoped Person idempotency.
- Read-only aggregate integrity endpoint, scoped PartyReader and minimal person lookup projection.
- SQLite relational rollback, tenant isolation, profile, quota and idempotency tests; full solution CLI build and targeted auth/API tests pass.

## Open backend gaps

| Priority | Gap | Safe next action |
|---|---|---|
| P1 cutover | Legacy `POST /api/v1/Parties` can still create a root without a subtype. Party Directory generic create still calls it. | Migrate generic create to typed flow and preserve a distinct Organization LegalName. Inventory external consumers and usage telemetry before route retirement. No mass repair. |
| P1 retry | Organization has no idempotency key/receipt. Venue Organization retry may duplicate; Venue Person key generation is optional on browsers without `crypto.randomUUID`, but backend requires a key. | Define a cross-kind durable receipt contract and schema/migration in a separately authorized DB change; make all consumers generate stable required keys. |
| P1 error | Quota last-slot concurrency loser gets EF concurrency exception. Test proves only one commit, not a clean quota Result/API error. | Add safe retry/error mapping at a layer that can identify the usage-row conflict without importing EF persistence concerns into Application. Add handler/API concurrency test. |
| P1 deletion | Root delete does not soft-delete its subtype; subtype deletion can leave root without a profile; cleanup later hard-purges. | Decide aggregate deletion semantics and test quota, audit, cross-module references, restore and purge before changing behavior. This closeout deliberately leaves deletion unchanged. |
| Security contract | Legacy PartyPerson detail exposes raw PartyId GUID plus DOB/minor fields under `party-people.view`; successful FLS/read-field projection is not certified by the current HTTP tests. | Inspect actual production response projection/permission cache behavior; introduce an additive encrypted PartyId response contract with consumer migration before removing raw field. |
| Provider runtime | Three-provider migration files/snapshots are present; current owner says migrations are applied. No database runtime validation was performed in this task. | Validate on isolated PostgreSQL, SQL Server and Oracle databases in a separate approved verification run; do not use shared/prod connection strings. |
| Data baseline | No configured tenant integrity audit was run and no historical anomaly counts are known. | Run count-only audit in an explicitly safe tenant environment, then produce a reviewed dry-run manifest. |
| Search contract | Current Party list search is not a purpose-aware Party/CRM/contact resolver. Lookup `party.person` is bounded and permission-scoped, but not cross-kind/contact search. | P2 ADR and a tenant-scoped, purpose-aware API contract that defines permitted fields, permissions and encrypted IDs before implementation. No fuzzy search in P1. |

## Antigravity / frontend cutover contract

**Person create** — `POST /api/v1/Parties/people`, authentication plus `parties.create` and `party-people.create`, enabled `PartyKernel.Enabled`, current tenant context and available quota. `Idempotency-Key` is required.

```json
{
  "fullName": "مريم عبد النور",
  "displayName": "Mariam Abdel Nour",
  "givenName": null,
  "middleNames": null,
  "familyName": null
}
```

The command preserves `fullName` exactly and does not derive structured components. Success is HTTP 201 with `{ "id": "<encrypted-party-id>", "type": "Person", "displayName": "Mariam Abdel Nour", "fullName": "مريم عبد النور", "givenName": null, "middleNames": null, "familyName": null }`. Profile read is `GET /api/v1/Parties/{id}/profile`, requires `parties.view`, and returns `{ "id": "<encrypted-party-id>", "type": "Person", "displayName": "Mariam Abdel Nour", "fullName": "مريم عبد النور", "legalName": null }`.

**Organization create** — `POST /api/v1/Parties/organizations`, authentication plus `parties.create` and `party-organizations.create`, enabled `PartyKernel.Enabled`, current tenant context and available quota. Current request has no idempotency key.

```json
{ "legalName": "Northstar Legal LLC", "displayName": "Northstar" }
```

Success is HTTP 201 with `{ "id": "<encrypted-party-id>", "type": "Organization", "displayName": "Northstar", "legalName": "Northstar Legal LLC" }`. Profile read returns `{ "id": "<encrypted-party-id>", "type": "Organization", "displayName": "Northstar", "fullName": null, "legalName": "Northstar Legal LLC" }`.

**Errors:** FluentValidation returns the API's standard structured validation response (400); absent/invalid tenant is an authorization/result error; permission refusal is 403; feature refusal is 403; cross-tenant or malformed encrypted ID is NotFound; quota exhaustion is `ErrorCodes.QuotaExceeded` on the normal quota check. A concurrent quota revision conflict may currently escape as an EF concurrency error and is not guaranteed to have the same quota response. Person reuse of the same key with changed payload returns a conflict (`ErrorCodes.AlreadyExists`); exact replay returns the original ID.

### Concrete consumer tasks

1. Remove Party Directory generic writes to `PARTY_ENDPOINTS.CREATE`; branch by selected type and call `createPerson` or `createOrganization`.
2. Ensure Organization UI collects LegalName separately from editable DisplayName.
3. Generate and persist/reuse a Person idempotency key for every retry-capable client. Remove Venue's optional-key fallback before API contract adoption.
4. Do not send tenant ID in request authority; the backend derives it from authenticated context.
5. Keep phone/contact creation separate and optional until the contact endpoint has an explicitly approved atomicity contract. Do not report a failed phone write as failed identity create.
6. Use the profile route for the canonical encrypted Party ID/type/name view. Do not use legacy Person detail `PartyId` raw GUID as canonical identity.
7. Leave `POST /api/v1/Parties` in place during migration; do not advertise system-wide invariant closure until all callers, including unknown clients, are cut over.

No CRM module or frontend source was changed in this closeout. All reports are local and uncommitted.
