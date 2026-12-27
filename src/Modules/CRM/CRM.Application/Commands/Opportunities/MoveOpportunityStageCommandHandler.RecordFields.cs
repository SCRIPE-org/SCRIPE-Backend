using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Record fields builder and exit checklist parsing for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    internal static Dictionary<string, string?> BuildOpportunityRecordFields(
        CrmOpportunity opportunity
    )
    {
        var fields = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["estimatedAmount"] = opportunity.EstimatedAmount.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            ),
            ["primaryContactRole"] = opportunity.PrimaryContactRole,
            ["solutionFitConfirmed"] = opportunity.SolutionFitConfirmed ? "true" : "false",
            ["canonicalContactId"] = opportunity.CanonicalContactId?.ToString(),
            ["accountId"] = opportunity.AccountId?.ToString(),
            ["ownerUserId"] =
                opportunity.OwnerUserId.HasValue && opportunity.OwnerUserId.Value != Guid.Empty
                    ? opportunity.OwnerUserId.Value.ToString()
                    : null,
            ["targetCloseDate"] = opportunity.TargetCloseDate?.ToString("O"),
            ["expectedCloseDate"] = opportunity.TargetCloseDate?.ToString("O"),
            ["closeNotes"] = opportunity.CloseNotes,
            ["lossReasonCode"] = opportunity.LossReasonCode,
            ["competitorName"] = opportunity.CompetitorName,
        };

        var protectedSystemKeys = new HashSet<string>(
            ReservedWorkflowEvaluationKeys,
            StringComparer.OrdinalIgnoreCase
        );
        foreach (var key in fields.Keys)
        {
            protectedSystemKeys.Add(key);
        }
        foreach (var key in Common.PermittedExitFieldKeys.All)
        {
            protectedSystemKeys.Add(key);
        }

        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(opportunity.ExitChecklistJson);
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (ReservedWorkflowEvaluationKeys.Contains(prop.Name))
                        {
                            continue;
                        }

                        if (
                            prop.Value.ValueKind == System.Text.Json.JsonValueKind.Object
                            && string.Equals(
                                prop.Name,
                                "customFields",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            foreach (var cf in prop.Value.EnumerateObject())
                            {
                                var val = cf.Value.ToString();
                                fields[$"custom:{cf.Name}"] = val;
                                if (!protectedSystemKeys.Contains(cf.Name))
                                {
                                    fields[cf.Name] = val;
                                }
                            }
                        }
                        else if (
                            string.Equals(
                                prop.Name,
                                "contactId",
                                StringComparison.OrdinalIgnoreCase
                            )
                            || string.Equals(
                                prop.Name,
                                "discountPercent",
                                StringComparison.OrdinalIgnoreCase
                            )
                            || string.Equals(
                                prop.Name,
                                "nextStepSummary",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            fields[prop.Name] = prop.Value.ToString();
                        }
                        else
                        {
                            var val = prop.Value.ToString();
                            var normalizedCustomKey = prop.Name.StartsWith(
                                "custom:",
                                StringComparison.OrdinalIgnoreCase
                            )
                                ? prop.Name
                                : $"custom:{prop.Name}";
                            fields[normalizedCustomKey] = val;
                            if (!protectedSystemKeys.Contains(prop.Name))
                            {
                                fields[prop.Name] = val;
                            }
                        }
                    }
                }
            }
            catch (System.Text.Json.JsonException)
            {
                // Ignore malformed JSON
            }
        }

        return fields;
    }
}
