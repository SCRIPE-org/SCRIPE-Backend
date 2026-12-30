# Oracle Upgrade Runbook — `PARTYKERNEL` → `CONTACTS` (`OR-A2` / `SCRIPE-863`)

## Identify the migration chain before proceeding

**Stop if the assembly, database history or target is uncertain.** Record the database and pluggable database (PDB), migration assembly, applied migration IDs and visible owners. Preserve the current catalog and history. This document grants no permission to deploy, change privileges, remove policies, edit history or drop objects.

### Fresh development database only

Use the [Oracle Contacts Init migration](../../src/Modules/Contacts/Contacts.Infrastructure/Migrations/Oracle/20261227143018_Init.cs) (`20261227143018_Init`) only for a verified empty Contacts target in an isolated development database reserved for synthetic data. Verify complete source and target catalog visibility and the Virtual Private Database (VPD) policy inventory independently. Keep concurrent writers and schema changes excluded throughout the checks and DDL. The guard queries alone cannot establish those conditions.

- **Up** checks before creating the schema or tables. `ORA-20201` means `ALL_USERS` lists the `PARTYKERNEL` owner, `ALL_OBJECTS` lists any object under that owner, or an object in `CONTACTS` matches one of the 15 planned table names. Even an empty visible source owner blocks installation.
- **Down** checks all 15 tables before the first drop. `ORA-20202` means `ALL_TABLES` does not expose all 15 distinct names, `ALL_POLICIES` lists any policy on those tables (including disabled policies), or at least one table contains a row. Zero recent writes does not prove the tables are empty. Passing these checks does not authorize rollback.
- **On refusal or partial DDL**, stop and preserve the error, catalog and history for review. Never clear data, remove an owner or policy, or mark a migration applied to bypass a guard. Use a separately verified fresh target for a new rehearsal. Any retained data requires a reviewed recovery or upgrade procedure for its exact chain.

### Historical retained chain only

Sections 1 through 4 below preserve the original `OR-A2` procedure for `20261226000110_InitialContacts` and the six companion migrations listed in step 6. Confirm the matching historical release and its separate cutover authorization before using that procedure. Its founder decision applies only to that lineage.

**Do not apply the historical cutover, history reconciliation or rollback steps to the development Init chain.** The two migration IDs are not interchangeable. A remapped schema with a retained source owner still triggers the Init guard. No retained-data transition to Init is defined here.

---

> **Decision Reference:** Founder-approved **`OR-A2` / `D-ORA-COUNT`** (`ADR-P03-02`, `BE-043` lineage baseline `Contacts: { SqlServer: 5, PostgreSql: 5, Oracle: 0 }`).  
> **Safety Classification:** Production DBA maintenance window (`DESTRUCTIVE`-adjacent cutover; **never** drop `PARTYKERNEL` schema/user during cutover — `D-DROP-SCHEMA`).

---

## 1. Why Oracle Uses `OR-A2` Instead of In-Place `RENAME`

Oracle Database cannot execute `ALTER TABLE ... RENAME SCHEMA` or move tables across schemas in place. Rather than carrying a dead 5-migration `PARTYKERNEL` EF history onto clean installs, Oracle ships:

1. **Clean installs:** Single baseline migration `20261226000110_InitialContacts` creating all 15 `UPPER_SNAKE_CASE` tables directly in `CONTACTS`. It fails closed with **`ORA-20201`** if `PARTYKERNEL.PARTIES` already exists without `CONTACTS.CONTACTS` (preventing accidental blank shadow-schema creation on an un-remapped database).
2. **Upgrades from `PARTYKERNEL`:** Offline `expdp`/`impdp REMAP_SCHEMA=PARTYKERNEL:CONTACTS` followed by DBA object renames covering all 9 tables (including quoted mixed-case `"PartyLookupSearchTerms"`), 12 columns, 9 PK constraints + 9 PK backing unique indexes, 11 FK constraints, 1 check constraint, and 21 non-PK indexes, then reconciling `__EFMigrationsHistory`.

