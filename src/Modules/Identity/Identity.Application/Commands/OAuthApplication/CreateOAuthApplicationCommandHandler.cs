using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Application.Settings;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for CreateOAuthApplicationCommand.
/// Generates client credentials and creates an OAuth application synchronized with OpenIddict.
/// </summary>
public sealed class CreateOAuthApplicationCommandHandler
    : IRequestHandler<CreateOAuthApplicationCommand, Result<CreateOAuthApplicationResult>>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantQuotaService _quotaService;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly BrandingSettings _brandingSettings;
    private readonly bool _allowHttpRedirectUris;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateOAuthApplicationCommandHandler"/> class.
    /// </summary>
    public CreateOAuthApplicationCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ITenantQuotaService quotaService,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IOptions<BrandingSettings> brandingSettings,
        IConfiguration? configuration = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _applicationManager = applicationManager;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _quotaService = quotaService;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _brandingSettings = brandingSettings.Value;
        _allowHttpRedirectUris = OAuthApplicationValidationHelper.IsDevelopmentEnvironment(
            configuration
        );
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the create o auth application operation.
    /// </summary>
    public async Task<Result<CreateOAuthApplicationResult>> Handle(
        CreateOAuthApplicationCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        var uriError = OAuthApplicationValidationHelper.ValidateApplicationUris(
            request.SamlAcsUrl,
            request.RedirectUrisJson,
            request.PostLogoutRedirectUrisJson,
            request.LogoUri,
            _allowHttpRedirectUris
        );
        if (uriError is not null)
        {
            return Result.Failure<CreateOAuthApplicationResult>(uriError);
        }

        if (
            !string.IsNullOrWhiteSpace(request.SamlSpEntityId)
            && await _repository.SamlSpEntityIdExistsAsync(request.SamlSpEntityId, null, ct)
        )
        {
            return Result.Failure<CreateOAuthApplicationResult>(
                Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "A SAML Service Provider with this Entity ID already exists."
                )
            );
        }

        if (tenantId.HasValue)
        {
            var quotaCheck = await _quotaService.CanCreateOAuthApplicationAsync(tenantId.Value, ct);
            if (quotaCheck.IsFailure)
            {
                return Result.Failure<CreateOAuthApplicationResult>(quotaCheck.Error);
            }
        }

        // Generate unique client_id
        var clientId = $"{_brandingSettings.OAuthClientPrefix}{Guid.NewGuid():N}"[..32];

        // Generate client secret for confidential clients
        string? plainSecret = null;

        if ((request.ClientType ?? "confidential") == "confidential" && request.Protocol != "saml")
        {
            plainSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = plainSecret,
            ClientType = request.ClientType ?? "confidential",
            DisplayName = request.DisplayName,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.Endpoints.EndSession,
                OpenIddictConstants.Permissions.Endpoints.Revocation,
                OpenIddictConstants.Permissions.Endpoints.Introspection,
            },
        };

        // Add explicit Grant Types matching selection
        var grantTypes = (request.AllowedGrantTypes ?? "authorization_code").Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries
        );
        foreach (var gt in grantTypes)
        {
            if (gt == "authorization_code")
                descriptor.Permissions.Add(
                    OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode
                );
            else if (gt == "client_credentials")
                descriptor.Permissions.Add(
                    OpenIddictConstants.Permissions.GrantTypes.ClientCredentials
                );
            else if (gt == "password")
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.Password);
            else if (gt == "refresh_token")
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.RefreshToken);
        }

        // Add implicit response types required for certain flows
        if (grantTypes.Contains("authorization_code"))
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.ResponseTypes.Code);

        var scopes = (request.AllowedScopes ?? "openid profile email roles").Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries
        );
        foreach (var scope in scopes)
        {
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + scope);
        }

        var redirectUris = System.Text.Json.JsonSerializer.Deserialize<string[]>(
            request.RedirectUrisJson ?? "[]"
        );
        if (redirectUris != null)
        {
            foreach (var uri in redirectUris)
            {
                descriptor.RedirectUris.Add(new Uri(uri));
            }
        }

        var postLogoutUris = System.Text.Json.JsonSerializer.Deserialize<string[]>(
            request.PostLogoutRedirectUrisJson ?? "[]"
        );
        if (postLogoutUris != null)
        {
            foreach (var uri in postLogoutUris)
            {
                descriptor.PostLogoutRedirectUris.Add(new Uri(uri));
            }
        }

        // Add extended properties mapped to our Identity entity additions
        descriptor.Properties["TenantId"] = System.Text.Json.JsonSerializer.SerializeToElement(
            tenantId?.ToString() ?? ""
        );
        descriptor.Properties["Protocol"] = System.Text.Json.JsonSerializer.SerializeToElement(
            request.Protocol ?? "oidc"
        );
        descriptor.Properties["SamlSpEntityId"] =
            System.Text.Json.JsonSerializer.SerializeToElement(request.SamlSpEntityId ?? "");
        descriptor.Properties["SamlAcsUrl"] = System.Text.Json.JsonSerializer.SerializeToElement(
            request.SamlAcsUrl ?? ""
        );
        descriptor.Properties["SamlSpCertificate"] =
            System.Text.Json.JsonSerializer.SerializeToElement(request.SamlSpCertificate ?? "");
        descriptor.Properties["RequireConsent"] =
            System.Text.Json.JsonSerializer.SerializeToElement(
                (request.RequireConsent ?? true).ToString()
            );
        descriptor.Properties["RequirePkce"] = System.Text.Json.JsonSerializer.SerializeToElement(
            (request.RequirePkce ?? true).ToString()
        );
        descriptor.Properties["LogoUri"] = System.Text.Json.JsonSerializer.SerializeToElement(
            request.LogoUri ?? ""
        );
        descriptor.Properties["Description"] = System.Text.Json.JsonSerializer.SerializeToElement(
            request.Description ?? ""
        );
        descriptor.Properties["AccessTokenLifetimeMinutes"] =
            System.Text.Json.JsonSerializer.SerializeToElement(
                (request.AccessTokenLifetimeMinutes ?? 60).ToString()
            );
        descriptor.Properties["RefreshTokenLifetimeDays"] =
            System.Text.Json.JsonSerializer.SerializeToElement(
                (request.RefreshTokenLifetimeDays ?? 14).ToString()
            );

        // OpenIddict's EF Core application store is classified as PlatformOnly. Elevate ONLY the
        // OpenIddict store write after quota and uniqueness checks succeed, and dispose BEFORE
        // saving our tenant-scoped OAuthApplication mirror entity.
        string? appId;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "CreateOAuthApplication.OpenIddictStore"
            )
        )
        {
            var application = await _applicationManager.CreateAsync(descriptor, ct);
            appId = await _applicationManager.GetIdAsync(application, ct);
        }

        // Mirror the creation in our custom domain table so the UI and queries can see it
        var customApp = new Identity.Domain.Entities.OAuthApplication
        {
            Id = Guid.Parse(appId!),
            DisplayName = request.DisplayName,
            ClientId = clientId,
            ClientSecretHash = plainSecret != null ? $"****{plainSecret[^8..]}" : null, // Masked hint (OpenIddict stores the real hash)
            ClientType = request.ClientType ?? "confidential",
            RedirectUrisJson = request.RedirectUrisJson ?? "[]",
            PostLogoutRedirectUrisJson = request.PostLogoutRedirectUrisJson ?? "[]",
            AllowedScopes = request.AllowedScopes ?? "openid profile email roles",
            AllowedGrantTypes = request.AllowedGrantTypes ?? "authorization_code",
            Protocol = request.Protocol ?? "oidc",
            TenantId = tenantId,
            RequireConsent = request.RequireConsent ?? true,
            RequirePkce = request.RequirePkce ?? true,
            LogoUri = request.LogoUri,
            Description = request.Description,
            AccessTokenLifetimeMinutes = request.AccessTokenLifetimeMinutes ?? 60,
            RefreshTokenLifetimeDays = request.RefreshTokenLifetimeDays ?? 14,
            SamlSpEntityId = request.SamlSpEntityId,
            SamlAcsUrl = request.SamlAcsUrl,
            SamlSpCertificate = request.SamlSpCertificate,
        };
        await _repository.AddAsync(customApp, ct);

        // Commit the transaction to the database
        await _unitOfWork.SaveChangesAsync(ct);

        return new CreateOAuthApplicationResult(
            Id: _idEncryption.Encrypt(Guid.Parse(appId!)),
            ClientId: clientId,
            ClientSecret: plainSecret
        );
    }
}
