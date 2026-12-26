# Party P1 Frontend handoff

> **Runtime update (2026-10-11):** Real authenticated HTTP against isolated PostgreSQL RUN2 verified typed create/profile/lookup, tenant/FLS/permission behavior, retry/concurrency and immutability. The generic legacy create route still creates a root-only Person. Current contract and browser-owner cutover steps are in `CONTACTS_TO_FRONTEND_LOCAL_TEST_HANDOFF.md`; verification limits are in `CONTACTS_REAL_API_E2E_RESULTS.md`.

## Person create

`POST /api/v1/Parties/people` requires both `parties.create` and `party-people.create`, an authenticated tenant context, enabled `PartyKernel.Enabled`, available `PartyKernel.Parties.MaxPerTenant`, and an `Idempotency-Key` header (1–200 characters).

```http
POST /api/v1/Parties/people
Idempotency-Key: 42e2e567-baa7-41a6-a744-42531803aa9c
X-Request-Timestamp: <Unix epoch milliseconds>
X-Request-Nonce: <fresh UUID per HTTP attempt>
Content-Type: application/json
```

Replay-protection headers are required on all authenticated mutations. On a retry, keep the same idempotency key and payload but send a fresh nonce and current millisecond timestamp.

```json
{
  "fullName": "مريم عبد النور",
  "displayName": "Mariam Abdel Nour",
  "givenName": null,
  "middleNames": null,
  "familyName": null
}
```

`fullName` is preserved as entered. Structured name fields are optional and are not inferred. Success is `201 Created` with `{ "id": "<encrypted-party-id>", "type": "Person", "displayName": "Mariam Abdel Nour", "fullName": "مريم عبد النور", "givenName": null, "middleNames": null, "familyName": null }`; `Location` identifies `GET /api/v1/Parties/{id}/profile`. Repeating the same key and payload returns the same encrypted Party ID.

## Organization create

`POST /api/v1/Parties/organizations` requires both `parties.create` and `party-organizations.create`, the same tenant/feature/quota gates. `Idempotency-Key` is optional for compatibility; when supplied, the receipt replays the Party ID or conflicts on payload mismatch. The receipt migration is applied only to isolated local PostgreSQL RUN2; every other target database must apply its provider migration before callers rely on retry replay.

```json
{
  "legalName": "شركة النور الرياضية ذ.م.م.",
  "displayName": "Al Nour Sports"
}
```

Success is `201 Created` with `{ "id": "<encrypted-party-id>", "type": "Organization", "displayName": "Al Nour Sports", "legalName": "شركة النور الرياضية ذ.م.م." }` and `Location` for the typed profile read. `legalName` is the organization’s legal identity; `displayName` is its user-facing identity.

## Profile read and field permissions

`GET /api/v1/Parties/{encryptedPartyId}/profile` requires `parties.view` plus the matching typed permission (`party-people.view` or `party-organizations.view`) and valid tenant context. It returns the encrypted canonical Party ID, type, display name, and either Person FullName or Organization LegalName. It omits DOB, minor status, contacts, tax identifiers and raw linked IDs. Restricted identity names are masked; an identical display-name alias is suppressed. `GET /api/v1/party-people/{encryptedPersonId}` retains its legacy response contract, including raw `partyId` where the actor's FLS permits it and additive `encryptedPartyId`; CRM must use canonical Party profile/lookup routes instead.

## Error contract

Responses use `{ "statusCode": number, "errorCode": string, "message": string, "errors": [...] }` where applicable. Clients should branch on status and `errorCode`, not message text.

| Status | Cases |
|---|---|
| 400 | ASP.NET request/model binding validation failures, where applicable |
| 401 | Missing authentication or tenant context reported by the command |
| 403 | Missing required permission or disabled `PartyKernel.Enabled` |
| 404 | Invalid/missing encrypted ID, missing identity, or foreign-tenant identity |
| 409 | Person or Organization idempotency key reused with a different request payload |
| 422 | DTO/command validation, missing Person `Idempotency-Key`, quota already full, or concurrent last-slot quota loss |
| 500 | Unexpected persistence/system failure; clients must not retry blindly without an idempotency key |

## Caller cutover

- Current Venue `CustomerPickerService.create()` uses the typed routes. It sends Person FullName and a generated idempotency key when `crypto.randomUUID` exists; update it to always provide a stable request key before relying on Person retry behavior. Its optional phone write is a separate operation and is not covered by Party create atomicity. Venue Organization create provides both legal and display names.
- Party Directory `PartyService.create(data)` still posts generic data to legacy `POST /api/v1/Parties`. `PartyRepository.create(data)` dispatches complete Person/Organization payloads to typed methods but retains a generic fallback. `usePartyViewModel` has no current routed UI imports in source search, but the service and repository APIs remain callable; migrate them before retiring the compatibility route. Require FullName and a stable Person idempotency key, and capture Organization LegalName separately from DisplayName.
- Keep legacy `POST /api/v1/Parties` available during frontend migration. It remains a root-only compatibility exception; do not claim the whole-system typed invariant is closed while it is callable.
- Do not delete a Person/Organization subtype independently. Its typed DELETE endpoint now returns 409 and instructs callers to delete the owning Party root (requiring `parties.delete`).
- Do not send tenant IDs in request bodies. The server derives tenant authority from the authenticated context.
