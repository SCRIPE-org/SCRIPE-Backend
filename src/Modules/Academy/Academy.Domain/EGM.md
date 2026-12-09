# Academy.Domain

## Overview
Sovereign domain entities, lifecycle enums, and pure domain calculation policies for SCRIPE Academy (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `AcademySeason`, `AcademyProgram`, `ProgramOffering`, `ExternalLocation`, `AcademyAthlete`, `AcademyTenantSport`, `AthleteNumberSequence`, `AcademyTrial`, `AcademyEnrollment` (+ `AcademyEnrollment.CommercialSettlement.cs` raising `EnrollmentBillingRequestedEvent`), `TrainingGroup`, `GroupMembership`, `TrainingGroupCoach`, `TrainingSession`, `TrainingSessionCoach`, `TrainingSessionSchedulingFence`, `SessionAttendance`, `AttendanceCorrection`
- **Enums (`./Enums/`)**:
  - `./Enums/AcademyEnums.cs`: `SeasonStatus`, `ProgramStatus`, `ProgramLevel`, `GenderCriteria`, `OfferingStatus`, `TrialStatus`, `EnrollmentStatus`, `AttendanceStatus`, `BillingStatus`, `TrainingGroupStatus`, `GroupMembershipStatus`, `GroupCoachRole`
  - `./Enums/TrainingSessionEnums.cs`: `TrainingSessionStatus`, `TrainingSessionLocationMode`
- **Policies (`./Policies/`)**:
  - `AcademyAgePolicy`: `ExactAge` (delegates to `Core.Domain.Utilities.AgePolicy`), `CompetitionAge` (season birth-year formula `seasonReferenceYear - dob.Year`), `SeasonReferenceYear`
  - `GroupCapacityPolicy`: `GroupCapacityStatus` (`Active`, `NearFull`, `Full`), `NearFullThresholdPercent = 90`, `FullThresholdPercent = 100`, `CalculateFillPercent`, `GetCapacityStatus`, `IsFull`, `IsNearFull`
  - `TrialRubricPolicy`: `CurrentSchemaVersion = 1`, `GetActiveRubricForSport`, `CalculateOverallScore`, `Evaluate` (produces `RubricEvaluationResult` & `RubricEvaluationSnapshot` JSON)

## Invariants
- **Exact Age vs. Competition Age Separation**: `AcademyAgePolicy.ExactAge` (via `Core.Domain.Utilities.AgePolicy`) governs display and adult/minor (`18`) safeguarding gates; `CompetitionAge` governs training-group bracket eligibility only.
- **Capacity Thresholds**: `GroupCapacityPolicy` defines `< 90%` as `Active`, `>= 90% and < 100%` (using `MidpointRounding.AwayFromZero`) as `NearFull`, and `>= maxCapacity` as `Full`.
- **Rubric Precision & Bounds**: `TrialRubricPolicy.Evaluate` bounds every criterion score to `[0.0, 10.0]`, requires weights to total `100%` (`±0.001`), matches the sport's active rubric count/keys, and rounds with `MidpointRounding.AwayFromZero`.
- **Zero Peer Dependencies**: `Academy.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models and static policies persisted by `AcademyDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Academy.Application.Tests/Academy.Application.Tests.csproj`
