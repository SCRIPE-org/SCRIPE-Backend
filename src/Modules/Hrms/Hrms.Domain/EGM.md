# Hrms.Domain Blueprint

## System Overview
Pure domain layer for the HRMS bounded context containing aggregate roots, child entities, domain enums, and persistence/query repository abstractions with zero infrastructure or ORM dependencies.

## Domain Model
- **Workforce & Lifecycle**: `StaffMember`, `StaffPersonalRecord`, `StaffDocument`, `EmploymentContract`, `EmploymentLifecycleChange`, `EmploymentRecord`, `JobDefinition`, `JobGrade`.
- **Compensation & Payroll**: `CompensationRecord`, `CompensationComponent`, `PayrollPeriod`, `PayrollRun`, `PayrollEmployeeResult`, `PayrollLineItem` (with `WageBasis`, `PayrollRunStatus`, `PayrollLineType`, `PayrollPaymentStatus`).
- **Schedules & Attendance**: `ShiftTemplate`, `WorkSchedule`, `WorkScheduleDay`, `StaffScheduleAssignment`, `StaffShiftAssignment`, `AttendanceRecord`, `AttendanceRecordCorrection` (`AttendanceSource`, `AttendanceStatus`).
- **Leaves & Holidays**: `LeaveType`, `PublicHoliday`, `LeaveBalance`, `LeaveBalanceMovement`, `LeaveRequest` (`LeaveCategory`, `LeaveBalanceMovementType`, `LeaveRequestStatus`).
- **Talent, Readiness & Recruitment**: `Candidate`, `CandidateActivity`, `CandidateDocument`, `CandidateInterview`, `Certification`, `Qualification`, `StaffAssignment`, `StaffAvailability`, `StaffCompetency`.

## Global Invariants
- All timestamps follow UTC discipline via `AuditableEntity`; sensitive payroll/identity attributes carry `[AuditRedacted]` / `IHasRestrictableFields`.
- Egyptian national ID and mobile validation delegates to `Core.Domain/Utilities/EgyptPhoneAndNationalIdValidator` rather than duplicated regex logic.
- Domain enums assign explicit integer values across all states and categories for cross-provider schema stability.
