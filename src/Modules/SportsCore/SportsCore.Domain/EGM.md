# SportsCore.Domain

## Overview
Shared Kernel domain entities for canonical sports taxonomy, disciplines, tenant-scoped athlete sporting profiles, sport participations, and coach sport qualification profiles.

## Interface
- **Entities (`./Entities/`)**:
  - `Sport` (`AuditableEntity<Guid>`): `Code`, `NameEn`, `NameAr`, `DescriptionEn`, `DescriptionAr`, `IsActive`, `SortOrder`
  - `Discipline` (`AuditableEntity<Guid>`): `SportId`, `Code`, `NameEn`, `NameAr`, `DescriptionEn`, `DescriptionAr`, `IsActive`
  - `AthleteProfile` (`AuditableEntity<Guid>, ITenantAwareEntity`): `ContactId`, `TenantId`, `IsActive`, `Participations`
  - `AthleteSportParticipation` (`AuditableEntity<Guid>, ITenantAwareEntity`): `AthleteProfileId`, `SportId`, `DisciplineId`, `SkillLevel`, `JoinedDate`, `IsActive`
  - `CoachSportProfile` (`AuditableEntity<Guid>, ITenantAwareEntity`): `StaffMemberId`, `TenantId`, `SportId`, `DisciplineId`, `QualificationLevel`, `LicenseNumber`, `LicenseExpiryDate`, `IsActive`

## Invariants
- **Global Taxonomy vs. Tenant-Scoped Profiles**: `Sport` and `Discipline` are platform-wide canonical catalog entities; `AthleteProfile`, `AthleteSportParticipation`, and `CoachSportProfile` implement `ITenantAwareEntity` and are strictly tenant-isolated.
- **Zero Peer Dependencies**: `SportsCore.Domain.csproj` depends exclusively on `Core.Domain.csproj`.

## Side Effects
- None (pure domain models persisted by `SportsCoreDbContext`).

## Verification
- Run: `scripe build backend`
