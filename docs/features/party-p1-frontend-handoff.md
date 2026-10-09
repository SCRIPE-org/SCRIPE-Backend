# PartyKernel P1 Frontend Handoff

**Status:** Organization and atomic Person contracts implemented locally; additive migrations generated for SQL Server, Oracle, and PostgreSQL. No Frontend changes are included here. Provider database rollout and HTTP authorization integration remain release checks.

## Verified backend contracts

### Create Organization

`POST /api/v1/Parties/organizations`

```json
{
  "legalName": "Northstar Sports LLC",
  "displayName": "Northstar"
}
```

`displayName` is optional; if omitted or blank, the backend uses `legalName`. Legal and display identity remain distinct.

Success is `201 Created`. The returned `id` is the encrypted canonical Party ID and is the only identifier the client should retain or pass back.

```json
{
  "id": "<encrypted-party-id>",
  "type": "Organization",
  "displayName": "Northstar",
  "legalName": "Northstar Sports LLC"
}
```

The request validator requires a non-empty `legalName` (maximum 300 characters); `displayName` may be omitted and is limited to 300 characters.

### Read typed profile

`GET /api/v1/Parties/{encryptedPartyId}/profile`

```json
{
  "id": "<encrypted-party-id>",
  "type": "Organization",
  "displayName": "Northstar",
  "fullName": null,
  "legalName": "Northstar Sports LLC"
}
```

The route requires `parties.view`. The query uses no-tracking, current tenant-scoped repositories, returns NotFound for a foreign tenant ID, and projects the display name plus canonical Person name or Organization legal name. It excludes date of birth, minor status, and tax identifier. Do not send or derive a raw GUID in the UI.

For a new Person, the profile is:

```json
{
  "id": "<encrypted-party-id>",
  "type": "Person",
  "displayName": "محمد",
  "fullName": "محمد",
  "legalName": null
}
```

Historical Person rows without canonical `FullName` return `fullName: null`; `displayName` remains available as the existing presentation value.

### Read-only integrity audit

`GET /api/v1/Parties/integrity-audit` requires `parties.view`. It takes no tenant identifier from the request; the tenant comes from the authenticated current-user context. It returns aggregate counts only, with no IDs or PII:

```json
{
  "personPartiesWithoutMatchingProfile": 0,
  "organizationPartiesWithoutMatchingProfile": 0,
  "personProfilesWithoutMatchingParty": 0,
  "organizationProfilesWithoutMatchingParty": 0,
  "mismatchedPersonProfiles": 0,
  "mismatchedOrganizationProfiles": 0,
  "partiesWithBothProfiles": 0,
  "tenantOwnershipMismatches": 0
}
```

Counts cover active rows only and can overlap across categories. The query explicitly constrains results to the current tenant; it reads related tenant-mismatch rows only to calculate aggregate counts. It performs no writes. Counts are separate read queries, so concurrent creates may make the categories non-snapshot-consistent; use them as a reconciliation signal and rerun after writes settle before approving remediation. The handler has relational SQLite coverage, but this endpoint has not yet been run against a configured tenant database.

### Error contract

Endpoints using the shared Result mapper return `{ "statusCode", "errorCode", "message", "errors" }`. Status mappings are validation `422`, not found `404`, conflict `409`, unauthenticated or missing tenant context `401`, and forbidden permission/feature `403`. Do not parse human-readable `message` text for UI branching; use `errorCode` and the HTTP status.

Organization create requires the `parties.create` and `party-organizations.create` route permissions and the `PartyKernel.Enabled` feature. The handler gets tenant ownership from the authenticated current-user context; `TenantId` is not a request field. The tenant quota key is `PartyKernel.Parties.MaxPerTenant`.

## Create Person

`POST /api/v1/Parties/people`

```json
{
  "fullName": "محمد",
  "displayName": "محمد",
  "givenName": null,
  "middleNames": null,
  "familyName": null
}
```

Send a required `Idempotency-Key` header (1–200 characters). `fullName` is required, preserved exactly as entered, accepts one-token Unicode names, and is limited to 300 characters. Structured parts are optional (`givenName`/`familyName` up to 150 and `middleNames` up to 300) and are never inferred. Omitted or whitespace-only structured values are stored as SQL `NULL`. `displayName` is optional, editable, limited to 300 characters, and defaults to `fullName` when omitted or blank. No contact data is part of this atomic boundary.

The route requires `parties.create`, `party-people.create`, and feature `PartyKernel.Enabled`. Tenant comes from the authenticated current-user context; there is no tenant request field. The count is checked against `PartyKernel.Parties.MaxPerTenant`. Retry the same key and payload after a lost response; it returns the same encrypted canonical Party ID. Reusing the key with a different payload returns 409.

