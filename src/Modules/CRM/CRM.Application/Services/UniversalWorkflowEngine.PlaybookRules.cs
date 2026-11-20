using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Stage playbook task completion rule evaluator for <see cref="UniversalWorkflowEngine"/>.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static WorkflowEvaluationResult? EvaluateStagePlaybookCompletedRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        WorkflowStageSpec? fromStage,
        WorkflowTransitionSpec matched,
        WorkflowStageSpec toStage,
        bool isBackward,
        bool requiresReason,
        bool requiresAuditNote,
        HashSet<string> promptFields
    )
    {
        if (context.RecordFields != null)
        {
            if (
                context.RecordFields.TryGetValue("playbookCompleted", out var pbVal)
                || context.RecordFields.TryGetValue("stagePlaybookCompleted", out pbVal)
            )
            {
                if (string.Equals(pbVal, "true", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }
                if (string.Equals(pbVal, "false", StringComparison.OrdinalIgnoreCase))
                {
                    return Blocked(
                        "CRM_STAGE_PLAYBOOK_INCOMPLETE",
                        "All mandatory stage playbook tasks must be completed before advancing.",
                        matched,
                        toStage,
                        isBackward,
                        requiresReason,
                        requiresAuditNote,
                        promptFields
                    );
                }
            }
        }

        string? playbookTasksJson = GetParam(rule, "playbookTasks");
        if (string.IsNullOrWhiteSpace(playbookTasksJson) && fromStage?.Properties != null)
        {
            fromStage.Properties.TryGetValue("playbookTasks", out playbookTasksJson);
        }

        if (!string.IsNullOrWhiteSpace(playbookTasksJson))
        {
            var requiredTaskIds = new List<string>();
            if (playbookTasksJson.TrimStart().StartsWith('['))
            {
                try
                {
                    using var doc = JsonDocument.Parse(playbookTasksJson);
                    foreach (var el in doc.RootElement.EnumerateArray())
                    {
                        if (
                            el.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(el.GetString())
                        )
                        {
                            requiredTaskIds.Add(el.GetString()!.Trim());
                        }
                        else if (el.ValueKind == JsonValueKind.Object)
                        {
                            var isReq =
                                !el.TryGetProperty("required", out var reqProp)
                                || reqProp.ValueKind != JsonValueKind.False;
                            if (isReq)
                            {
                                var id =
                                    el.TryGetProperty("id", out var idProp)
                                    && idProp.ValueKind == JsonValueKind.String
                                        ? idProp.GetString()
                                    : el.TryGetProperty("key", out var kProp)
                                    && kProp.ValueKind == JsonValueKind.String
                                        ? kProp.GetString()
                                    : null;
                                if (!string.IsNullOrWhiteSpace(id))
                                {
                                    requiredTaskIds.Add(id.Trim());
                                }
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Fallback to CSV
                }
            }
            else
            {
                requiredTaskIds.AddRange(
                    playbookTasksJson.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                );
            }

            if (requiredTaskIds.Count > 0)
            {
                string? completedCsv = null;
                context.RecordFields?.TryGetValue("completedPlaybookTasks", out completedCsv);
                completedCsv ??=
                    context.RecordFields != null
                    && context.RecordFields.TryGetValue("completedPlaybookTaskIds", out var c2)
                        ? c2
                        : null;

                if (!string.IsNullOrWhiteSpace(completedCsv))
                {
                    var completedSet = completedCsv.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    );
                    var missingTask = requiredTaskIds.FirstOrDefault(reqId =>
                        !completedSet.Contains(reqId, StringComparer.OrdinalIgnoreCase)
                    );
                    if (missingTask is not null)
                    {
                        return Blocked(
                            "CRM_STAGE_PLAYBOOK_INCOMPLETE",
                            $"Mandatory stage playbook task '{missingTask}' must be completed before advancing.",
                            matched,
                            toStage,
                            isBackward,
                            requiresReason,
                            requiresAuditNote,
                            promptFields
                        );
                    }
                    return null;
                }
            }
        }

        if (!context.AllActivitiesCompleted)
        {
            return Blocked(
                "CRM_STAGE_PLAYBOOK_INCOMPLETE",
                "All mandatory stage playbook tasks must be completed before advancing.",
                matched,
                toStage,
                isBackward,
                requiresReason,
                requiresAuditNote,
                promptFields
            );
        }

        return null;
    }
}
