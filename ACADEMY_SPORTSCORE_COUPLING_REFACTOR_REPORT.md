# SCRIPE Academy & SportsCore Coupling Refactor Report

**Document ID:** `REPORT-ARCH-ACADEMY-SPORTSCORE-01`  
**Target Finding:** `FINDING-ARCH-01` (Direct Application-to-Application coupling between `Academy.Application` and `SportsCore.Application`)  
**Status:** RESOLVED & VERIFIED  
**Branch:** `academy-s0-s8-integration-20261109`  
**Execution Environment:** Production-Equivalent Local UAT Acceptance Stack (`PostgreSQL 127.0.0.1:55437`, `Kestrel 127.0.0.1:5035`)

---

## 1. Executive Summary

`FINDING-ARCH-01` documented an architectural boundary violation under SCRIPE Clean Architecture governance rule `BE-021`: `src/Modules/Academy/Academy.Application/Academy.Application.csproj` directly referenced `src/Modules/SportsCore/SportsCore.Application/SportsCore.Application.csproj`, and nine application-layer command and query handlers directly consumed `ISportsCoreContract` and `SportsCore.Application.DTOs`.

This refactor eliminates 100% of the coupling from `Academy.Application` to `SportsCore.Application` by implementing a **Consumer-Owned Port** (`IAcademySportsContract`) and matching contract DTOs in `Academy.Application.Contracts`, coupled with an **Infrastructure Adapter** (`AcademySportsAdapter`) in `Academy.Infrastructure.Adapters`.

All business functionality, canonical SportsCore ownership, EF Core schema mappings, API contracts, PBAC enforcement, and tenant contexts have been completely preserved without modification to database schemas or migrations.

---

## 2. Dependency Architecture: Before vs. After

### Before Refactor (Coupled Architecture — Violation BE-021)

```mermaid
flowchart TD
    subgraph SportsCore["Module: SportsCore"]
        SC_Domain["SportsCore.Domain"]
        SC_App["SportsCore.Application<br/>(ISportsCoreContract & DTOs)"]
        SC_Infra["SportsCore.Infrastructure<br/>(SportsCoreContract)"]
        SC_App --> SC_Domain
        SC_Infra --> SC_App
    end

    subgraph Academy["Module: Academy (Coupled)"]
        AC_Domain["Academy.Domain"]
        AC_App["Academy.Application<br/>(Handlers directly reference ISportsCoreContract)"]
        AC_Infra["Academy.Infrastructure"]
        AC_App --> AC_Domain
        AC_App -. "❌ DIRECT COUPLING (BE-021)" .-> SC_App
        AC_Infra --> AC_App
    end
```

### After Refactor (Decoupled Port & Adapter Architecture — Rule BE-021 Compliant)

```mermaid
flowchart TD
    subgraph SportsCore["Module: SportsCore (Sovereign Owner)"]
        SC_Domain["SportsCore.Domain"]
        SC_App["SportsCore.Application<br/>(ISportsCoreContract & DTOs)"]
        SC_Infra["SportsCore.Infrastructure<br/>(SportsCoreContract with Tenant Checks)"]
        SC_App --> SC_Domain
        SC_Infra --> SC_App
    end

    subgraph Academy["Module: Academy (Decoupled & Isolated)"]
        AC_Domain["Academy.Domain"]
        AC_App["Academy.Application<br/>(IAcademySportsContract Port & DTOs)"]
        AC_Infra["Academy.Infrastructure<br/>(AcademySportsAdapter)"]
        
        AC_App --> AC_Domain
        AC_Infra --> AC_App
        AC_Infra -. "✅ Adapter consumes SportsCore" .-> SC_App
    end

    subgraph Core["Core Platform"]
        Core_App["Core.Application<br/>(ICurrentUser, Result)"]
        Core_Domain["Core.Domain"]
    end

    AC_App --> Core_App
    SC_App --> Core_App
```

---

## 3. Architecture Decision Analysis

### Evaluated Approaches

| Option | Description | Pros | Cons | Decision |
|---|---|---|---|---|
| **Option A: Move `ISportsCoreContract` & DTOs to `Core.Application`** | Relocate entire sports interface and all taxonomy DTOs into the shared platform core. | Resolves direct project reference between modules. | Pollutes `Core.Application` with domain-specific sporting taxonomy (`DisciplineDto`, `CoachSportProfileDto`). Violates Domain-Driven Design and modular boundary principles. | **REJECTED** |
| **Option B: Shared Kernel Module (`SportsCore.Contracts`)** | Extract contracts and DTOs into a fourth sub-project `SportsCore.Contracts`. | Clear module contract ownership. | Increases project count and solution complexity; requires solution-wide build updates without solving consumer autonomy. | **REJECTED** |
| **Option C: Consumer-Owned Port + Infrastructure Adapter (Selected)** | Define `IAcademySportsContract` in `Academy.Application.Contracts` and implement `AcademySportsAdapter` in `Academy.Infrastructure.Adapters`. | 100% compliant with Hexagonal / Clean Architecture. Academy defines only the exact capabilities it consumes. SportsCore remains sovereign. Zero pollution of `Core`. | Requires an adapter class with 1:1 mapping. | **ACCEPTED** |

