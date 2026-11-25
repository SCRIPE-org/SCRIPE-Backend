using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using ITfoxtec.Identity.Saml2;
using ITfoxtec.Identity.Saml2.MvcCore;
using ITfoxtec.Identity.Saml2.Schemas;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implements SAML Service Provider flows using ITfoxtec.Identity.Saml2.
/// Generates login / link requests (RelayState = single-use server-side ticket) and strictly validates IdP responses:
/// the IdP certificate is mandatory (no unsigned assertions are ever accepted), the audience is restricted to the SP entity
/// id, the response must answer the AuthnRequest recorded in the ticket, and the asserted AuthnContext is surfaced so the
/// hybrid-MFA policy can trust IdP-side MFA.
/// </summary>
public partial class SamlClientService : ISamlClientService
{
    private const string SamlProtocol = "saml";
    private const string SpBaseUrlConfigKey = "Saml:SpBaseUrl";
    private const string AcsRoutePrefix = "/api/v1/auth/saml/acs/";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly IExternalAuthStateStore _stateStore;
    private readonly IExternalRedirectUriValidator _redirectUriValidator;
    private readonly ITenantUrlResolver _tenantUrlResolver;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SamlClientService> _logger;
    private readonly bool _allowHttpSsoUrls;
    private readonly bool _allowRequestHostFallback;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="SamlClientService"/> class.
    /// </summary>
    public SamlClientService(
        IHttpContextAccessor httpContextAccessor,
        IIdEncryptionService idEncryption,
        IIdentityProviderRepository idpRepository,
        IExternalAuthStateStore stateStore,
        IExternalRedirectUriValidator redirectUriValidator,
        ITenantUrlResolver tenantUrlResolver,
        IConfiguration configuration,
        ILogger<SamlClientService> logger,
        IdpConnectionProbeOptions? probeOptions = null,
        IHostEnvironment? hostEnvironment = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _idEncryption = idEncryption;
        _idpRepository = idpRepository;
        _stateStore = stateStore;
        _redirectUriValidator = redirectUriValidator;
        _tenantUrlResolver = tenantUrlResolver;
        _configuration = configuration;
        _logger = logger;
        _allowHttpSsoUrls =
            (probeOptions?.AllowPrivateNetworks ?? false)
            || (hostEnvironment?.IsDevelopment() ?? false);
        _allowRequestHostFallback =
            (hostEnvironment?.IsDevelopment() ?? false)
            || (hostEnvironment?.IsEnvironment("Testing") ?? false);
        _tenantRepository = tenantRepository;
    }

    /// <inheritdoc />
    public Task<Result<string>> CreateLoginRequestUrlAsync(
        Guid providerId,
        string? redirectUri = null,
        CancellationToken ct = default
    ) =>
        CreateRequestUrlAsync(
            providerId,
            ExternalAuthPurposes.Login,
            linkAdminId: null,
            linkTenantId: null,
            redirectUri,
            context: null,
            ct
        );

