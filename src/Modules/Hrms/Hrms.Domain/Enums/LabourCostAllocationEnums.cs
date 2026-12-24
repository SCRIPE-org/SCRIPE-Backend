namespace Hrms.Domain.Enums;

/// <summary>Lifecycle status of a project labour cost allocation batch.</summary>
public enum LabourCostAllocationStatus
{
    Draft = 0,
    Finalized = 1,
}

/// <summary>Authoritative basis used to allocate an employee's payroll cost to a project/site.</summary>
public enum LabourAllocationBasis
{
    DailyWageEntries = 1,
    AttendanceBySite = 2,
    ProjectAssignmentSplit = 3,
    ManualOverride = 4,
    Unallocated = 5,
}