### Rationale for Selected Architecture

1. **Clean Architecture Governance (`BE-021`):** `Academy.Application` now only references `Academy.Domain` and `Core.Application`.
2. **Anti-Corruption Layer (ACL):** Academy protects its own application layer from upstream SportsCore domain model drift.
3. **Zero Core Pollution:** Sports-specific domain models remain outside platform core.
4. **Minimal Blast Radius:** No changes to API routes, JSON wire formats, or external caller contracts.

---

## 4. Modified & Created Files

### Project Configuration
- `src/Modules/Academy/Academy.Application/Academy.Application.csproj`
  - *Change:* Removed `<ProjectReference Include="..\..\SportsCore\SportsCore.Application\SportsCore.Application.csproj" />`.
- `src/Modules/Academy/Academy.Infrastructure/Academy.Infrastructure.csproj`
  - *Change:* Added `<ProjectReference Include="..\..\SportsCore\SportsCore.Application\SportsCore.Application.csproj" />`.

### Contracts & Adapters
- `src/Modules/Academy/Academy.Application/Contracts/IAcademySportsContract.cs` *(NEW)*
  - *Role:* Consumer-owned port declaring sports catalog, discipline, athlete profile, multi-sport participation, and coach qualification operations consumed by Academy. Defines Academy-owned DTOs (`SportDto`, `DisciplineDto`, `AthleteProfileDto`, `AthleteSportParticipationDto`, `CoachSportProfileDto`) with identical property structures.
- `src/Modules/Academy/Academy.Infrastructure/Adapters/AcademySportsAdapter.cs` *(NEW)*
  - *Role:* Implements `IAcademySportsContract` by delegating to `ISportsCoreContract`, injecting `ICurrentUser` for ambient tenant resolution, and mapping between DTOs.
- `src/Modules/Academy/Academy.Infrastructure/DependencyInjection.cs`
  - *Change:* Registered `services.AddScoped<IAcademySportsContract, AcademySportsAdapter>()`.

### Academy Application Handlers & Services
- `src/Modules/Academy/Academy.Application/Commands/AcademySportsCommands.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/Commands/AthleteCommands.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`, added tenant-scoped calls.
- `src/Modules/Academy/Academy.Application/Commands/GroupCommands.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/Commands/ProgramCommands.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/Queries/AcademySportsQueries.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`, returning `Academy.Application.Contracts.SportDto`.
- `src/Modules/Academy/Academy.Application/Queries/AthleteQueries.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/Queries/GroupQueries.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/Services/TrainingSessionService.cs`
  - *Change:* Replaced `ISportsCoreContract` with `IAcademySportsContract`.
- `src/Modules/Academy/Academy.Application/DTOs/Sprint2Dtos.cs`
  - *Change:* Replaced `using SportsCore.Application.DTOs;` with `using Academy.Application.Contracts;`.

### Host Controllers
- `src/Host/API/Controllers/Academy/AcademySportsController.cs`
  - *Change:* Replaced `using SportsCore.Application.DTOs;` with `using Academy.Application.Contracts;`.
- `src/Host/API/Controllers/Academy/AcademyAthletesController.cs`
  - *Change:* Replaced `using SportsCore.Application.DTOs;` with `using Academy.Application.Contracts;`.

### SportsCore Security Hardening
- `src/Modules/SportsCore/SportsCore.Application/Contracts/ISportsCoreContract.cs`
  - *Change:* Added tenant-aware overloads:
    - `GetAthleteParticipationsAsync(Guid athleteProfileId, Guid? tenantId, CancellationToken ct = default)`
    - `GetCoachProfilesAsync(Guid staffMemberId, Guid? tenantId, CancellationToken ct = default)`
- `src/Modules/SportsCore/SportsCore.Infrastructure/Services/SportsCoreContract.cs`
  - *Change:* Injected `ICurrentUser? currentUser = null`. Removed `.IgnoreQueryFilters()`. Added tenant validation on `AthleteProfile` before returning participations. Added tenant ownership verification in `AddSportParticipationAsync` to prevent cross-tenant participation insertion.

