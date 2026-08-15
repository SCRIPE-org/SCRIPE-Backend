namespace WorkManagement.Domain.Enums;

/// <summary>
/// Lifecycle status of a work item (task). Todo/InProgress/Blocked are open;
/// Done/Cancelled are terminal (stamp CompletedAt on transition).
/// </summary>
public enum WorkItemStatus
{
    Todo = 0,
    InProgress = 1,
    Blocked = 2,
    Done = 3,
    Cancelled = 4,
}
