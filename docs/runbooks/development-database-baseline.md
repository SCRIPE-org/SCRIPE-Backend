# Starting a fresh development database

The Init migrations create a new schema for each enabled module. They apply only to a verified empty development target or a verified repeat of the same baseline. **Never start the API, seed data or apply Init to a database created by the previous migration chain.** Startup can issue DDL before seeding.

## Choose the correct path

| Observed state | Action |
| --- | --- |
| Newly provisioned isolated database with complete catalog visibility, no application objects and no applied migration IDs | Record the target, assembly and provider. Use the fresh installation procedure below. |
| Isolated repeat with the expected Init IDs and matching catalog for the enabled modules | Check for drift, apply only the expected pending work and verify a no-op repeat. |
| Any earlier migration ID, unrecognized object, missing or hidden history, partial installation, or a mixture of baselines | Stop. Preserve the catalog, data, logs and history. Keep the compatible API, migration assemblies and clients together. |
| Incomplete visibility, unknown target, concurrent writers or uncertain role | Stop before startup or migration. Resolve ownership, visibility and exclusive access first. |

History is shared by modules using the same physical database and history location. Inspect all enabled modules and every configured module connection. An empty history result alone cannot prove that a database is empty. Verify the effective database and schema under the migration role, including overridden module settings. Check the PostgreSQL search path, SQL Server default schema or Oracle owner and PDB as appropriate. For Oracle, also follow the [Contacts remap and rollback checks](contacts-oracle-schema-remap.md).

## Fresh installation

1. Use a newly provisioned private local database reserved for synthetic data. Verify its instance identity, database name, migration role and module overrides separately from the runtime account. Keep connection strings out of logs.
2. Record the source revision and select the matching provider and Release build. Review the generated migration IDs for each enabled module. The full installation has 22 modules and one Init per module for the selected provider.
3. Run the repository CLI against the verified target. For example, for the Identity module on PostgreSQL use `scripe db update -m Identity -p PostgreSql -e local --no-build` only when the local environment and built assemblies have already been verified. Follow the configured module order.
4. Compare history, tables, columns, constraints, indexes and defaults to the reviewed provider model. Repeat on the same isolated target and confirm unchanged history and catalog. Do not mark a partial installation as complete.
5. Provision the application security policies separately. Verify forced row isolation, runtime role posture, tenant and branch denials, and guardian triggers. Migration success by itself does not prove policy enforcement.
6. Rehearse recovery on a separate isolated target. Compare catalog and history, then repeat the security checks before application use.

## Retained data and recovery

The historical test inputs pinned at `6a4592698389e1cfd3b95f7570a37ff26bd87f18` exercise specific legacy operations. They do not install an upgrade chain. Do not insert synthetic migration history, delete history, reset a shared database or assume a rollback can restore overwritten data.

For a retained database, preserve the last compatible release and its history. Verify a backup and rehearse on a separate restored copy before considering a transition. Require a reviewed mapping of customer, operational user and contact IDs, grants, linked records, counters and quotas. Check active subscriptions, event selectors, payload field names, in-flight delivery retries and command receipts before changing clients. Prevent duplicate effects and preserve historical payloads. Keep the retained release pinned until provider-specific migration, recovery and independent acceptance evidence is available.

If a run fails, stop subsequent steps. Record the last successful module and migration, preserve the failing target, and inspect the actual catalog. Use a separate clean target for another fresh-install rehearsal. Never retry non-transactional DDL blindly.