### Test Suites
- `tests/Academy.Application.Tests/Integrity/AcademySportsArchitectureTests.cs` *(NEW)*
  - *Role:* Reflection-based architectural compliance tests verifying zero references to SportsCore assemblies, verifying all handlers inject `IAcademySportsContract`, and verifying adapter implementation.
- `tests/Academy.Application.Tests/Athletes/AcademySportsAdapterTests.cs` *(NEW)*
  - *Role:* Unit tests for `AcademySportsAdapter` contract mapping, null handling, and ambient tenant propagation.
- `tests/Academy.Application.Tests/Athletes/AthleteTests.cs`
  - *Change:* Updated mocks to `IAcademySportsContract`.
- `tests/Academy.Application.Tests/Groups/TrainingGroupTests.cs`
  - *Change:* Updated mocks to `IAcademySportsContract`.
- `tests/Academy.Application.Tests/Programs/ProgramTests.cs`
  - *Change:* Updated mocks to `IAcademySportsContract`.
- `tests/SportsCore.Application.Tests/TenantIsolation/SportsCoreTenantIsolationPostgreSqlTests.cs` *(NEW)*
  - *Role:* PostgreSQL integration test suite validating positive access and negative IDOR tenant isolation with real UAT records.

---

## 5. Contract & DTO Compatibility Verification

The property definitions of all DTOs in `Academy.Application.Contracts` match `SportsCore.Application.DTOs` character-for-character:

| DTO | Properties Verified | Parity Status |
|---|---|---|
| `SportDto` | `Guid Id`, `string Code`, `string NameEn`, `string NameAr`, `string? DescriptionEn`, `string? DescriptionAr`, `bool IsActive` | 100% IDENTICAL |
| `DisciplineDto` | `Guid Id`, `Guid SportId`, `string Code`, `string NameEn`, `string NameAr`, `string? DescriptionEn`, `string? DescriptionAr`, `bool IsActive` | 100% IDENTICAL |
| `AthleteProfileDto` | `Guid Id`, `Guid PartyId`, `Guid TenantId`, `bool IsActive`, `IReadOnlyList<AthleteSportParticipationDto> Participations` | 100% IDENTICAL |
| `AthleteSportParticipationDto` | `Guid Id`, `Guid AthleteProfileId`, `Guid SportId`, `string SportNameEn`, `string SportNameAr`, `Guid? DisciplineId`, `string? DisciplineNameEn`, `string? DisciplineNameAr`, `string SkillLevel`, `DateOnly JoinedDate`, `bool IsActive` | 100% IDENTICAL |
| `CoachSportProfileDto` | `Guid Id`, `Guid StaffMemberId`, `Guid TenantId`, `Guid SportId`, `string SportNameEn`, `string SportNameAr`, `Guid? DisciplineId`, `string? DisciplineNameEn`, `string? DisciplineNameAr`, `string? QualificationLevel`, `string? LicenseNumber`, `DateOnly? LicenseExpiryDate`, `bool IsActive` | 100% IDENTICAL |

**API JSON Serialization Impact:** Exactly 0. External callers and frontend applications receive the identical JSON payloads with matching casing, nullability, and types.

---

## 6. Dependency Injection & Runtime Verification

The application host was rebuilt and run in monolith mode with all 16 modules initialized:
```text
Build succeeded. 0 Warning(s), 0 Error(s)
API -> E:\Scripe_pro\SCRIPE-Backend-academy-s0-s8\src\Host\API\bin\Debug\net10.0\API.dll
```
Startup log confirmed DI resolution:
```text
[INF] Module registered: Academy v1.0 at /api/v1/academy
[INF] AstraFlow Diagnostics (v1.6.0) — Handlers: 957 | NotificationHandlers: 27 | Behaviors: 11 | Findings: 214 (Warn: 213, Error: 0)
```
Live HTTP health & tenant sports query verified:
```text
GET http://127.0.0.1:5035/api/v1/academy/sports -> HTTP 200 OK (3 enabled sports returned)
```

---

## 7. Architecture Compliance Audit Evidence

Reflection tests in `AcademySportsArchitectureTests.cs`:
1. `AcademyApplication_MustNotReference_SportsCoreApplication`: **PASS**
2. `AcademyApplication_Types_MustNotReference_SportsCoreTypes`: **PASS**
3. `AcademySportsContract_IsDeclaredIn_AcademyApplicationContracts`: **PASS**
4. `AcademyApplication_Handlers_DependOn_IAcademySportsContract`: **PASS**
5. `AcademySportsAdapter_Implements_IAcademySportsContract_InInfrastructure`: **PASS**

**Result:** `FINDING-ARCH-01` is completely resolved with zero coupling remaining between `Academy.Application` and `SportsCore.Application`.
