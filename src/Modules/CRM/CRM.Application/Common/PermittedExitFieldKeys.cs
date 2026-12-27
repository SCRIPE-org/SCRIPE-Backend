namespace CRM.Application.Common;

/// <summary>
/// Permitted field keys for pipeline stage exit gates (C1-B2).
/// </summary>
public static class PermittedExitFieldKeys
{
    public const string EstimatedAmount = "estimatedAmount";
    public const string TargetCloseDate = "targetCloseDate";
    public const string ExpectedCloseDate = "expectedCloseDate";
    public const string CanonicalContactId = "canonicalContactId";
    public const string ContactId = "contactId";
    public const string AccountId = "accountId";
    public const string OwnerUserId = "ownerUserId";
    public const string DiscountPercent = "discountPercent";
    public const string NextStepSummary = "nextStepSummary";
    public const string LossReason = "lossReason";
    public const string PrimaryContactRole = "primaryContactRole";
    public const string SolutionFitConfirmed = "solutionFitConfirmed";

    public const string TransitionReason = "transitionReason";
    public const string QualificationNotes = "qualificationNotes";
    public const string DisqualificationReasonCode = "disqualificationReasonCode";
    public const string TriggerDealConversion = "triggerDealConversion";
    public const string AutoCreateTask = "autoCreateTask";

    public const string LeadPhoneOrEmail = "leadPhoneOrEmail";
    public const string LeadSource = "leadSource";
    public const string LeadSourceChannel = "leadSourceChannel";
    public const string LeadBantNotes = "leadBantNotes";
    public const string LeadAccountOrContact = "leadAccountOrContact";

    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        EstimatedAmount,
        TargetCloseDate,
        ExpectedCloseDate,
        CanonicalContactId,
        ContactId,
        AccountId,
        OwnerUserId,
        DiscountPercent,
        NextStepSummary,
        LossReason,
        PrimaryContactRole,
        SolutionFitConfirmed,
        TransitionReason,
        QualificationNotes,
        DisqualificationReasonCode,
        TriggerDealConversion,
        AutoCreateTask,
        LeadPhoneOrEmail,
        LeadSource,
        LeadSourceChannel,
        LeadBantNotes,
        LeadAccountOrContact,
    };

    private static readonly string[] PermittedPrefixes =
    {
        "custom:",
        "rule:",
        "action:",
        "restrict:",
        "input:",
        "validate:",
    };

    public static bool IsValid(string? key) => IsPermitted(key);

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

        foreach (var prefix in PermittedPrefixes)
        {
            if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var suffix = key.Substring(prefix.Length);
                return suffix.Length is >= 1 and <= 64
                    && suffix.All(c => char.IsLetterOrDigit(c) || c is '_' or '-' or '.');
            }
        }

        return false;
    }
}
