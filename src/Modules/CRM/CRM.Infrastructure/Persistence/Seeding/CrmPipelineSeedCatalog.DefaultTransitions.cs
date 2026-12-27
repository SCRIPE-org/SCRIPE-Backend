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
                sourcePort = "right-2",
                targetPort = "left-2",
                domainEventKey = "DealQualifiedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = false,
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
                sourcePort = "bottom-2",
                targetPort = "bottom-2",
                domainEventKey = "DealReturnedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = false,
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
                sourcePort = "right-2",
                targetPort = "left-2",
                domainEventKey = "SolutionFitConfirmedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = false,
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
                sourcePort = "right-2",
                targetPort = "left-2",
                domainEventKey = "ProposalSubmittedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[]
                    {
                        "solutionFitConfirmed",
                        "canonicalContactId",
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
                sourcePort = "right-2",
                targetPort = "left-2",
                domainEventKey = "NegotiationStartedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = true,
                    requiredFieldKeys = new[] { "canonicalContactId", "targetCloseDate" },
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
                sourcePort = "bottom-2",
                targetPort = "bottom-2",
                domainEventKey = "ProposalRevisedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = Array.Empty<string>(),
                    requireVerifiedContact = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[] { "canonicalContactId" },
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-neg-won",
                nameEn = "Close as Won",
                nameAr = "إغلاق كصفقة رابحة",
                fromStageKey = "default.negotiation",
                fromStageKeys = new[]
                {
                    "default.solution_fit",
                    "default.proposal",
                    "default.negotiation",
                },
                toStageKey = "default.closed_won",
                direction = "forward",
                sourcePort = "right-2",
                targetPort = "left-2",
                domainEventKey = "DealWonEvent",
                rules = new
                {
                    allowRollback = false,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = new[] { "closeNotes" },
                    requireVerifiedContact = true,
                    requireEstimatedAmountPositive = true,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[] { "canonicalContactId" },
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-any-lost",
                nameEn = "Close as Lost",
                nameAr = "إغلاق كصفقة خاسرة",
                fromStageKey = "*",
                fromStageKeys = new[] { "*" },
                toStageKey = "default.closed_lost",
                direction = "forward",
                sourcePort = "right-3",
                targetPort = "left-2",
                domainEventKey = "DealLostEvent",
                rules = new
                {
                    allowRollback = false,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = false,
                    promptFields = new[] { "lossReasonCode", "closeNotes" },
                    requireVerifiedContact = false,
                    requireEstimatedAmountPositive = false,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = new[] { "lossReasonCode" },
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
            new
            {
                id = "tr-deal-lost-disc",
                nameEn = "Reopen Deal",
                nameAr = "إعادة فتح الصفقة",
                fromStageKey = "default.closed_lost",
                fromStageKeys = new[] { "default.closed_lost" },
                toStageKey = "default.discovery",
                direction = "forward",
                sourcePort = "bottom-2",
                targetPort = "bottom-1",
                domainEventKey = "DealReopenedEvent",
                rules = new
                {
                    allowRollback = true,
                    requiredPermission = (string?)null,
                    blockIfLinkedDealProgressed = false,
                    promptForComment = true,
                    promptFields = new[] { "reason", "stageTransitionNote" },
                    requireVerifiedContact = false,
                    requireEstimatedAmountPositive = false,
                    requireTargetCloseDate = false,
                    requiredFieldKeys = Array.Empty<string>(),
                    triggerDealConversion = false,
                    autoCreateWorkTask = false,
                },
            },
        };
        return JsonSerializer.Serialize(items);
    }
}
