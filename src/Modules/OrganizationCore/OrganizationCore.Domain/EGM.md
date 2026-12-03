# OrganizationCore.Domain Blueprint

## System Overview
Pure domain model for enterprise organizational topology inside the `OrganizationCore` module.

## Domain Model
- `LegalEntity` -> `BusinessUnit` -> `Branch` (`TimeZone`, `Currency`, operational base) -> `Site`
- `Department` (supports nested `ParentDepartmentId` hierarchy, `BranchId`, `Code`, localized EN/AR names, `IsActive` status) -> `Team`

## Global Invariants
- Inherits `AuditableEntity` UTC and multi-tenant scoping guarantees; contains zero EF Core or external module references.