---

## 2. Preconditions

- Maintenance window active; application API and background workers scaled to `0`.
- Oracle DBA session has `EXEMPT ACCESS POLICY`, `DATAPUMP_EXP_FULL_DATABASE` / `DATAPUMP_IMP_FULL_DATABASE` (or schema-level Data Pump grants), and binary session parameters:
  ```sql
  ALTER SESSION SET NLS_COMP = 'BINARY';
  ALTER SESSION SET NLS_SORT = 'BINARY';
  ```
- Target user `CONTACTS` is pre-provisioned with matching tablespace quotas and **0** existing tables (`SELECT COUNT(*) FROM ALL_TABLES WHERE OWNER = 'CONTACTS'` returns `0`).
- Data Pump directory object (`DATA_PUMP_DIR` or approved encrypted NFS directory) has verified free space >= `2.5 ×` size of `PARTYKERNEL` segments.
- Capture a pre-cutover `FLASHBACK_SCN`:
  ```sql
  SELECT CURRENT_SCN FROM V$DATABASE;
  ```
  Record `<CUTOVER_SCN>` in the change ticket.
- Verify no active application sessions hold locks in `PARTYKERNEL`:
  ```sql
  SELECT SID, SERIAL#, USERNAME, PROGRAM
  FROM V$SESSION
  WHERE SCHEMANAME = 'PARTYKERNEL' AND STATUS = 'ACTIVE';
  ```
- Snapshot row counts and checksums for all 15 `PARTYKERNEL` tables (save output to change ticket).

---

## 3. Cutover Execution Sequence

### Step 1 — Remove VPD Policies on `PARTYKERNEL` (Dynamic, Quotes Mixed-Case Tables)
Drop all VPD policies owned by `PARTYKERNEL` via `ALL_POLICIES` **without** filtering `ENABLE = 'YES'` (so disabled VPD policies do not survive export or block DDL), quoting `OBJECT_NAME` explicitly so mixed-case `"PartyLookupSearchTerms"` does not raise `ORA-20404` / `ORA-28104`:
```sql
BEGIN
  FOR p IN (
    SELECT OBJECT_OWNER, OBJECT_NAME, POLICY_NAME
    FROM ALL_POLICIES
    WHERE OBJECT_OWNER = 'PARTYKERNEL'
  ) LOOP
    DBMS_RLS.DROP_POLICY(
      object_schema => p.OBJECT_OWNER,
      object_name   => '"' || p.OBJECT_NAME || '"',
      policy_name   => p.POLICY_NAME
    );
  END LOOP;
END;
/
```
- Confirm: `SELECT COUNT(*) FROM ALL_POLICIES WHERE OBJECT_OWNER = 'PARTYKERNEL';` returns `0`.

### Step 2 — Consistent Data Pump Export (`expdp`)
```bash
expdp "'/ as sysdba'" \
  DIRECTORY=DATA_PUMP_DIR \
  DUMPFILE=contacts_partykernel_remap_%U.dmp \
  LOGFILE=exp_partykernel.log \
  SCHEMAS=PARTYKERNEL \
  FLASHBACK_SCN=<CUTOVER_SCN> \
  PARALLEL=2 \
  EXCLUDE=STATISTICS
```
Verify `exp_partykernel.log` completes with `successfully completed` and zero `ORA-` errors.

### Step 3 — Remap Import into `CONTACTS` (`impdp`)
```bash
impdp "'/ as sysdba'" \
  DIRECTORY=DATA_PUMP_DIR \
  DUMPFILE=contacts_partykernel_remap_%U.dmp \
  LOGFILE=imp_contacts.log \
  REMAP_SCHEMA=PARTYKERNEL:CONTACTS \
  EXCLUDE=STATISTICS
```
Verify `imp_contacts.log` completes cleanly and `CONTACTS` contains all 15 tables (including quoted `"PartyLookupSearchTerms"`).

