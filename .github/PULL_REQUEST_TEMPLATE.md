## 📋 Backend Summary

<!-- Briefly describe the backend changes, entities, commands, or queries modified. -->

Closes #<!-- Issue Number -->

---

## 🏷️ Change Type

- [ ] 🚀 **Feature** (new endpoint, command, query, or event)
- [ ] 🐛 **Bug Fix** (defect resolution in handler or domain model)
- [ ] 💥 **Breaking Change** (contract change or database schema alteration)
- [ ] ⚡ **Performance** (query optimization, caching, index tuning)
- [ ] 🗄️ **Migration** (new EF Core migration across SqlServer / PostgreSql / Oracle)

---

## 🛡️ Backend Architectural Checklist

- [ ] **AstraFlow / CQRS:** Commands and Queries separated, returning `Result<T>`. No business exceptions for flow control.
- [ ] **Cross-Module Isolation:** Zero EF navigation properties or foreign keys across module boundaries. Only stable Guids.
- [ ] **Audit Trail & Soft Delete:** New entities inherit from `AuditableEntity`.
- [ ] **Concurrency:** `RowVersion` included on mutable entities.
- [ ] **Database Agnostic:** Configured for SQL Server, PostgreSQL, and Oracle without provider-specific hardcoding.
- [ ] **Tests:** Unit and Application tests added / updated. All tests passing.

---

## 🧪 Verification Evidence

```shell
dotnet test SCRIPE-Backend.slnx --configuration Release
```