The effective limit comes from `PartyKernel.Parties.MaxPerTenant`. PartyKernel initializes a local usage row from the existing active Party count on first create, then commits its concurrency-checked increment in the same database transaction as Party + profile + receipt. The legacy root create is included. Concurrent requests that contend for the last slot cannot both commit; the losing EF concurrency conflict maps to HTTP 409 and may be retried. Soft deletion releases one slot in the same save. The three provider migrations create the usage table; apply them only after isolated-provider validation.

```json
{
  "id": "<encrypted-party-id>",
  "type": "Person",
  "displayName": "محمد",
  "fullName": "محمد",
  "givenName": null,
  "middleNames": null,
  "familyName": null
}
```

Success is `201 Created`, with `Location` pointing to `GET /api/v1/Parties/{encryptedPartyId}/profile`. Same-key replay returns the same Party ID. Validation errors are 422; authentication/tenant errors 401; missing permission or disabled feature 403; key reuse with different payload 409; foreign-tenant profile reads are indistinguishable from missing IDs (404). Error body is `{ "statusCode", "errorCode", "message", "errors" }`; branch on HTTP status and `errorCode`, not `message`.

### Safe Party Person picker contract

The existing generic entity lookup provides a tenant-scoped name picker without adding a Party-specific search API:

`GET /api/v1/entity-lookup/party.person?search=محمد&page=1&pageSize=20`

The route requires authentication and the host's admin gate. The registry then requires the target type's `party-people.view` permission and resolves the caller's authorized tenant scope. The provider uses the tenant-filtered PartyPerson repository, searches canonical `FullName` with legacy first/last fallback, and caps pages at 100. Results contain encrypted `id`, `displayName`, `secondary` (always null for Person), and `isActive`; DOB, minor status, tax data, contacts, and structured name parts are excluded. The companion resolve route is `GET /api/v1/entity-lookup/party.person/{encryptedId}` and applies the same permission/scope checks. Missing, deleted, and out-of-scope IDs resolve as NotFound; malformed encrypted IDs return 400. This contract is for name selection only, not a global CRM search endpoint.

## Consumer cutover

The inspected Venue `CustomerPickerService.create(displayName, type)` already calls `/api/v1/Parties/people` or `/api/v1/Parties/organizations`; Person creation sends an `Idempotency-Key` when `crypto.randomUUID` is available, and both paths consume the returned encrypted Party ID. Its optional phone write remains a separate, best-effort contact operation. No Venue or frontend source changes are part of this backend work.

The Party directory's dedicated Person and Organization create flows also use those typed routes. However, the generic Party CRUD path (`usePartyViewModel` → `PartyRepository.create` → `PartyService.create`) still posts arbitrary Party payloads to `POST /api/v1/Parties`. That backend endpoint remains compatible and can still create a root without a subtype. Organization requests on that legacy shape also lack a distinct `legalName`, so silently deriving legal identity from `displayName` would be incorrect. This generic CRUD path and any external/unknown clients are the remaining cutover blockers. Keep the legacy route available while those callers migrate; do not claim the system-wide typed-identity invariant is closed.

Frontend follow-up: route generic create actions through the typed Person/Organization create methods, obtain a distinct organization legal name when creating an Organization, send a required idempotency key for Person creation on every supported browser, and preserve the encrypted ID response contract. P2 integration should inventory telemetry and external clients, add typed-route contract coverage, then retire legacy root-only creation only after the generic path and every supported client have migrated. Keep reservation, booking, pricing, soft-delete, and purge behavior unchanged.

## Data integrity audit and remediation

The endpoint reports active Person roots without a matching Person profile; Organization roots without a matching Organization profile; profiles with no same-tenant root of the expected type; roots with both profile types; and tenant ownership mismatches. It does not inspect soft-deleted records; any broader historical audit should include those as a separately labeled population and must make no writes. The endpoint intentionally returns counts only; a privileged operator-side reconciliation may use encrypted Party IDs, never names or contacts.

Reconcile by category using a dry-run manifest and owner review. For a root whose immutable type is correct and whose identity can be recovered from trusted source data, attach only the matching profile without changing PartyId. For a type mismatch or ambiguous identity, preserve the existing record and references, propose a new correctly typed Party plus an explicit consumer-reference mapping, and require separate approval before applying it. Do not retype, merge, hard-delete, or mass-repair. Roll back by reversing only the approved consumer mapping while retaining historical Party/profile rows.

The report has not been run against a configured tenant database in this local task. This section is an operational plan, not evidence of production data counts or repaired records.
