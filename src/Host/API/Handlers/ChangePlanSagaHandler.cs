using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Application.Commands.Subscriptions.CancelPendingSignupCheckout;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.Handlers;

/// <summary>
/// Represents the ChangePlanSagaCommand type.
/// </summary>
public sealed record ChangePlanSagaCommand(
    string SignupRef,
    string NewEditionId,
    string? BillingCycle,
    string? SubmittedCurrency,
    string? IpAddress,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : ICommand<ChangePlanSagaResult>;

/// <summary>
/// Represents the ChangePlanSagaResult type.
/// </summary>
public sealed record ChangePlanSagaResult(string CheckoutUrl);

/// <summary>
/// Represents the ChangePlanSagaCommandHandler type.
/// </summary>
public sealed class ChangePlanSagaCommandHandler(
    ISender mediator,
    IPublicEditionProvider editionProvider,
    IGeoLocationService geoLocation,
    IOptions<GeoIpOptions> geoOptions,
    ILogger<ChangePlanSagaCommandHandler> logger
) : IRequestHandler<ChangePlanSagaCommand, Result<ChangePlanSagaResult>>
{
    public async Task<Result<ChangePlanSagaResult>> Handle(
        ChangePlanSagaCommand command,
        CancellationToken ct
    )
    {
        // â”€â”€ 1. Reset the Identity session â”€â”€
        var prepareResult = await mediator.Send(
            new PrepareChangePlanCommand(command.SignupRef),
            ct
        );

        if (!prepareResult.IsSuccess)
            return Result.Failure<ChangePlanSagaResult>(prepareResult.Error);

        var prep = prepareResult.Value;

        // â”€â”€ 2. Cancel old Entitlements sub + Stripe session (best-effort) â”€â”€
        if (
            !string.IsNullOrEmpty(prep.SubscriptionId)
            || !string.IsNullOrEmpty(prep.OldCheckoutSessionId)
        )
        {
            await mediator.Send(
                new CancelPendingSignupCheckoutCommand(
                    prep.SubscriptionId,
                    prep.OldCheckoutSessionId
                ),
                ct
            );
        }

        // â”€â”€ 3. Resolve country code and checkout mode for the new edition â”€â”€
        var country = GeoIpApplicationHelper.DetectCountry(
            command.CfCountryHeader,
            command.XCountryCodeHeader,
            command.DebugCountryHeaderOrQuery,
            geoOptions.Value,
            command.IsCloudflareOriginVerified
        );

        if (string.IsNullOrWhiteSpace(country))
        {
            country = await geoLocation.GetCountryFromIpAsync(command.IpAddress, ct);
        }

        var checkoutMode = "checkout";
        var expectedCurrency = CountryCurrencyMap.Resolve(country);
        var currency = expectedCurrency.ToString();

        if (
            !string.IsNullOrWhiteSpace(command.SubmittedCurrency)
            && !string.Equals(
                command.SubmittedCurrency,
                currency,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            logger.LogWarning(
                "ChangePlanSaga: Currency mismatch. Submitted: {Submitted}, Locked: {Locked} for Country: {Country}. Enforcing locked currency.",
                command.SubmittedCurrency,
                currency,
                country
            );
        }

        try
        {
            var editions = await editionProvider.GetPublicEditionsAsync(null, currency, "en", ct);
            var matchingEdition = editions?.FirstOrDefault(e =>
                e.Id.Equals(command.NewEditionId, StringComparison.OrdinalIgnoreCase)
            );
            if (matchingEdition != null)
                checkoutMode = matchingEdition.CheckoutMode?.ToLowerInvariant() ?? "checkout";
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "ChangePlanSaga: failed to resolve checkout mode for edition {EditionId}; defaulting to 'checkout'",
                command.NewEditionId
            );
        }

        if (checkoutMode is "free" or "contact-sales")
            return Result.Failure<ChangePlanSagaResult>(
                Error.Validation(
                    "invalid_edition",
                    "This edition cannot be selected via change-plan. Use register or contact-sales."
                )
            );

        // â”€â”€ 4. Create new Entitlements subscription + Stripe session â”€â”€
        var assignResult = await mediator.Send(
            new AssignEditionSelfServiceCommand(
                TenantId: prep.TenantId,
                EditionId: command.NewEditionId,
                Currency: expectedCurrency,
                BillingCycle: command.BillingCycle,
                CheckoutMode: checkoutMode,
                CustomerEmail: prep.CustomerEmail
            ),
            ct
        );

        if (!assignResult.IsSuccess)
        {
            logger.LogError(
                "ChangePlanSaga: edition assignment failed for tenant {TenantId}: {Error}",
                prep.TenantId,
                assignResult.Error.Message
            );
            return Result.Failure<ChangePlanSagaResult>(
                Error.Problem(
                    "checkout_init_failed",
                    "Unable to initialize checkout. Please try again in a few moments."
                )
            );
        }

        var assign = assignResult.Value;
        if (
            string.IsNullOrEmpty(assign.CheckoutUrl)
            || string.IsNullOrEmpty(assign.CheckoutSessionId)
        )
        {
            logger.LogError(
                "ChangePlanSaga: assign succeeded but returned no checkout URL for tenant {TenantId}.",
                prep.TenantId
            );
            return Result.Failure<ChangePlanSagaResult>(
                Error.Problem("checkout_init_failed", "Unable to initialize checkout.")
            );
        }

        // â”€â”€ 5. Attach new checkout to the SignupSession â”€â”€
        var attachResult = await mediator.Send(
            new AttachCheckoutToSignupSessionCommand(
                SignupRef: command.SignupRef,
                CheckoutSessionId: assign.CheckoutSessionId,
                SubscriptionId: assign.SubscriptionId,
                BillingCycle: command.BillingCycle,
                Currency: currency
            ),
            ct
        );

        if (!attachResult.IsSuccess)
        {
            logger.LogError(
                "ChangePlanSaga: failed to attach checkout {SessionId} to session: {Error}",
                assign.CheckoutSessionId,
                attachResult.Error.Message
            );

            // Compensate: cancel the just-created subscription + session
            await mediator.Send(
                new CancelPendingSignupCheckoutCommand(
                    assign.SubscriptionId,
                    assign.CheckoutSessionId
                ),
                ct
            );

            return Result.Failure<ChangePlanSagaResult>(
                Error.Problem(
                    "checkout_init_failed",
                    "Unable to complete plan change. Please try again."
                )
            );
        }

        return Result<ChangePlanSagaResult>.Success(new ChangePlanSagaResult(assign.CheckoutUrl));
    }
}
