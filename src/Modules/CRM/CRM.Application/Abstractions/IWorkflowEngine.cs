using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Abstractions;

/// <summary>
/// Domain-agnostic Universal Workflow Engine contract (`SCRIPE-751` / `SCRIPE-767`).
/// Designed for zero-dependency extraction into a platform-wide `Scripe.Module.Workflow`
/// serving CRM (Deals & Leads), Venue (Booking Approvals), Academy (Enrollment), and Finance.
/// </summary>
public interface IWorkflowEngine
{
    /// <summary>
    /// Evaluates whether a record can transition from <see cref="WorkflowEvaluationContext.CurrentStageKey"/>
    /// to <see cref="WorkflowEvaluationContext.TargetStageKey"/> against all 4 rule categories.
    /// </summary>
    WorkflowEvaluationResult EvaluateTransition(
        WorkflowDefinitionSpec workflow,
        WorkflowEvaluationContext context
    );

    /// <summary>
    /// Validates and plans a safe status replacement / record migration before retiring a stage (`SCRIPE-750`).
    /// </summary>
    StageReplacementPlanResult PlanStageReplacement(
        WorkflowDefinitionSpec workflow,
        string stageKeyToRemove,
        string replacementStageKey,
        int activeRecordCount = 0
    );
}
