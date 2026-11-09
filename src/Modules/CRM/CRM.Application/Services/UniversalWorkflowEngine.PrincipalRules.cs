using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Stage playbook and principal authorization rule evaluators for <see cref="UniversalWorkflowEngine"/>.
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

    private static bool EvaluateRolesAndPermissionsRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        out string requiredTokenDesc
    )
    {
        var principalsCsv =
            GetParam(rule, "principals") ?? GetParam(rule, "roles") ?? GetParam(rule, "role");
        var permissionsCsv = GetParam(rule, "permissions") ?? GetParam(rule, "permission");
        var quorum = GetParam(rule, "quorum") ?? "any";

        var tokens = new List<string>();
        if (!string.IsNullOrWhiteSpace(principalsCsv))
        {
            tokens.AddRange(
                principalsCsv.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            );
        }
        if (!string.IsNullOrWhiteSpace(permissionsCsv))
        {
            tokens.AddRange(
                permissionsCsv.Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                )
            );
        }

        requiredTokenDesc = string.Join(", ", tokens);
        if (tokens.Count == 0)
        {
            return true;
        }

        return string.Equals(quorum, "all", StringComparison.OrdinalIgnoreCase)
            ? tokens.All(t => IsPrincipalOrPermissionSatisfied(t, context))
            : tokens.Any(t => IsPrincipalOrPermissionSatisfied(t, context));
    }

    private static bool IsPrincipalOrPermissionSatisfied(
        string token,
        WorkflowEvaluationContext context
    )
    {
        if (string.Equals(token, "principal:record.owner", StringComparison.OrdinalIgnoreCase))
        {
            if (
                context.ActorUserId.HasValue
                && context.RecordOwnerUserId.HasValue
                && context.ActorUserId.Value == context.RecordOwnerUserId.Value
            )
            {
                return true;
            }
        }
        else if (
            string.Equals(token, "principal:record.creator", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                context.ActorUserId.HasValue
                && context.RecordCreatorUserId.HasValue
                && context.ActorUserId.Value == context.RecordCreatorUserId.Value
            )
            {
                return true;
            }
        }
        else if (
            string.Equals(
                token,
                "principal:record.owner_manager",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            if (
                context.ActorUserId.HasValue
                && context.OwnerManagerUserId.HasValue
                && context.ActorUserId.Value == context.OwnerManagerUserId.Value
            )
            {
                return true;
            }
        }
        else if (
            string.Equals(token, "principal:record.team_lead", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (
                context.ActorUserId.HasValue
                && context.TeamLeadUserId.HasValue
                && context.ActorUserId.Value == context.TeamLeadUserId.Value
            )
            {
                return true;
            }
        }
        else if (
            string.Equals(
                token,
                "principal:record.not_last_actor",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return !context.ActorUserId.HasValue
                || !context.LastTransitionActorUserId.HasValue
                || context.ActorUserId.Value != context.LastTransitionActorUserId.Value;
        }

        if (
            context.UserPermissions != null
            && context.UserPermissions.Contains(token, StringComparer.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        if (context.UserRoles != null)
        {
            if (context.UserRoles.Contains(token, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }

            var bareRole =
                token.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase)
                    ? token.Substring("pipe_role:".Length)
                : token.StartsWith("role:", StringComparison.OrdinalIgnoreCase)
                    ? token.Substring("role:".Length)
                : token;
            if (
                context.UserRoles.Contains(bareRole, StringComparer.OrdinalIgnoreCase)
                || context.UserRoles.Contains(
                    $"pipe_role:{bareRole}",
                    StringComparer.OrdinalIgnoreCase
                )
                || context.UserRoles.Contains($"role:{bareRole}", StringComparer.OrdinalIgnoreCase)
                || context.UserRoles.Contains(
                    $"CRM_{bareRole.ToUpperInvariant()}",
                    StringComparer.OrdinalIgnoreCase
                )
            )
            {
                return true;
            }
        }

        return false;
    }
}
