using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Stage playbook and principal authorization rule evaluators for <see cref="UniversalWorkflowEngine"/>.
/// </summary>
public sealed partial class UniversalWorkflowEngine
{
    private static bool EvaluateRolesAndPermissionsRule(
        WorkflowRuleSpec rule,
        WorkflowEvaluationContext context,
        out string requiredTokenDesc
    )
    {
        var principalsCsv = GetParam(rule, "principals")
            ?? GetParam(rule, "roles")
            ?? GetParam(rule, "role");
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
            string.Equals(token, "principal:pipeline.manager", StringComparison.OrdinalIgnoreCase)
        )
        {
            if (context.IsPipelineManager)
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
