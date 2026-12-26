# ADR — Canonical Person full-name storage for PartyKernel P1

**Status:** Accepted for P1 implementation (2026-10-09)
**Scope:** PartyKernel person names only; does not change CRM, Venue, HRMS, Finance, contacts, or identifiers.

## Context

Party.DisplayName and PartyPerson.FirstName/LastName are the prior persisted fields. The child columns were NOT NULL and length-limited. A one-token name could not be represented faithfully by writing an empty family name on Oracle: Oracle treats empty strings as NULL, so the insert violated the old constraint. Duplicating the full name into both legacy fields or writing a sentinel would fabricate data. This branch adds canonical columns and nullable legacy columns but performs no historical data rewrite.

The approved product requirement is to preserve the entered full name, use it as the initial display name, and make structured name parts optional. The owner delegated the field-placement choice for P1, and Option A below is implemented in this branch. Existing readers retain their legacy projection while new readers prefer the canonical value.

## Option A — Name columns on PartyPerson (selected)

- Add `FullName`, `GivenName`, `MiddleNames`, and `FamilyName` to `PartyPerson`. `FullName` is required by the new create command but nullable in the physical schema while historical rows remain unresolved. The three structured values are optional.
- Keep `Party.DisplayName` as a separate, editable presentation value. On create it defaults to the exact submitted `FullName`; later display-name edits do not overwrite `FullName`.
- Make legacy `FirstName` and `LastName` nullable so a new row need not invent either value. Keep all existing values unchanged and identify them as legacy data; do not copy, split, normalize, or overwrite them.
- On profile reads, return the canonical `FullName` and optional structured values. For historical rows with no `FullName`, retain the existing `DisplayName` as the display projection and indicate that canonical full-name data is unavailable; do not relabel a display value as verified source data.
- This keeps the common profile read to one child row and adds no new table. Alternative names remain a later additive extension.

## Option B — A separate PartyPersonName row

- Add a one-to-one `PartyPersonName` extension keyed by `PartyPersonId`, containing the same `FullName`, `GivenName`, `MiddleNames`, and `FamilyName` fields. The new create operation writes Party, PartyPerson, and PartyPersonName in one transaction. `FullName` is command-required and nullable at the database level only to accommodate historical people that have no extension row.
- Keep `Party.DisplayName` separate and editable with the same default-from-FullName rule. Keep the legacy first/last values unchanged and make those columns nullable for new rows.
- Do not backfill names or create extension rows for old records. Profile reads join the optional extension and return canonical name only when the extension exists.
- This isolates future name variants more cleanly, at the cost of a third write, an additional FK/table/migration in every provider, and an extra read join.

Both options preserve entered Unicode without splitting. For either option, omitted optional values must be SQL `NULL`, never empty-string sentinels (Oracle stores an empty string as `NULL`). Distinct people with the same name remain valid.

## Recommended additive, non-destructive migration plan (PostgreSQL, SQL Server, Oracle)

1. For the selected Option A, generate provider migrations only through `scripe db add-migration ... -m PartyKernel` from the repository root. The migrations add nullable name columns and alter legacy first/last columns to nullable. Do not add defaults, backfill statements, destructive renames, or provider-specific SQL.
2. Review all three generated migrations and snapshots. Apply only to isolated disposable PostgreSQL, SQL Server, and Oracle databases first. Verify existing rows and legacy values are unchanged, then test new Unicode names and omitted optional fields on each provider.
3. Before deployment or write enablement, deploy readers that tolerate historical null canonical names. The new command validates `FullName` as non-empty and stores the exact submitted Unicode. Database nullability remains permissive for old rows; later tightening is a separate gated migration after measured data review.
4. Do not automatically populate `FullName` from `FirstName`/`LastName` or `DisplayName`. Any future backfill requires a separately approved source/provenance rule and a dry-run report. Rollback is application rollback while retaining the additive schema; do not restore NOT NULL on the legacy columns after new rows may contain nulls.

The provider `Down` methods intentionally fail fast. EF's generated reverse alteration added empty-string defaults to make the old columns non-nullable, which would fabricate legacy values and is not portable to Oracle. Retaining the additive columns is the only lossless rollback after new FullName values have been entered.

The separate idempotency receipt table has a required Party FK with cascade solely so a hard purge cannot leave dedupe metadata orphaned. Ordinary deletes remain soft deletes and retain the receipt, matching existing retention semantics; this change does not trigger a purge or expand the set of business rows deleted by a purge.

Party quota usage is held in a tenant-owned PartyKernel row, initialized from the current active Party root count on first use. Subsequent reservation increments are guarded by an EF concurrency token and saved together with the root, subtype, and receipt, so two concurrent requests cannot commit the same final quota slot. Party soft deletion decrements the count in the same save. The additive quota table has no cross-module FK; subscription feature limits remain the source of the maximum. First initialization can leave a zero-change usage row if a later create fails, but no Party, profile, or quota increment is committed by that failure.

**Decision:** Option A is selected for P1. On 2026-10-09, the project owner explicitly delegated the implementation choice with “full authority to make the best”; this records that delegated approval. It meets the approved identity semantics with the smallest schema/read-path change while preserving legacy values. Additive provider migrations are generated in this branch and contain no historical backfill; provider runtime application is still a release gate.

## Verification gate

The schema decision is complete. Before release, review and apply the generated PostgreSQL, SQL Server, and Oracle migrations only to isolated databases, verify existing legacy values remain unchanged, and test new Unicode names with omitted structured values. No guessed split, sentinel, empty-string assumption, or production backfill is permitted.

## Current branch behavior

The atomic Organization and Person paths, immutable Party/type associations, nullable canonical-name schema, and concurrency-safe tenant quota accounting are present. Existing root-only Party and separate profile endpoints remain for compatibility during the P1 transition. Runtime provider migration and HTTP authorization integration are not verified by this local change.

## Compatibility hazards and cutover

- `POST /api/v1/Parties` remains unchanged and still creates a root only. The inspected Venue `CustomerPickerService` already uses the atomic `/people` and `/organizations` endpoints. The Party directory's dedicated create flows do too, but its generic CRUD path still posts to the legacy root endpoint. This work does not close the full-system invariant.
- The generic Party CRUD payload does not provide the canonical Person full name or a distinct Organization legal name; mapping its organization display name into `LegalName` would risk corrupting legal identity. Keep this route compatible until the generic UI path and any external callers have migrated.
- Frontend follow-up: route generic create actions through the typed commands, collect a distinct legal name for Organizations, and always send the required per-intent idempotency key for Person creation. The Venue phone write remains a separate, best-effort contact operation.
- P2 integration work may deprecate/remove root-only creation only after all backend/frontend/external callers are inventoried, migrated, and covered by contract tests. Keep soft-delete and purge policy unchanged; this branch adds no deletion or retention behavior.
