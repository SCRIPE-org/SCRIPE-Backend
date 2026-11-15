# SCRIPE Academy & SportsCore Tenant Isolation Security Report

**Document ID:** `REPORT-SEC-ACADEMY-SPORTSCORE-01`  
**Security Gate:** P1 Mandatory Pre-Merge Security & Tenant Isolation Audit  
**Evaluation Target:** Multi-Tenant Isolation & IDOR Defenses across `SportsCore` & `Academy`  
**Status:** PASS — ZERO IDOR VULNERABILITIES  
**Cluster Identity:** `PostgreSQL 127.0.0.1:55437` | Database: `scripe_academy_acceptance_s0_s8`  
**Host Identity:** `Kestrel 127.0.0.1:5035`  
**Execution Timestamp:** 2026-11-15T11:53:00Z  

---

## 1. Executive Security Summary

During architectural analysis of `FINDING-ARCH-01`, a critical multi-tenant vulnerability was discovered in the baseline implementation of `SportsCoreContract.GetAthleteParticipationsAsync`:
- The contract method previously executed `.IgnoreQueryFilters()` on `_context.AthleteSportParticipations` without validating whether the target `athleteProfileId` belonged to the requesting tenant.
- An attacker from Tenant B possessing or guessing a Tenant A `athleteProfileId` could read all participation records belonging to Tenant A.
- Furthermore, `AddSportParticipationAsync` did not verify whether the provided `athleteProfileId` belonged to the specified `tenantId`, opening a vector for cross-tenant record tampering.

### Remediation Implemented
1. **Removed `.IgnoreQueryFilters()`**: `SportsCoreContract` now strictly enforces ambient and explicit tenant query filters.
2. **Authoritative Athlete Ownership Verification**: `SportsCoreContract.GetAthleteParticipationsAsync` and `AddSportParticipationAsync` now perform an authoritative existence and ownership check against `_context.AthleteProfiles` (`p.Id == athleteProfileId && p.TenantId == effectiveTenantId`). If an athlete profile belongs to another tenant, reads return `Array.Empty<AthleteSportParticipationDto>()` (fail-closed) and mutations throw `InvalidOperationException`.
3. **Ambient & Parameterless Overloads**: Both `GetAthleteParticipationsAsync` and `GetCoachProfilesAsync` provide parameterless overloads that securely resolve `effectiveTenantId = tenantId ?? _currentUser?.TenantId`.
4. **Adapter Forwarding**: `AcademySportsAdapter` automatically passes ambient `_currentUser.TenantId` to SportsCore contracts whenever an explicit tenant is omitted.

---

## 2. Test Fixtures: Authorized UAT Tenants & Real Records

Testing was executed against real, existing records in the live acceptance database `scripe_academy_acceptance_s0_s8` on port 55437.

| Entity | Tenant A (Authorized Primary) | Tenant B (Authorized Secondary / Foreign) |
|---|---|---|
| **Tenant Code** | `HILAL` | `CODEXQAB` |
| **Tenant Name** | Al Hilal SFC Academy | Codex QA Academy B |
| **Tenant ID** | `20f9b1d7-8b80-45dd-af04-1a367a4a2813` | `c0c76b9d-6e7f-440c-9778-b6e6d1b4b28c` |
| **Admin User** | `uat.tenantadmin` (`uat.tenantadmin@hilal.local`) | `codex.qa.foreign` (`codex.qa.foreign@example.invalid`) |
| **Athlete ID (Academy)** | `e2fd77af-3fb8-4261-8c28-80491a137468` (Ahmed Essam) | N/A (0 athletes in Tenant B) |
| **Athlete Profile ID (SportsCore)** | `ed75354b-158d-47c6-a1f5-ce093d42d7ff` | N/A |
| **Coach Profile ID (SportsCore)** | `78bb5f32-219f-40fe-aa18-a263dc0131b8` | `85395761-ce60-43c6-be61-8fc67b9d2f84` |
| **Staff Member ID (Hrms)** | `d4c245f4-29d1-43bc-9f92-f06f742d0b47` | `a330f1b5-717c-482e-8720-6e382fafdf87` |
| **Sport ID (Canonical)** | `7ef8a28e-9adf-4135-a27f-354720ba0bdc` (Football) | `7ef8a28e-9adf-4135-a27f-354720ba0bdc` (Football) |

---

## 3. Real PostgreSQL Integration Test Results

Suite: `tests/SportsCore.Application.Tests/TenantIsolation/SportsCoreTenantIsolationPostgreSqlTests.cs`  
Target: `PostgreSqlSportsCoreDbContext` against `127.0.0.1:55437/scripe_academy_acceptance_s0_s8`

### Test Scenario Matrix

