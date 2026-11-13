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
            ["partyId"] = opportunity.PartyId?.ToString(),
            ["accountId"] = opportunity.AccountId?.ToString(),
            ["targetCloseDate"] = opportunity.TargetCloseDate?.ToString("O"),
            ["closeNotes"] = opportunity.CloseNotes,
            ["lossReasonCode"] = opportunity.LossReasonCode,
            ["competitorName"] = opportunity.CompetitorName,
        };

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
                                if (ReservedWorkflowEvaluationKeys.Contains(cf.Name))
                                {
                                    continue;
                                }

                                var val = cf.Value.ToString();
                                fields[cf.Name] = val;
                                fields[$"custom:{cf.Name}"] = val;
                            }
                        }
                        else
                        {
                            var val = prop.Value.ToString();
                            fields[prop.Name] = val;
                            if (
                                !prop.Name.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                            )
                            {
                                fields[$"custom:{prop.Name}"] = val;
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
