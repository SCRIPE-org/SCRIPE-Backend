using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Helpers;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace API.Handlers;

/// <summary>
/// Represents the RegisterSelfServiceSagaCommand type.
/// </summary>
public sealed record RegisterSelfServiceSagaCommand(
    SelfServiceSignupRequest Request,
    string? IpAddress,
    string? UserAgent,
    string? CfCountryHeader,
    string? XCountryCodeHeader,
    string? DebugCountryHeaderOrQuery,
    bool IsCloudflareOriginVerified
) : ICommand<SelfServiceSignupResult>;

/// <summary>
/// Represents the RegisterSelfServiceSagaCommandHandler type.
/// </summary>
public sealed class RegisterSelfServiceSagaCommandHandler(
    ISender mediator,
    IPublicEditionProvider editionProvider,
    IIdEncryptionService idEncryption,
    IAdminRepository adminRepository,
    IJwtService jwtService,
    IAdminSecurityService adminSecurityService,
    IAdminPermissionCache permissionCache,
    IMapper mapper,
    IGeoLocationService geoLocation,
    IOptions<GeoIpOptions> geoOptions,
    ILogger<RegisterSelfServiceSagaCommandHandler> logger
) : IRequestHandler<RegisterSelfServiceSagaCommand, Result<SelfServiceSignupResult>>
{
    public async Task<Result<SelfServiceSignupResult>> Handle(
        RegisterSelfServiceSagaCommand command,
        CancellationToken ct
    )
    {
        var body = command.Request;

        // â”€â”€ Resolve country code and checkout mode from the edition â”€â”€
        // SECURITY: the billing currency is derived from the SERVER-detected country only.
        // The client-submitted body.Region is NOT trusted here — otherwise a caller could
        // submit any region to obtain a cheaper hand-set local price (currency arbitrage).
        // NOTE: the server-detected `country` below is threaded through as Region on
        // RegisterTenantSelfServiceCommand, but nothing currently persists it — Tenant and
        // TenantSettings have no Region/Country column today. It is computed for
        // billing-currency resolution only; do not assume it is stored anywhere.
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

        var checkoutMode = "free";
        var expectedCurrency = CountryCurrencyMap.Resolve(country);
        var currency = expectedCurrency.ToString();

        if (!string.IsNullOrWhiteSpace(body.EditionId))
        {
            var targetEditionGuid = idEncryption.TryDecrypt(body.EditionId) ?? Guid.Empty;
            if (targetEditionGuid == Guid.Empty)
            {
                return Result.Failure<SelfServiceSignupResult>(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        "Selected edition is invalid or unavailable for self-service signup."
                    )
                );
            }

            try
            {
                var lang = body.DefaultLocale ?? "en";
                var editions = await editionProvider.GetPublicEditionsAsync(
                    null,
                    currency,
                    lang,
                    ct
                );
                var matchingEdition = editions?.FirstOrDefault(e =>
                {
                    var guid = idEncryption.TryDecrypt(e.Id) ?? Guid.Empty;
                    return guid == targetEditionGuid;
                });

                if (matchingEdition is null)
                {
                    return Result.Failure<SelfServiceSignupResult>(
                        Error.Validation(
                            ErrorCodes.InvalidId,
                            "Selected edition is invalid or unavailable for self-service signup."
                        )
                    );
                }

                checkoutMode = matchingEdition.CheckoutMode?.ToLowerInvariant() ?? "free";
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "RegisterSaga: failed to resolve checkout mode for EditionId {EditionId}",
                    body.EditionId
                );
                return Result.Failure<SelfServiceSignupResult>(
                    Error.Problem(
                        "edition_resolution_failed",
                        "Unable to validate the selected edition. Please try again."
                    )
                );
            }
        }

        // Reject contact-sales editions early
        if (checkoutMode == "contact-sales")
        {
            return Result.Failure<SelfServiceSignupResult>(
                Error.Validation(
                    "contact_sales_required",
                    "This edition requires a sales conversation. Use POST /auth/signup/contact-sales instead."
                )
            );
        }

        var result = await mediator.Send(
            new RegisterTenantSelfServiceCommand(
                EditionId: body.EditionId,
                BillingCycle: body.BillingCycle,
                Currency: currency,
                FullName: body.FullName,
                Email: body.Email,
                Password: body.Password,
                AcceptTerms: body.AcceptTerms,
                MarketingOptIn: body.MarketingOptIn,
                EmailVerificationToken: body.EmailVerificationToken,
                WorkspaceName: body.WorkspaceName,
                Subdomain: body.Subdomain,
                Username: body.Username,
                Region: country,
                DefaultLocale: body.DefaultLocale,
                Timezone: body.Timezone,
                DeviceInfo: command.UserAgent,
                IpAddress: command.IpAddress,
                CheckoutMode: checkoutMode,
                BusinessType: body.BusinessType,
                TeamSize: body.TeamSize,
                PrimaryPriority: body.PrimaryPriority
            ),
            ct
        );

        if (!result.IsSuccess)
            return Result.Failure<SelfServiceSignupResult>(result.Error);

        // â”€â”€ Saga Phase 2: Assign Edition (Entitlements) â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
        if (!string.IsNullOrWhiteSpace(body.EditionId))
        {
            try
            {
                var assignResult = await mediator.Send(
                    new AssignEditionSelfServiceCommand(
                        TenantId: result.Value.TenantId!, // Already encrypted from handler
                        EditionId: body.EditionId,
                        Currency: expectedCurrency,
                        BillingCycle: body.BillingCycle,
                        CheckoutMode: checkoutMode,
                        CustomerEmail: body.Email
                    ),
                    ct
                );

                if (!assignResult.IsSuccess)
                {
                    logger.LogWarning(
                        "Self-service: edition assignment failed for tenant {TenantId}: {Error}. "
                            + "Mode: {Mode}",
                        result.Value.TenantId,
                        assignResult.Error.Message,
                        result.Value.Mode
                    );

                    // Compensate Phase 1 in ANY mode so no orphaned active/pending tenant remains without its edition
                    await CompensatePhase1Async(result.Value.SignupRef, ct);
                    return Result.Failure<SelfServiceSignupResult>(
                        result.Value.Mode == "checkout"
                            ? Error.Problem(
                                "checkout_init_failed",
                                "Unable to initialize checkout. Please try again in a few moments."
                            )
                            : assignResult.Error
                    );
                }
                else if (result.Value.Mode == "checkout")
                {
                    var assign = assignResult.Value;
                    if (
                        string.IsNullOrEmpty(assign.CheckoutUrl)
                        || string.IsNullOrEmpty(assign.CheckoutSessionId)
                    )
                    {
                        logger.LogError(
                            "Self-service: assign succeeded but returned no checkout URL for tenant {TenantId}.",
                            result.Value.TenantId
                        );
                        await CompensatePhase1Async(result.Value.SignupRef, ct);
                        return Result.Failure<SelfServiceSignupResult>(
                            Error.Problem(
                                "checkout_init_failed",
                                "Unable to initialize checkout. Please try again in a few moments."
                            )
                        );
                    }

                    // Wire the correlation key into the SignupSession (Pending â†’ AwaitingPayment)
                    var attachResult = await mediator.Send(
                        new AttachCheckoutToSignupSessionCommand(
                            SignupRef: result.Value.SignupRef!,
                            CheckoutSessionId: assign.CheckoutSessionId,
                            SubscriptionId: assign.SubscriptionId,
                            BillingCycle: body.BillingCycle,
                            Currency: currency
                        ),
                        ct
                    );

                    if (!attachResult.IsSuccess)
                    {
                        // Without the attach, the webhook can never activate this signup — abort cleanly
                        logger.LogError(
                            "Self-service: failed to attach checkout {SessionId} to signup session: {Error}",
                            assign.CheckoutSessionId,
                            attachResult.Error.Message
                        );
                        await CompensatePhase1Async(result.Value.SignupRef, ct);
                        return Result.Failure<SelfServiceSignupResult>(
                            Error.Problem(
                                "checkout_init_failed",
                                "Unable to initialize checkout. Please try again in a few moments."
                            )
                        );
                    }

                    return Result<SelfServiceSignupResult>.Success(
                        result.Value with
                        {
                            CheckoutUrl = assign.CheckoutUrl,
                        }
                    );
                }
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Self-service: edition assignment threw an exception for tenant {TenantId}. Mode: {Mode}",
                    result.Value.TenantId,
                    result.Value.Mode
                );

                await CompensatePhase1Async(result.Value.SignupRef, ct);
                return Result.Failure<SelfServiceSignupResult>(
                    Error.Problem(
                        result.Value.Mode == "checkout"
                            ? "checkout_init_failed"
                            : "edition_assign_failed",
                        "Unable to initialize subscription. Please try again."
                    )
                );
            }
        }

        if (result.Value.Mode == "active" && result.Value.UserProfile != null)
        {
            var adminId = idEncryption.TryDecrypt(result.Value.UserProfile.Id) ?? Guid.Empty;
            if (adminId != Guid.Empty)
            {
                var adminWithRoles = await adminRepository.GetWithRolesAsync(adminId, ct);
                if (adminWithRoles != null)
                {
                    var tokenData = adminSecurityService.ExtractTokenData(adminWithRoles);

                    // Prime/refresh the cache with the updated roles/permissions
                    permissionCache.PrimeCache(
                        adminId,
                        tokenData.Roles,
                        tokenData.Permissions,
                        tokenData.RestrictedFields,
                        tokenData.PermissionScopes,
                        tokenData.IsSystemProtectedAdmin
                    );

                    var accessToken = jwtService.GenerateAdminToken(
                        adminId,
                        body.Email,
                        tokenData.TenantId,
                        tokenData.HierarchyPath,
                        false
                    );

                    var userProfile = mapper.Map<Identity.Application.DTOs.Admin.AdminResponse>(
                        adminWithRoles
                    );

                    return Result<SelfServiceSignupResult>.Success(
                        result.Value with
                        {
                            AccessToken = accessToken,
                            UserProfile = userProfile,
                        }
                    );
                }
            }
        }

        return Result<SelfServiceSignupResult>.Success(result.Value);
    }

    private async Task CompensatePhase1Async(string? signupRef, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(signupRef))
            return;

        try
        {
            await mediator.Send(new AbandonSignupSessionCommand(signupRef), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Self-service: Phase-1 compensation failed for ref hash {RefHash} — reaper job will reclaim.",
                signupRef.GetHashCode()
            );
        }
    }
}