    /// <inheritdoc />
    public Task<Result<string>> CreateLinkRequestUrlAsync(
        Guid providerId,
        Guid linkAdminId,
        Guid? linkTenantId,
        string? redirectUri = null,
        CancellationToken ct = default
    )
    {
        if (linkAdminId == Guid.Empty)
        {
            return Task.FromResult(
                Result.Failure<string>(
                    Error.Validation(
                        "SAML_LINK_TARGET_REQUIRED",
                        "A link target admin is required."
                    )
                )
            );
        }

        return CreateRequestUrlAsync(
            providerId,
            ExternalAuthPurposes.Link,
            linkAdminId,
            linkTenantId,
            redirectUri,
            context: null,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<SamlAssertionResult> ValidateAssertionAsync(
        Guid providerId,
        HttpRequest request,
        CancellationToken ct = default
    )
    {
        var form = request.HasFormContentType ? await request.ReadFormAsync(ct) : null;
        var relayState = form?["RelayState"].ToString();
        if (string.IsNullOrWhiteSpace(relayState))
        {
            var fallback = await ResolveProviderFallbackOriginAsync(providerId, ct);
            return SamlAssertionResult.Failure("saml_invalid_state", fallbackOrigin: fallback);
        }

        // Single-use: consumed before any signature work so a response can never be replayed.
        var ticket = await _stateStore.ConsumeAsync(relayState, ct);
        if (
            ticket is null
            || !string.Equals(ticket.Protocol, SamlProtocol, StringComparison.Ordinal)
            || !ExternalAuthPurposes.IsValid(ticket.Purpose)
        )
        {
            var fallback = await ResolveProviderFallbackOriginAsync(providerId, ct);
            return SamlAssertionResult.Failure("saml_invalid_state", fallbackOrigin: fallback);
        }

        var provider = await _idpRepository.GetByIdAsync(providerId, ct);
        var providerFallback = await ResolveProviderOriginAsync(provider, ct);

        if (ticket.IdentityProviderId != providerId)
            return SamlAssertionResult.Failure("saml_provider_mismatch", ticket, providerFallback);

        if (provider is null || !provider.IsActive)
            return SamlAssertionResult.Failure(
                "saml_provider_unavailable",
                ticket,
                providerFallback
            );

        var configResult = BuildConfiguration(provider, request, forAcsValidation: true);
        if (!configResult.IsSuccess)
            return SamlAssertionResult.Failure(configResult.Error.Code, ticket, providerFallback);

        try
        {
            var saml2AuthnResponse = new Saml2AuthnResponse(configResult.Value);
            var genericRequest = await request.ToGenericHttpRequestAsync();

            var binding = new Saml2PostBinding();
            binding.ReadSamlResponse(genericRequest, saml2AuthnResponse);

            if (saml2AuthnResponse.Status != Saml2StatusCodes.Success)
                return SamlAssertionResult.Failure(
                    "saml_status_not_success",
                    ticket,
                    providerFallback
                );

            // Validates signature (pinned IdP certificate), issuer, validity window and audience restriction.
            binding.Unbind(genericRequest, saml2AuthnResponse);

            // The response must answer the AuthnRequest this ticket was minted for (anti unsolicited-response).
            if (
                string.IsNullOrEmpty(ticket.Nonce)
                || !string.Equals(
                    saml2AuthnResponse.InResponseToAsString,
                    ticket.Nonce,
                    StringComparison.Ordinal
                )
            )
            {
                return SamlAssertionResult.Failure(
                    "saml_in_response_to_mismatch",
                    ticket,
                    providerFallback
                );
            }

            var assertionIssuer = saml2AuthnResponse.Saml2SecurityToken?.Issuer;
            if (
                string.IsNullOrEmpty(assertionIssuer)
                || !string.Equals(
                    assertionIssuer,
                    provider.SamlIdpEntityId,
                    StringComparison.Ordinal
                )
            )
            {
                return SamlAssertionResult.Failure(
                    "saml_issuer_mismatch",
                    ticket,
                    providerFallback
                );
            }

            var expectedAcsUrl = !string.IsNullOrWhiteSpace(ticket.RedirectUri)
                ? ticket.RedirectUri
                : ResolveSpUrls(request, provider.Id).Value.AcsUrl;
            var actualDestination = saml2AuthnResponse.Destination?.OriginalString;
            if (
                string.IsNullOrWhiteSpace(actualDestination)
                || !string.Equals(
                    actualDestination.TrimEnd('/'),
                    expectedAcsUrl.TrimEnd('/'),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return SamlAssertionResult.Failure(
                    "saml_destination_mismatch",
                    ticket,
                    providerFallback
                );
            }

            var confirmations = saml2AuthnResponse
                .Saml2SecurityToken
                ?.Assertion
                ?.Subject
                ?.SubjectConfirmations;
            if (confirmations is not null)
            {
                foreach (var confirmation in confirmations)
                {
                    var recipient = confirmation.SubjectConfirmationData?.Recipient?.OriginalString;
                    var isBearer =
                        confirmation.Method is null
                        || confirmation.Method.OriginalString.EndsWith(
                            ":bearer",
                            StringComparison.OrdinalIgnoreCase
                        );
                    if (
                        (isBearer && string.IsNullOrWhiteSpace(recipient))
                        || (
                            !string.IsNullOrWhiteSpace(recipient)
                            && !string.Equals(
                                recipient.TrimEnd('/'),
                                expectedAcsUrl.TrimEnd('/'),
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                    )
                    {
                        return SamlAssertionResult.Failure(
                            "saml_recipient_mismatch",
                            ticket,
                            providerFallback
                        );
                    }
                }
            }

            var classRefs = ExtractAuthnContextClassRefs(saml2AuthnResponse);
            var mfaSatisfied = SamlAuthnContextClassifier.IsMultiFactor(classRefs);

            return SamlAssertionResult.Success(
                new ClaimsPrincipal(saml2AuthnResponse.ClaimsIdentity),
                ticket,
                mfaSatisfied,
                classRefs.FirstOrDefault(),
                providerFallback
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Never echo assertion content; the exception type is enough for diagnostics.
            _logger.LogWarning(
                "SAML response validation failed for provider {ProviderId}: {ExceptionType}",
                providerId,
                ex.GetType().Name
            );
            return SamlAssertionResult.Failure("saml_invalid_response", ticket, providerFallback);
        }
    }
}
