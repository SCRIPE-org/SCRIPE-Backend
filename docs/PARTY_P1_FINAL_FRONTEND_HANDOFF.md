# Party P1 Frontend handoff

## Person create

`POST /api/v1/Parties/people` requires both `parties.create` and `party-people.create`, an authenticated tenant context, enabled `PartyKernel.Enabled`, available `PartyKernel.Parties.MaxPerTenant`, and an `Idempotency-Key` header (1–200 characters).

```http
POST /api/v1/Parties/people
Idempotency-Key: 42e2e567-baa7-41a6-a744-42531803aa9c
Content-Type: application/json
```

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

`POST /api/v1/Parties/organizations` requires both `parties.create` and `party-organizations.create`, the same tenant/feature/quota gates. Organization does not yet have durable idempotency; callers should prevent duplicate submissions client-side until that contract is approved.

```json
{
  "legalName": "شركة النور الرياضية ذ.م.م.",
  "displayName": "Al Nour Sports"
}
```

Success is `201 Created` with `{ "id": "<encrypted-party-id>", "type": "Organization", "displayName": "Al Nour Sports", "legalName": "شركة النور الرياضية ذ.م.م." }` and `Location` for the typed profile read. `legalName` is the organization’s legal identity; `displayName` is its user-facing identity.

## Profile read and field permissions

`GET /api/v1/Parties/{encryptedPartyId}/profile` requires `parties.view` and returns the encrypted canonical Party ID, type, display name, and either Person FullName or Organization LegalName. It deliberately omits DOB, minor status and other sensitive person facts. `GET /api/v1/PartyPeople/{encryptedPersonId}` requires `party-people.view`; its compatible response now includes both legacy `partyId` and additive `encryptedPartyId`. The raw property remains until consumers are inventoried and migrated. Field restrictions named `PartyId`, `DateOfBirth`, and `IsMinor` are removed from JSON when configured for resource `partypeople`; assign those restrictions for roles that must not see the values.

## Error contract

Responses use `{ "statusCode": number, "errorCode": string, "message": string, "errors": [...] }` where applicable. Clients should branch on status and `errorCode`, not message text.

| Status | Cases |
|---|---|
| 400 | ASP.NET request/model binding validation failures, where applicable |
| 401 | Missing authentication or tenant context reported by the command |
| 403 | Missing required permission or disabled `PartyKernel.Enabled` |
| 404 | Invalid/missing encrypted ID, missing identity, or foreign-tenant identity |
| 409 | Person idempotency key reused with a different request payload |
| 422 | DTO/command validation, missing Person `Idempotency-Key`, quota already full, or concurrent last-slot quota loss |
| 500 | Unexpected persistence/system failure; clients must not retry blindly without an idempotency key |

## Caller cutover

- Current Venue `CustomerPickerService.create()` uses the typed routes. It sends Person FullName and a generated idempotency key when `crypto.randomUUID` exists; update it to always provide a stable request key before relying on Person retry behavior. Its optional phone write is a separate operation and is not covered by Party create atomicity. Venue Organization create provides both legal and display names.
- Party Directory `PartyService.create(data)` still posts generic data to legacy `POST /api/v1/Parties`. Replace the generic create form with explicit Person/Organization typed commands; require FullName and a client-generated Person idempotency key, and capture Organization LegalName separately from DisplayName.
- Keep legacy `POST /api/v1/Parties` available during frontend migration. It remains a root-only compatibility exception; do not claim the whole-system typed invariant is closed while it is callable.
- Do not send tenant IDs in request bodies. The server derives tenant authority from the authenticated context.