### Step 4 — Rename Tables, Columns, PKs, PK Backing Indexes, FKs, CK, and Non-PK Indexes
As DBA with `NLS_COMP='BINARY'` and `NLS_SORT='BINARY'`, execute in-place DDL renames in `CONTACTS` matching the target names defined in `20261226000110_InitialContacts.cs` / `OracleContactsDbContextModelSnapshot.cs`:
- **9 Tables:** `PARTIES` → `CONTACTS`, `PARTY_ORGANIZATIONS` → `ORGANIZATION_PROFILES`, `PARTY_ORGANIZATION_CREATE_RECEIPTS` → `ORGANIZATION_PROFILE_CREATE_RECEIPTS`, `PARTY_PEOPLE` → `PERSON_PROFILES`, `PARTY_PERSON_CREATE_RECEIPTS` → `PERSON_PROFILE_CREATE_RECEIPTS`, `PARTY_RELATIONSHIPS` → `CONTACT_RELATIONSHIPS`, `PARTY_ROLES` → `CONTACT_ROLES`, `PARTY_TENANT_USAGES` → `CONTACT_TENANT_USAGES`, and quoted `"PartyLookupSearchTerms"` → `CONTACT_LOOKUP_SEARCH_TERMS`.
- **12 Columns:** `PARTY_ID` → `CONTACT_ID` (`CONTACT_POINTS`, `ORGANIZATION_PROFILES`, `ORGANIZATION_PROFILE_CREATE_RECEIPTS`, `PERSON_PROFILES`, `PERSON_PROFILE_CREATE_RECEIPTS`, `CONTACT_ROLES`, `CONTACT_LOOKUP_SEARCH_TERMS`), `PARTY_TYPE` → `CONTACT_TYPE` (`CONTACT_LOOKUP_SEARCH_TERMS`), `PRIMARY_PARTY_ID` / `DUPLICATE_PARTY_ID` → `PRIMARY_CONTACT_ID` / `DUPLICATE_CONTACT_ID` (`MERGE_CANDIDATES`), `SOURCE_PARTY_ID` / `TARGET_PARTY_ID` → `SOURCE_CONTACT_ID` / `TARGET_CONTACT_ID` (`CONTACT_RELATIONSHIPS`).
- **Constraints & Indexes:** Rename the 9 `PK_*` constraints **and** their 9 `PK_*` backing unique indexes, the 11 `FK_*` constraints, `CK_PARTY_TENANT_USAGES_USED_NONNEGATIVE` → `CK_CONTACT_TENANT_USAGES_USED_NONNEGATIVE` (`USED >= 0`), and the 21 non-PK indexes (`IX_*`).
- Verify **zero** invalid objects or unusable indexes remain in `CONTACTS`.

### Step 5 — Parity Verification
Compare `CONTACTS` against the pre-cutover `PARTYKERNEL` snapshot and verify:
- Table count = `15` (exact expected `UPPER_SNAKE_CASE` names; `0` mixed-case tables remaining).
- Row counts match pre-cutover `PARTYKERNEL` snapshot **100%** across all 15 tables.
- PK count = `15`, FK count = `12` (`8` CASCADE, `4` NO ACTION/RESTRICT), Index count = `27` (`10` unique + `17` non-unique; all 9 `PK_*` backing indexes renamed), Check constraint count = `1` (`USED >= 0`).
- Zero `PARTY_*` leftover identifiers in `ALL_OBJECTS` / `ALL_CONSTRAINTS` / `ALL_INDEXES` for `CONTACTS`.
- Run `DBMS_STATS.GATHER_SCHEMA_STATS('CONTACTS')`.

### Step 6 — Reconcile `__EFMigrationsHistory` & Run Companion Migrations
1. Update `CONTACTS."__EFMigrationsHistory"` (or shared history table if `Single` mode uses `CORE."__EFMigrationsHistory"` — adjust table owner per deployment mode):
   - Delete the 5 legacy `PartyKernel` migration IDs.
   - Insert baseline `20261226000110_InitialContacts` (`ProductVersion = '10.0.15'`).
   - Confirm `Contacts` EF migration run becomes a no-op (no `-20201` error, no DDL re-run).
