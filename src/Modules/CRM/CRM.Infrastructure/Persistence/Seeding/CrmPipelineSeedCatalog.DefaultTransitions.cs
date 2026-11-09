using System.Text.Json;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Default deal transition JSON builder for <see cref="CrmPipelineSeedCatalog"/>.
/// </summary>
public static partial class CrmPipelineSeedCatalog
{
    /// <summary>
    /// Builds the default deal pipeline transition definitions as JSON.
    /// </summary>
    public static string BuildDefaultDealPipelineTransitionsJson()
    {
        var items = new object[]
        {
            new
            {
                id = "tr-deal-disc-qual",
                nameEn = "Qualify Deal",
                nameAr = "تأهيل الصفقة",
                fromStageKey = "default.discovery",
                fromStageKeys = new[] { "default.discovery" },
                toStageKey = "default.qualification",
                direction = "forward",
                domainEventKey = "DealQualifiedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = false,
                    requireEstimatedAmountPositive = false,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = Array.Empty<string>(),
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-qual-disc",
                nameEn = "Return to Discovery",
                nameAr = "إرجاع للاستكشاف",
                fromStageKey = "default.qualification",
                fromStageKeys = new[] { "default.qualification" },
                toStageKey = "default.discovery",
                direction = "backward",
                domainEventKey = "DealReturnedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = true,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = false,
                    requireEstimatedAmountPositive = false,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = Array.Empty<string>(),
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-qual-sol",
                nameEn = "Confirm Solution Fit",
                nameAr = "تأكيد ملاءمة الحل",
                fromStageKey = "default.qualification",
                fromStageKeys = new[] { "default.qualification" },
                toStageKey = "default.solution_fit",
                direction = "forward",
                domainEventKey = "SolutionFitConfirmedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = false,
                    requireEstimatedAmountPositive = false,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = Array.Empty<string>(),
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-sol-prop",
                nameEn = "Submit Proposal",
                nameAr = "تقديم عرض السعر",
                fromStageKey = "default.solution_fit",
                fromStageKeys = new[] { "default.solution_fit" },
                toStageKey = "default.proposal",
                direction = "forward",
                domainEventKey = "ProposalSubmittedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[]
                    {
                        "solutionFitConfirmed",
                        "partyId",
                        "estimatedAmount",
                    },
                    triggerDealConversion = false,
                    autoCreateWorkTask = true,
                },
            },
            new
            {
                id = "tr-deal-prop-neg",
                nameEn = "Enter Negotiation",
                nameAr = "بدء التفاوض",
                fromStageKey = "default.proposal",
                fromStageKeys = new[] { "default.proposal" },
                toStageKey = "default.negotiation",
                direction = "forward",
                domainEventKey = "NegotiationStartedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = true,
                    requiredFieldKeys = new[] { "partyId", "targetCloseDate" },
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-neg-prop",
                nameEn = "Revise Proposal",
                nameAr = "مراجعة العرض",
                fromStageKey = "default.negotiation",
                fromStageKeys = new[] { "default.negotiation" },
                toStageKey = "default.proposal",
                direction = "backward",
                domainEventKey = "ProposalRevisedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = true,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedParty = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[] { "partyId" },
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
        };
        return JsonSerializer.Serialize(items);
    }
}
