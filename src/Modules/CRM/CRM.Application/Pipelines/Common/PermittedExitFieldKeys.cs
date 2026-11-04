namespace CRM.Application.Pipelines.Common;

/// <summary>
/// Permitted field keys for pipeline stage exit gates (C1-B2).
/// </summary>
public static class PermittedExitFieldKeys
{
    public const string EstimatedAmount = "estimatedAmount";
    public const string TargetCloseDate = "targetCloseDate";
    public const string PartyId = "partyId";
    public const string PrimaryContactRole = "primaryContactRole";
    public const string SolutionFitConfirmed = "solutionFitConfirmed";

    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        EstimatedAmount,
        TargetCloseDate,
        PartyId,
        PrimaryContactRole,
        SolutionFitConfirmed
    };

    public static bool IsPermitted(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (All.Contains(key))
        {
            return true;
        }

        if (key.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
        {
            var customKey = key.Substring("custom:".Length);
            return customKey.Length is >= 2 and <= 64
                   && customKey.All(c => char.IsLetterOrDigit(c) || c is '_' or '-');
        }

        return false;
    }
}
