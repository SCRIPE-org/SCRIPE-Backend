using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using ITfoxtec.Identity.Saml2;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Context-aware SAML AuthnRequest initiation methods for <see cref="SamlClientService"/>.
/// </summary>
public sealed partial class SamlClientService
{
    /// <inheritdoc />
    public Task<Result<string>> CreateLoginRequestUrlWithContextAsync(
        Guid providerId,
        string? redirectUri = null,
        ExternalLoginInitiationContext? context = null,
        CancellationToken ct = default
    ) =>
        CreateRequestUrlAsync(
            providerId,
            ExternalAuthPurposes.Login,
            linkAdminId: null,
            linkTenantId: null,
            redirectUri,
            context,
            ct
        );

    /// <inheritdoc />
    public Task<Result<string>> CreateLinkRequestUrlWithContextAsync(
        Guid providerId,
        Guid linkAdminId,
        Guid? linkTenantId,
        string? redirectUri = null,
        ExternalLoginInitiationContext? context = null,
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
            context,
            ct
        );
    }

    private async Task<Result<string>> CreateRequestUrlAsync(
        Guid providerId,
        string purpose,
        Guid? linkAdminId,
        Guid? linkTenantId,
        string? redirectUri,
        ExternalLoginInitiationContext? context,
        CancellationToken ct
    )
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext is null)
        {
            return Result.Failure<string>(
                Error.Problem("A HTTP request context is required to create a SAML request.")
            );
        }

        var provider = await _idpRepository.GetByIdAsync(providerId, ct);
        if (provider is null || !provider.IsActive)
        {
            return Result.Failure<string>(
                Error.NotFound(
                    "SAML_PROVIDER_NOT_FOUND",
                    "Identity provider not found or inactive."
                )
            );
        }

        var configResult = BuildConfiguration(
            provider,
            httpContext.Request,
            forAcsValidation: false
        );
        if (!configResult.IsSuccess)
            return Result.Failure<string>(configResult.Error);

        var spUrlsResult = ResolveSpUrls(httpContext.Request, provider.Id);
        if (spUrlsResult.IsFailure)
            return Result.Failure<string>(spUrlsResult.Error);

        string? returnOrigin = null;
        if (!string.IsNullOrWhiteSpace(context?.ReturnOrigin))
        {
            if (
                !Uri.TryCreate(context.ReturnOrigin, UriKind.Absolute, out var explicitUri)
                || !await _redirectUriValidator.IsAllowedAsync(context.ReturnOrigin, ct)
            )
            {
                return Result.Failure<string>(
                    Error.Validation("SAML_RETURN_ORIGIN_INVALID", "Return origin is not allowed.")
                );
            }

            returnOrigin = explicitUri.GetLeftPart(UriPartial.Authority);
        }
        else
        {
            returnOrigin = await ResolveReturnOriginAsync(provider, redirectUri, ct);
        }

        Guid? targetTenantId = null;
        if (!string.IsNullOrWhiteSpace(context?.TargetTenantId))
        {
            targetTenantId = _idEncryption.TryDecrypt(context.TargetTenantId.Trim());
            if (targetTenantId is null || targetTenantId == Guid.Empty)
            {
                return Result.Failure<string>(
                    Error.Validation(
                        ErrorCodes.InvalidId,
                        "Target workspace identifier is invalid."
                    )
                );
            }
        }

        if (purpose == ExternalAuthPurposes.Login)
        {
            var (targetError, resolvedTargetTenantId) =
                await Identity.Application.Services.ExternalProviderTenantPolicy.ValidateInitiationTargetAsync(
                    provider,
                    targetTenantId,
                    context?.TargetTenantCode,
                    _tenantRepository,
                    ct,
                    _idpRepository
                );
            if (targetError is not null)
                return Result.Failure<string>(targetError);

            targetTenantId = resolvedTargetTenantId;
        }

        var defaultPath = purpose == ExternalAuthPurposes.Link ? "/account/security" : "/";
        var returnPath = ReturnPathSanitizer.Sanitize(context?.ReturnPath, defaultPath);

        var spUrls = spUrlsResult.Value;
        var saml2AuthnRequest = new Saml2AuthnRequest(configResult.Value)
        {
            AssertionConsumerServiceUrl = new Uri(spUrls.AcsUrl),
        };

        var ticket = new ExternalAuthStateTicket
        {
            Protocol = SamlProtocol,
            IdentityProviderId = provider.Id,
            Purpose = purpose,
            // The AuthnRequest id: the IdP response must echo it in InResponseTo.
            Nonce = saml2AuthnRequest.IdAsString,
            RedirectUri = spUrls.AcsUrl,
            LinkAdminId = linkAdminId,
            LinkTenantId = linkTenantId,
            ReturnOrigin = returnOrigin,
            ReturnPath = returnPath,
            TargetTenantId = targetTenantId,
            TargetTenantCode = context?.TargetTenantCode?.Trim(),
            StaySignedIn = context?.StaySignedIn ?? false,
            ExpectedPrincipalType = context?.ExpectedPrincipalType,
            BrowserBindingHash =
                purpose == ExternalAuthPurposes.Login ? context?.BrowserBindingHash : null,
        };
        var relayState = await _stateStore.CreateAsync(ticket, ct);

        var binding = new Saml2RedirectBinding { RelayState = relayState };
        binding.Bind(saml2AuthnRequest);

        return Result.Success(binding.RedirectLocation.AbsoluteUri);
    }
}
