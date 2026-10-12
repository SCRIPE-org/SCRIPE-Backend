# Party P1 backend integrity follow-up

> **Execution update (2026-10-11):** This report records the earlier source-only checkpoint. The later authorized local continuation added Organization create receipts and the PostgreSQL/SQL Server/Oracle migration files, then verified authenticated persisted HTTP behavior on isolated PostgreSQL `SCRIPE_PARTY_E2E_20261011_RUN2`. Its current pass/fail/NOT_RUN matrix is in `CONTACTS_REAL_API_E2E_RESULTS.md`; do not use the older scope/build/database statements below as current status.

## Scope and pre-existing state

This is a local, uncommitted follow-up on `codex/partykernel-p1-atomic-identity-2026-10-08`, starting at `50a906470819aab9d034be80e799694c971dc83a`. The checkout already had 105 modified/untracked entries at the start of this turn, including the earlier PartyKernel P1 implementation and unrelated Identity/Integrations edits. Those changes were preserved. No remote Git operation, branch switch, commit, schema migration, seeder, or database connection was used.

## Compatibility hazards identified

- The generic Party Directory `PartyService.create()` still posts a caller-provided body to `POST /api/v1/Parties`. That legacy path remains root-only and can create an active Party without a matching subtype.
- Current Venue `CustomerPickerService.create()` posts to the typed Person or Organization route. Person supplies an idempotency key only when `crypto.randomUUID` is available; otherwise the required header is absent and the API returns validation failure. Organization has no idempotency contract yet.
- `PartyPersonResponse.partyId` is a raw Guid retained for compatibility. The DTO now also returns `encryptedPartyId`; callers should move to that field. Configured field restrictions can mask legacy `partyId`, DOB and minor status. Empty/no restriction configuration does not mask them automatically.
- Organization create still has no durable idempotency receipt. Adding one needs an approved schema design and provider migrations; it was not added here.

## Changes made

- `IPartyKernelUnitOfWork` now exposes a Party-create-specific provider-neutral save outcome. `PartyKernelUnitOfWork` returns `QuotaChangedConcurrently` only when every conflicting EF entry is `PartyTenantUsage`. Any unrelated or mixed `DbUpdateConcurrencyException` remains an exception. EF types stay in Infrastructure.
- Person, Organization, and legacy root create handlers map the concurrent quota loss to the existing `QuotaExceeded` validation error. Person checks its durable idempotency receipt after a quota conflict so a same-key winner replays even if it consumed the last slot. Different payload with the same key remains a 409 conflict.
- Person and Organization repositories require an active Party parent across ID, Party-ID, paged, generic collection, predicate, and specification read paths. Soft deletion still affects only the root; child data and audit history remain intact, and restoring the root makes its profile visible again.
- Person detail now includes additive `encryptedPartyId`, produced through the existing `SecureIdMapper`. Legacy raw `partyId` and existing DOB/minor fields remain for compatibility and are subject to configured FLS.
- SQLite relational coverage now verifies quota conflict translation and rollback, unrelated concurrency propagation, same-key replay at full quota, and Person/Organization visibility after root soft-delete and restore.
- API integration coverage now exercises anonymous/permission denials, unrestricted and restricted Person detail responses, foreign-tenant NotFound mapping, encrypted Party ID, and the safe profile through the real host pipeline. The prior 404 came from using `/PartyPeople/`; the app-wide route token transformer serves `/party-people/`. The controller FLS resource is explicitly aligned with the permission key.
- Independent Person/Organization subtype DELETE now returns a conflict and does not mutate the child; retiring the identity must go through the Party root so an active root cannot lose its required profile. Root deletion hides the retained child and releases tenant quota once; repeated delete returns NotFound.

## Atomicity and persistence

The typed create handlers stage Party, subtype, Person receipt (Person only), and quota counter mutation on repositories backed by one scoped `PartyKernelDbContext`. They call one Party-specific UoW save. EF Core wraps a relational `SaveChangesAsync` in its transaction; a failure during the save rolls back every insert/update in that save. The quota concurrency outcome is returned only after EF reports a failed transaction, so the handler returns a normal `Result` and the request scope discards the failed tracked entities. The usage counter's initial baseline row can be initialized separately at zero, but no Party or subtype is committed by that initialization.

This follow-up did not change the persistent model or generate/apply a migration. The preserved local P1 baseline already contains additive PartyPerson name, idempotency receipt, and tenant-quota model/snapshot/migration artifacts (documented in the accepted name ADR); those files remain local and uncommitted. No PostgreSQL, SQL Server, Oracle, or SQLite database was opened, and no provider runtime migration was attempted.

## Final local state

At final verification the local branch remained at `50a906470819aab9d034be80e799694c971dc83a`; all 116 working-tree entries were unstaged and uncommitted. That count includes the earlier Party P1 change set and pre-existing unrelated Identity/Integrations work; the follow-up preserved them. `git diff --check` reported no whitespace errors (only Git's LF-to-CRLF normalization warnings for tracked files).

## Remaining system-wide invariant gap

Legacy `POST /api/v1/Parties` is intentionally retained. It creates only the Party root, so the global invariant “every active Party has exactly one matching subtype” remains open for writes through that route. Current source caller inventory found the Party Directory generic create method as a caller. Venue Quick Create currently uses typed routes. Do not retire the legacy route until all generic and external callers have moved and route usage has been observed.

Suggested cutover: Frontend P1 changes generic Party create to branch on Person/Organization, sends required Person idempotency key, and passes Organization legal name separately; integration P2 monitors legacy route use and then deprecates it after callers and historical orphan handling are covered.
