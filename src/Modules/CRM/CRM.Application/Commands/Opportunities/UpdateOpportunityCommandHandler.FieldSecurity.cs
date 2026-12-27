using Core.Application.Common;
using Core.Application.Localization;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Field-level security (FLS) write validation helpers for <see cref="UpdateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
{
    private async Task<(
        Error? FlsError,
        bool IsTargetCloseDateRestricted
    )> ValidateWriteFieldRestrictionsAsync(UpdateOpportunityCommand request, CancellationToken ct)
    {
        if (_currentUser.IsSystemProtectedUser)
        {
            return (null, false);
        }

        var restrictedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolvedRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        foreach (var rf in resolvedRestricted)
        {
            restrictedSet.Add(rf);
        }

        var violatedField = FindSubmittedRestrictedField(request, restrictedSet);
        if (violatedField is not null)
        {
            return (
                Error.Forbidden(
                    ErrorCodes.FieldRestricted,
                    "Write access denied for restricted fields on crm.opportunities."
                ),
                false
            );
        }

        var isTargetCloseDateRestricted =
            restrictedSet.Contains("targetCloseDate")
            || restrictedSet.Contains("expectedCloseDate");

        return (null, isTargetCloseDateRestricted);
    }

    private static string? FindSubmittedRestrictedField(
        UpdateOpportunityCommand request,
        IReadOnlySet<string> restrictedFields
    )
    {
        if (restrictedFields.Count == 0)
            return null;

        if (request.Title is not null && restrictedFields.Contains("title"))
            return "title";

        if (request.EstimatedAmount.HasValue && restrictedFields.Contains("estimatedAmount"))
            return "estimatedAmount";

        if (request.CurrencyCode is not null && restrictedFields.Contains("currencyCode"))
            return "currencyCode";

        if (
            request.TargetCloseDate.HasValue
            && (
                restrictedFields.Contains("targetCloseDate")
                || restrictedFields.Contains("expectedCloseDate")
            )
        )
        {
            return "targetCloseDate";
        }

        if (request.DealKind.HasValue && restrictedFields.Contains("dealKind"))
            return "dealKind";

        if (request.AccountId is not null && restrictedFields.Contains("accountId"))
            return "accountId";

        if (request.CanonicalContactId is not null && restrictedFields.Contains("canonicalContactId"))
            return "canonicalContactId";

        return null;
    }
}
