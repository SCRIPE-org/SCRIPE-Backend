# ADR — Canonical Person full-name storage for PartyKernel P1

**Status:** Decision required before enabling the new atomic Person API  
**Scope:** PartyKernel person names only; does not change CRM, Venue, HRMS, Finance, contacts, or identifiers.

## Context

Party.DisplayName and PartyPerson.FirstName/LastName are the current persisted fields. The child columns are NOT NULL and length-limited. A one-token name cannot be represented faithfully by writing an empty family name on Oracle: Oracle treats empty strings as NULL, so the insert violates the current constraint. Duplicating the full name into both legacy fields or writing a sentinel would fabricate data. No schema migration or data rewrite is included in this branch.

The approved product requirement is to preserve the entered full name, use it as the initial display name, and make structured name parts optional. The exact field placement and the compatibility treatment for existing readers remain open in the approved execution pack.

## Option A — Add a canonical FullName column to PartyPerson

- Add nullable FullName (length compatible with Party display name) and make FirstName/LastName nullable.
- New atomic Person creation writes the exact submitted value to Party.DisplayName and PartyPerson.FullName; structured fields stay null unless supplied.
- Keep existing first/last values untouched. Backfill FullName only for rows where the owner approves a deterministic composition rule; record the source row and rule, and leave ambiguous names unchanged for manual review.
- Update profile projections to prefer PartyPerson.FullName, then fall back to the existing Party display name.
- Cost: duplicates the canonical string and requires read/write synchronization.

## Option B — Use Party.DisplayName as the canonical full name and make structured fields optional

- Treat the existing Party.DisplayName as the source of truth for a person's full name; make PartyPerson.FirstName and PartyPerson.LastName nullable and retain them only for optional structured values.
- New atomic Person creation writes the exact submitted full name to Party.DisplayName; it writes only explicitly supplied structured values to PartyPerson.
- Do not backfill or rewrite existing rows. Keep their display and structured values byte-for-byte as stored; profile reads use Party.DisplayName as the canonical name.
- Cost: callers that assume non-null FirstName/LastName must be audited and updated to tolerate null before rollout.

## Decision gate

Choose one option before adding the Person endpoint and its provider migrations. The chosen change must be generated with the sanctioned scripe db add-migration ... -m PartyKernel workflow, reviewed for PostgreSQL, SQL Server, and Oracle, and tested against existing and newly created Person rows. No guessed split, sentinel, empty-string assumption, or production backfill is permitted.

## Current branch behavior

The atomic Organization path and immutable Party/type associations are independent and can proceed. The Person endpoint is withheld until this decision and migrations can be validated on all supported providers. Existing root-only Party and separate profile endpoints remain for compatibility during the P1 transition.
