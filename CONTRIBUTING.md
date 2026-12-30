# Contributing to SCRIPE-Backend

> **Proprietary Closed-Source Repository:** `SCRIPE-Backend` is commercial, confidential software governed by [LICENSE](./LICENSE). Contributions are restricted to authorized SCRIPE engineers and contractors.

---

## 1. Technology & Architecture Invariants

- **Runtime:** `.NET 10` (`SCRIPE-Backend.slnx`), ASP.NET Core Web API
- **CQRS & Mediator:** **AstraFlow** (`ICommand<T>`, `IQuery<Result<T>>`, `Result<T>` everywhere — zero `MediatR`, `AutoMapper`, or `AwesomeAssertions`)
- **Clean Architecture 3-Project Module Pattern:**
  - `<Module>.Domain` — `AuditableEntity`, value objects, domain events, repository contracts
  - `<Module>.Application` — AstraFlow commands/queries/handlers, FluentValidation, Ardalis specifications, DTOs
  - `<Module>.Infrastructure` — EF Core DbContexts, repositories, background jobs (`IAutoRegisteredJob`), outbox/inbox
- **Cross-Module Isolation:** Zero EF navigation properties or foreign keys across module boundaries; communicate via stable `Guid` IDs, synchronous module contracts (`I*Contract`), or transactional Outbox/Inbox events.
- **Multi-DB Persistence:** SQL Server, PostgreSQL, and Oracle supported identically with matching migrations and Row-Level Security (RLS).

---

### Dependency updates

Keep dependencies and tools on the latest compatible stable releases. Check the configured feeds before selecting versions. Record any compatibility hold with evidence, an owner and a follow-up. Obtain explicit approval for a downgrade. Keep exact, reproducible versions in the manifests.

- Treat [Directory.Packages.props](./Directory.Packages.props) as the Backend source of truth. Update the complete AstraFlow family in one change, including analyzers and generators. Keep one declaration per package.
- Coordinate the same release in the SCRIPE root `.config/dotnet-tools.json` and verify Dev Tools templates. Link the companion PRs. Dependabot groups matching Backend updates. Check for missing members and separate security updates before merging.
- Run `dotnet tool restore` and `dotnet tool list --local` from the root. Verify the CLI and all central declarations agree. Restore with auditing, build in Release and run the package integration, generator, diagnostics and application tests on the supported SDK.
- Update current documentation and scaffolding with each change. Use manifest links for version information and retain historical release evidence.

## 2. Branching & Micro-Commits

1. Branch cleanly from `origin/development` using `<type>/<ISSUE-KEY>-<domain-slug>` (`feat/`, `fix/`, `security/`, `refactor/`, `perf/`, `docs/`, `chore/`).
2. Never commit directly to `main` or `development`.
3. Never use ephemeral delivery names (`wave*`, `phase*`, `sprint*`, `task*`, `milestone*`) in filenames, C# symbols, or branches (`BE-036`).
4. Commit each small compiling + tested slice immediately with Conventional Commits (`feat(crm): ...`, `test(crm): ...`, `fix(identity): ...`).

---

## 3. Scaffolding & Multi-DB Workflow (CLI-First)

Always use `scripe` from the monorepo root rather than hand-authoring boilerplate:

```bash
# Scaffold module or feature
scripe new-module <ModuleName> --backend-only
scripe new-feature <Module> <Entity> -p "Name:string:required:max(100)" --api

# Generate Multi-DB migrations (SqlServer + PostgreSql + Oracle)
scripe db add-migration <MigrationName> -m <Module>
scripe db diff --all-providers
scripe db update --all
```

---

## 4. Formatting, Testing & Quality Gates

- **Format & Lint:** `CSharpier` + `Roslynator` (`scripe format backend --changed --base origin/development`)
- **Build:** `scripe build backend` (`dotnet build SCRIPE-Backend.slnx`)
- **Tests:** `scripe test backend` (`dotnet test SCRIPE-Backend.slnx --configuration Release`)
- **Architecture Gate:** `scripe arch-check --target backend`
- **EF Drift Check:** `scripe db diff --all-providers` (0 pending model changes across all 3 providers)

---

## 5. Security, Code of Conduct & IP Assignment

- Do not open public issues for security vulnerabilities — follow [SECURITY.md](./SECURITY.md).
- Adhere to [CODE_OF_CONDUCT.md](./CODE_OF_CONDUCT.md).
- All contributions are exclusively owned by and assigned to SCRIPE under [LICENSE](./LICENSE).
