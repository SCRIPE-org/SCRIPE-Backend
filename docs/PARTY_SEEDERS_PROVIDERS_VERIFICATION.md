# PartyKernel seeders, providers and registration verification

## Runtime registration found in source

`ModuleRegistration` calls `AddPartyKernelModule` for monolith and PartyKernel host modes. The module registers:

- `AddPartyKernelApplication` (AstraFlow handlers, mapping and `PartyPersonLookupProvider`).
- Multi-provider database contexts for SQL Server, Oracle and PostgreSQL.
- `IPartyKernelUnitOfWork`, tenant usage store, integrity reader, root/subtype/receipt repositories and mandatory `IPartyReader`.
- `AddOutboxProcessing<PartyKernelDbContext>()`.
- PartyKernel soft-delete cleanup as `IAutoRegisteredJob`.
- `IModuleRegistration`, `IModuleSeeder`, `IModulePermissionProvider`, `IModuleMenuProvider`, and `IModuleFeatureProvider`.

The menu provider defines the tenant-only `party-kernel` workspace gated by `PartyKernel.Access`; the feature provider separately gates operations. The Entity Lookup provider is registered in Application DI and advertises `party.person`; its search/by-ID projections omit DOB/minor status and the registry applies permission and row tenant scope. This is the bounded lookup contract, not a general Party/CRM search.

The three EF provider context types and three corresponding model snapshots are present. The additive Party name/Person receipt and tenant usage artifacts are present in the local SQL Server, Oracle and PostgreSQL migration trees; PostgreSQL also has a quota concurrency alignment migration. This is source/snapshot inventory only.

## Seeder and database safety

`PartyKernelModuleSeeder` is auto-discovered by `scripe db seed`. Its `SeedAsync` calls `context.Database.MigrateAsync`, so invoking the seeder can alter a database. It was **not run**. Permission/menu/feature providers are separately discovered by the core database seeder. This task made no seed, migration, schema, or data change.

| Provider | Migration artifacts in local tree | Owner state | This run |
|---|---|---|---|
| PostgreSQL | Present, including additive name/receipt, quota and quota-concurrency alignment artifacts | Owner reports migrations already applied | Runtime DB validation NOT_RUN; no connection attempted. |
| SQL Server | Present, including additive name/receipt and quota artifacts | Owner reports migrations already applied | Runtime DB validation NOT_RUN; no connection attempted. |
| Oracle | Present, including additive name/receipt and quota artifacts | Owner reports migrations already applied | Runtime DB validation NOT_RUN; no connection attempted. |

No claim of provider runtime parity is made from a model snapshot or from migration files. Database credentials/configuration were not read. No database was opened or modified. Earlier local P1 work recorded model snapshot checks, but they were not rerun in this closeout because the active instruction prohibits redoing migrations or touching databases.

## Commands and build evidence

- Inspected local SCRIPE CLI v5 command help; `scripe db` was deliberately not invoked.
- `scripe build backend`: PASS, build succeeded, 0 warnings, 0 errors, 21m16s reported by CLI.
- Targeted PartyKernel and security test results are recorded in [PARTY_PLATFORM_INTEGRATION_CLOSURE.md](PARTY_PLATFORM_INTEGRATION_CLOSURE.md).

Root governance text has stale .NET 10/10 references; the actual backend projects and successful CLI output target .NET 10. Root `AGENTS.md` and `.agents` rules were followed; backend-local `AGENTS.md` and `CODEX.md` are absent.