2. Run companion module migrations (with `EXEMPT ACCESS POLICY` and binary NLS):
   - `Identity`: `20261226000210_PreserveContactsIdentityGrants`
   - `Entitlements`: `20261226000310_PreserveContactsEntitlements`
   - `CustomFields`: `20261226000410_PreserveContactsCustomFieldsKeys`
   - `Media`: `20261226000510_PreserveContactsMediaKeys`
   - `Compliance`: `20261226000610_PreserveContactsComplianceKeys`
   - `WorkManagement`: `20261226000710_PreserveContactsWorkManagementKeys`
3. Verify `Finance` audit query returns `0` `party.%` rows.
4. Keep `IDENTITY.AUDIT_LOGS.MODULE_TAG = 'PartyKernel'` untouched (`D-XMOD`).

### Step 7 — Enforce Oracle VPD / RLS & Validate
1. Run:
   ```bash
   scripe db rls apply -m Contacts --mode enforce -e <env> --confirm
   scripe db rls verify -m Contacts -e <env> --json
   ```
   (And re-apply/verify RLS on companion modules if lowered for migration.)
2. Verify 15/15 `CONTACTS` tables carry `RLS_P_{hash8}` policies (`<=30` chars) matching `RlsPolicyRegistry`.
3. Verify app role (`SCRIPE_APP` / non-exempt user) passes fail-closed tenant isolation canary checks.
4. Scale API & background workers back up; run smoke tests across Contacts, CRM, Venue, Academy, Finance, CustomFields, Compliance, Media, WorkManagement.
5. **DO NOT drop `PARTYKERNEL` schema/user** during cutover (`D-DROP-SCHEMA`). Retain read-only (lock account / revoke writes) through the agreed soak period, then drop via a separate approved change ticket.

---

## 4. Rollback Procedures

### Case A — Zero Writes to `CONTACTS` (Pre-Traffic Rollback)
1. Scale application back to `0` (if started).
2. Revert companion migrations in reverse order (`WorkManagement` → `Compliance` → `Media` → `CustomFields` → `Entitlements` → `Identity`).
3. Confirm `CONTACTS` has **0** post-cutover writes; drop objects in `CONTACTS` (`DROP TABLE` in reverse FK order or re-run clean `impdp` later).
4. Re-apply VPD policies on `PARTYKERNEL` using the previous release binary (`scripe db rls apply -m PartyKernel --mode enforce -e <env> --confirm`).
5. Restore previous release container tag and start traffic against `PARTYKERNEL` (which remained untouched!).

### Case B — Post-Traffic Writes Already Occurred to `CONTACTS`
1. Stop traffic (maintenance mode).
2. Drop VPD policies on `CONTACTS` (`ALL_POLICIES` without `ENABLE = 'YES'`).
3. Export `CONTACTS` with `FLASHBACK_SCN`:
   ```bash
   expdp "'/ as sysdba'" DIRECTORY=DATA_PUMP_DIR DUMPFILE=rollback_contacts_%U.dmp SCHEMAS=CONTACTS FLASHBACK_SCN=<ROLLBACK_SCN>
   ```
4. Back up existing `PARTYKERNEL` schema (`expdp`) before replacing, rename/stage `PARTYKERNEL` out of the way, and `impdp REMAP_SCHEMA=CONTACTS:PARTYKERNEL`.
5. Run reverse object renames (`CONTACTS` names → `PARTYKERNEL` names, restoring quoted `"PartyLookupSearchTerms"` and all 9 `PK_*` backing indexes), revert `__EFMigrationsHistory` to the 5 legacy migration IDs, revert companion migrations in reverse order, re-apply `PartyKernel` VPD policies (`--mode enforce`), and bring up the previous release.
6. Keep `CONTACTS` backup dump retained until post-incident sign-off.
