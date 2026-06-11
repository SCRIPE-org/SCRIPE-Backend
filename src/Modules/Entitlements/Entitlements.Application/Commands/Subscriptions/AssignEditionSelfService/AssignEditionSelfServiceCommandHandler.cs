using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using AstraFlow.Mediator;

namespace Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;

/// <summary>
/// Delegates to AssignEditionCommandHandler.Handle() directly,
/// bypassing the AstraFlow pipeline (feature check, authorization).
/// Pipeline behaviors run on THIS command instead, which does NOT
/// implement IRequireFeature — so the feature check is skipped.
/// </summary>
public sealed class AssignEditionSelfServiceCommandHandler(
    AssignEditionCommandHandler coreHandler
) : IRequestHandler<AssignEditionSelfServiceCommand, Result<string>>
{
    public Task<Result<string>> Handle(
        AssignEditionSelfServiceCommand request, CancellationToken ct)
    {
        // Convert to the internal command with self-service defaults
        var internalCommand = new AssignEditionCommand(
            TenantId: request.TenantId,
            EditionId: request.EditionId,
            Type: null,                       // Auto-resolve from edition
            EndDate: null,                    // Computed by handler
            ExpiryBehavior: ExpiryBehavior.Fallback,
            Currency: request.Currency,
            PromoCode: request.PromoCode,
            PromotionId: null,
            SkipPayment: false                // Self-service NEVER skips
        );

        // Call handler directly — bypasses pipeline behaviors
        // (which is correct: pipeline runs on the OUTER command)
        return coreHandler.Handle(internalCommand, ct);
    }
}