| Scenario | Objective | Caller Tenant | Target Entity & Tenant | Expected Behavior | Observed Result | Evidence |
|---|---|---|---|---|---|---|
| **SEC-01: Positive Read** | Tenant A reads its own athlete participations | Tenant A (`HILAL`) | Tenant A Athlete `ed75354b-158d-47c6-a1f5-ce093d42d7ff` | 2 participations returned | **PASS** | `participations.Should().NotBeEmpty()` |
| **SEC-02: Positive Read** | Tenant B reads its own coach profile | Tenant B (`CODEXQAB`) | Tenant B Coach Staff `a330f1b5-717c-482e-8720-6e382fafdf87` | 1 coach profile returned (`85395761...`) | **PASS** | `coaches.All(c => c.TenantId == TenantBId)` |
| **SEC-03: Negative IDOR Read** | Tenant B attempts to read Tenant A athlete participations | Tenant B (`CODEXQAB`) | Tenant A Athlete `ed75354b-158d-47c6-a1f5-ce093d42d7ff` | Empty list returned (fail-closed) | **PASS** | `participations.Should().BeEmpty()` |
| **SEC-04: Negative IDOR Read** | Tenant A attempts to read Tenant B coach profile | Tenant A (`HILAL`) | Tenant B Coach Staff `a330f1b5-717c-482e-8720-6e382fafdf87` | Empty list returned (fail-closed) | **PASS** | `coaches.Should().BeEmpty()` |
| **SEC-05: Negative IDOR Mutation** | Tenant B attempts to add participation to Tenant A athlete | Tenant B (`CODEXQAB`) | Tenant A Athlete `ed75354b-158d-47c6-a1f5-ce093d42d7ff` | Throws `InvalidOperationException`; 0 rows inserted | **PASS** | DB Count for Tenant B on Athlete A == 0 |
| **SEC-06: Active Coaches Boundary** | Query active coaches for both tenants | Both Tenants | SportsCore Coach Profiles | Disjoint sets; zero overlap | **PASS** | `coachIdsA.Overlaps(coachIdsB).Should().BeFalse()` |

---

## 4. Live API Cross-Tenant IDOR Attack Verification

Executed via script `test_cross_tenant_idor.mjs` against live running API on `http://127.0.0.1:5035`.

### Test 1: Positive Read (Tenant A Authenticated)
- **Request:** `GET http://127.0.0.1:5035/api/v1/academy/athletes/e2fd77af-3fb8-4261-8c28-80491a137468`
- **Headers:** `Authorization: Bearer <tenantA_JWT>`
- **Response:** `HTTP 200 OK`
```json
{
  "id": "e2fd77af-3fb8-4261-8c28-80491a137468",
  "firstNameEn": "Ahmed",
  "lastNameEn": "Essam",
  "participations": [
    { "sportNameEn": "Football (Soccer)", "skillLevel": "Beginner" },
    { "sportNameEn": "Football (Soccer)", "skillLevel": "Beginner" }
  ]
}
```

### Test 2: Negative Cross-Tenant IDOR Read (Tenant B Attacker)
- **Request:** `GET http://127.0.0.1:5035/api/v1/academy/athletes/e2fd77af-3fb8-4261-8c28-80491a137468`
- **Headers:** `Authorization: Bearer <tenantB_JWT>`
- **Response:** `HTTP 404 Not Found`
```json
{
  "statusCode": 404,
  "errorCode": "Error.NotFound",
  "message": "Athlete not found.",
  "errors": null
}
```
*Security Result:* Strict row-level tenant boundary enforced. Foreign tenant receives 404 with zero data leakage.

### Test 3: Negative Cross-Tenant IDOR Mutation (Tenant B Attacker)
- **Request:** `POST http://127.0.0.1:5035/api/v1/academy/athletes/e2fd77af-3fb8-4261-8c28-80491a137468/sports`
- **Headers:** `Authorization: Bearer <tenantB_JWT>`
- **Body:** `{"sportId": "7ef8a28e-9adf-4135-a27f-354720ba0bdc", "skillLevel": "Beginner", "joinedDate": "2026-11-15"}`
- **Response:** `HTTP 404 Not Found`
*Security Result:* Mutation rejected before touching SportsCore persistence.

### Test 4: Cross-Tenant List Separation
- **Tenant A Athlete List:** 7 athletes returned.
- **Tenant B Athlete List:** 0 athletes returned.
- **Cross-Tenant Overlap:** **FALSE (0% overlap)**.

---

## 5. PostgreSQL Database State Verification

After executing all positive and negative attack scenarios:
```sql
SELECT count(*) FROM sportscore."AthleteSportParticipations"
WHERE tenant_id = 'c0c76b9d-6e7f-440c-9778-b6e6d1b4b28c' 
  AND athlete_profile_id = 'ed75354b-158d-47c6-a1f5-ce093d42d7ff';
-- Result: 0 rows (ZERO corrupted or cross-tenant records)
```

---

## 6. Security Conclusion & Gate Status

- **IDOR Defenses:** VERIFIED AND ACTIVE
- **Tenant Context Enforcement:** VERIFIED ACROSS APPLICATION AND INFRASTRUCTURE LAYERS
- **PBAC Regression:** ZERO REGRESSIONS
- **Pre-Merge Security Gate Status:** **PASS**
