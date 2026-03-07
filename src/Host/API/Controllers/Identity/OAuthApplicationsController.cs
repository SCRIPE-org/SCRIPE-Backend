using System.Security.Cryptography;
using Asp.Versioning;
using Core.Application.Authorization;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// OAuth Application management — CRUD for third-party apps registered to
/// authenticate against NEXORA (OIDC Server mode).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/oauth-applications")]
[AdminOnly]
[BelongsToModule("Identity")]
public class OAuthApplicationsController : ControllerBase
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IMediator _mediator;
    private readonly ILocalizer _l;

    public OAuthApplicationsController(
        IOAuthApplicationRepository repository,
        IMediator mediator,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _mediator = mediator;
        _l = localizer;
    }

    /// <summary>
    /// Get paginated list of registered OAuth applications
    /// </summary>
    [HttpGet]
    [PermissionRequired("oauth_apps.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        var tenantIdClaim = User.FindFirst("tenantId")?.Value;
        Guid? tenantId = tenantIdClaim != null ? Guid.Parse(tenantIdClaim) : null;

        var (items, totalCount) = await _repository.GetPagedAsync(page, pageSize, tenantId, search);

        return Ok(
            new
            {
                items = items.Select(MapToResponse),
                totalCount,
                page,
                pageSize,
            }
        );
    }

    /// <summary>
    /// Get OAuth application by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("oauth_apps.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var app = await _repository.GetByIdAsync(id);
        if (app == null)
            return NotFound(new { error = _l.NotFound("oauthApplication") });

        return Ok(MapToResponse(app));
    }

    /// <summary>
    /// Register a new OAuth application.
    /// Returns the generated client_id and client_secret (secret shown only once).
    /// </summary>
    [HttpPost]
    [PermissionRequired("oauth_apps.create")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateOAuthApplicationRequest request)
    {
        var tenantIdClaim = User.FindFirst("tenantId")?.Value;
        Guid? tenantId = tenantIdClaim != null ? Guid.Parse(tenantIdClaim) : null;

        // Generate unique client_id
        var clientId = $"nexora_{Guid.NewGuid():N}"[..32];

        // Generate client secret for confidential clients
        string? plainSecret = null;
        string? secretHash = null;

        if (request.ClientType == "confidential")
        {
            plainSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            secretHash = BCrypt.Net.BCrypt.HashPassword(plainSecret);
        }

        var app = new OAuthApplication
        {
            DisplayName = request.DisplayName,
            ClientId = clientId,
            ClientSecretHash = secretHash,
            ClientType = request.ClientType ?? "confidential",
            RedirectUrisJson = request.RedirectUrisJson ?? "[]",
            PostLogoutRedirectUrisJson = request.PostLogoutRedirectUrisJson ?? "[]",
            AllowedScopes = request.AllowedScopes ?? "openid profile email",
            AllowedGrantTypes = request.AllowedGrantTypes ?? "authorization_code",
            TenantId = tenantId,
            RequireConsent = request.RequireConsent ?? true,
            RequirePkce = request.RequirePkce ?? true,
            LogoUri = request.LogoUri,
            Description = request.Description,
            AccessTokenLifetimeMinutes = request.AccessTokenLifetimeMinutes ?? 60,
            RefreshTokenLifetimeDays = request.RefreshTokenLifetimeDays ?? 14,
        };

        await _repository.AddAsync(app);

        // Return the secret in plain text ONLY on creation (will never be shown again)
        var response = MapToResponse(app);
        return CreatedAtAction(
            nameof(GetById),
            new { id = app.Id },
            new
            {
                response,
                clientSecret = plainSecret, // Shown only once!
            }
        );
    }

    /// <summary>
    /// Update an OAuth application
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("oauth_apps.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateOAuthApplicationRequest request
    )
    {
        var app = await _repository.GetByIdAsync(id);
        if (app == null)
            return NotFound(new { error = _l.NotFound("oauthApplication") });

        if (request.DisplayName != null)
            app.DisplayName = request.DisplayName;
        if (request.RedirectUrisJson != null)
            app.RedirectUrisJson = request.RedirectUrisJson;
        if (request.PostLogoutRedirectUrisJson != null)
            app.PostLogoutRedirectUrisJson = request.PostLogoutRedirectUrisJson;
        if (request.AllowedScopes != null)
            app.AllowedScopes = request.AllowedScopes;
        if (request.AllowedGrantTypes != null)
            app.AllowedGrantTypes = request.AllowedGrantTypes;
        if (request.RequireConsent.HasValue)
            app.RequireConsent = request.RequireConsent.Value;
        if (request.RequirePkce.HasValue)
            app.RequirePkce = request.RequirePkce.Value;
        if (request.LogoUri != null)
            app.LogoUri = request.LogoUri;
        if (request.Description != null)
            app.Description = request.Description;
        if (request.AccessTokenLifetimeMinutes.HasValue)
            app.AccessTokenLifetimeMinutes = request.AccessTokenLifetimeMinutes.Value;
        if (request.RefreshTokenLifetimeDays.HasValue)
            app.RefreshTokenLifetimeDays = request.RefreshTokenLifetimeDays.Value;

        _repository.Update(app);

        return Ok(MapToResponse(app));
    }

    /// <summary>
    /// Delete an OAuth application
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("oauth_apps.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var app = await _repository.GetByIdAsync(id);
        if (app == null)
            return NotFound(new { error = _l.NotFound("oauthApplication") });

        _repository.Delete(app);

        return NoContent();
    }

    /// <summary>
    /// Regenerate the client secret for a confidential OAuth application.
    /// Returns the new secret (shown only once).
    /// </summary>
    [HttpPost("{id}/regenerate-secret")]
    [PermissionRequired("oauth_apps.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RegenerateSecret(Guid id)
    {
        var app = await _repository.GetByIdAsync(id);
        if (app == null)
            return NotFound(new { error = _l.NotFound("oauthApplication") });

        if (app.ClientType != "confidential")
            return BadRequest(new { error = _l["oauthApplication.publicClientNoSecret"] });

        var newSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        app.ClientSecretHash = BCrypt.Net.BCrypt.HashPassword(newSecret);

        _repository.Update(app);

        return Ok(
            new
            {
                clientSecret = newSecret, // Shown only once!
                message = _l["oauthApplication.secretRegenerated"],
            }
        );
    }

    // ─── Mapping ────────────────────────────────────────────

    private static object MapToResponse(OAuthApplication app) =>
        new
        {
            app.Id,
            app.DisplayName,
            app.ClientId,
            hasClientSecret = !string.IsNullOrEmpty(app.ClientSecretHash),
            app.ClientType,
            app.RedirectUrisJson,
            app.PostLogoutRedirectUrisJson,
            app.AllowedScopes,
            app.AllowedGrantTypes,
            app.TenantId,
            app.RequireConsent,
            app.RequirePkce,
            app.LogoUri,
            app.Description,
            app.AccessTokenLifetimeMinutes,
            app.RefreshTokenLifetimeDays,
            app.IsActive,
            app.CreatedAt,
            app.ModifiedAt,
        };
}

// ─── Request DTOs ─────────────────────────────────────────

public record CreateOAuthApplicationRequest(
    string DisplayName,
    string? ClientType,
    string? RedirectUrisJson,
    string? PostLogoutRedirectUrisJson,
    string? AllowedScopes,
    string? AllowedGrantTypes,
    bool? RequireConsent,
    bool? RequirePkce,
    string? LogoUri,
    string? Description,
    int? AccessTokenLifetimeMinutes,
    int? RefreshTokenLifetimeDays
);

public record UpdateOAuthApplicationRequest(
    string? DisplayName = null,
    string? RedirectUrisJson = null,
    string? PostLogoutRedirectUrisJson = null,
    string? AllowedScopes = null,
    string? AllowedGrantTypes = null,
    bool? RequireConsent = null,
    bool? RequirePkce = null,
    string? LogoUri = null,
    string? Description = null,
    int? AccessTokenLifetimeMinutes = null,
    int? RefreshTokenLifetimeDays = null
);
