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
/// Identity Provider management — CRUD for tenant-scoped OIDC/OAuth2 providers.
/// Requires admin authentication and relevant permissions.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/identity-providers")]
[AdminOnly]
[BelongsToModule("Identity")]
public class IdentityProvidersController : ControllerBase
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IMediator _mediator;
    private readonly ILocalizer _l;

    public IdentityProvidersController(IIdentityProviderRepository repository, IMediator mediator, ILocalizer localizer)
    {
        _repository = repository;
        _mediator = mediator;
        _l = localizer;
    }

    /// <summary>
    /// Get paginated list of identity providers
    /// </summary>
    [HttpGet]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null
    )
    {
        // Extract tenant from current user claims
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
    /// Get identity provider by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("identity_providers.view")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var provider = await _repository.GetByIdAsync(id);
        if (provider == null)
            return NotFound(new { error = _l.NotFound("identityProvider") });

        return Ok(MapToResponse(provider));
    }

    /// <summary>
    /// Create a new identity provider
    /// </summary>
    [HttpPost]
    [PermissionRequired("identity_providers.create")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateIdentityProviderRequest request)
    {
        // Extract tenant
        var tenantIdClaim = User.FindFirst("tenantId")?.Value;
        Guid? tenantId = tenantIdClaim != null ? Guid.Parse(tenantIdClaim) : null;

        // Check slug uniqueness within tenant
        if (await _repository.SlugExistsAsync(request.Slug, tenantId))
            return BadRequest(new { error = _l["identityProvider.slugAlreadyExists"] });

        var provider = new IdentityProvider
        {
            Name = request.Name,
            Slug = request.Slug,
            Protocol = request.Protocol ?? "oidc",
            TenantId = tenantId,
            Authority = request.Authority,
            ClientId = request.ClientId,
            ClientSecretEncrypted = request.ClientSecret, // TODO: Encrypt with AES
            Scopes = request.Scopes ?? "openid profile email",
            RedirectUri = request.RedirectUri,
            ClaimMappingJson = request.ClaimMappingJson,
            EnabledForAdmins = request.EnabledForAdmins,
            EnabledForUsers = request.EnabledForUsers,
            IconUrl = request.IconUrl,
            ButtonColor = request.ButtonColor,
            ButtonLabel = request.ButtonLabel,
            DisplayOrder = request.DisplayOrder,
        };

        await _repository.AddAsync(provider);

        return CreatedAtAction(nameof(GetById), new { id = provider.Id }, MapToResponse(provider));
    }

    /// <summary>
    /// Update an identity provider
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateIdentityProviderRequest request
    )
    {
        var provider = await _repository.GetByIdAsync(id);
        if (provider == null)
            return NotFound(new { error = _l.NotFound("identityProvider") });

        // Check slug uniqueness (excluding self)
        if (
            request.Slug != null
            && request.Slug != provider.Slug
            && await _repository.SlugExistsAsync(request.Slug, provider.TenantId, id)
        )
        {
            return BadRequest(new { error = _l["identityProvider.slugAlreadyExists"] });
        }

        // Update fields
        if (request.Name != null)
            provider.Name = request.Name;
        if (request.Slug != null)
            provider.Slug = request.Slug;
        if (request.Protocol != null)
            provider.Protocol = request.Protocol;
        if (request.Authority != null)
            provider.Authority = request.Authority;
        if (request.ClientId != null)
            provider.ClientId = request.ClientId;
        if (request.ClientSecret != null)
            provider.ClientSecretEncrypted = request.ClientSecret; // TODO: Encrypt
        if (request.Scopes != null)
            provider.Scopes = request.Scopes;
        if (request.RedirectUri != null)
            provider.RedirectUri = request.RedirectUri;
        if (request.ClaimMappingJson != null)
            provider.ClaimMappingJson = request.ClaimMappingJson;
        if (request.EnabledForAdmins.HasValue)
            provider.EnabledForAdmins = request.EnabledForAdmins.Value;
        if (request.EnabledForUsers.HasValue)
            provider.EnabledForUsers = request.EnabledForUsers.Value;
        if (request.IconUrl != null)
            provider.IconUrl = request.IconUrl;
        if (request.ButtonColor != null)
            provider.ButtonColor = request.ButtonColor;
        if (request.ButtonLabel != null)
            provider.ButtonLabel = request.ButtonLabel;
        if (request.DisplayOrder.HasValue)
            provider.DisplayOrder = request.DisplayOrder.Value;

        _repository.Update(provider);

        return Ok(MapToResponse(provider));
    }

    /// <summary>
    /// Delete an identity provider
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("identity_providers.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var provider = await _repository.GetByIdAsync(id);
        if (provider == null)
            return NotFound(new { error = _l.NotFound("identityProvider") });

        _repository.Delete(provider);

        return NoContent();
    }

    /// <summary>
    /// Test an identity provider connection by fetching its OIDC discovery document
    /// </summary>
    [HttpPost("{id}/test")]
    [PermissionRequired("identity_providers.update")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> TestConnection(Guid id)
    {
        var provider = await _repository.GetByIdAsync(id);
        if (provider == null)
            return NotFound(new { error = _l.NotFound("identityProvider") });

        if (string.IsNullOrEmpty(provider.Authority))
            return BadRequest(new { error = _l["identityProvider.authorityNotConfigured"] });

        try
        {
            using var httpClient = new HttpClient();
            var wellKnownUrl =
                provider.Authority.TrimEnd('/') + "/.well-known/openid-configuration";
            var response = await httpClient.GetAsync(wellKnownUrl);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                return Ok(
                    new
                    {
                        success = true,
                        message = _l["identityProvider.connectionSuccess"],
                        discoveryDocument = content,
                    }
                );
            }

            return BadRequest(
                new { success = false, message = _l["identityProvider.connectionFailed", new { statusCode = response.StatusCode }] }
            );
        }
        catch (Exception ex)
        {
            return BadRequest(
                new { success = false, message = _l["identityProvider.connectionError", new { error = ex.Message }] }
            );
        }
    }

    // ─── Mapping ────────────────────────────────────────────

    private static object MapToResponse(IdentityProvider p) =>
        new
        {
            p.Id,
            p.Name,
            p.Slug,
            p.Protocol,
            p.TenantId,
            p.Authority,
            p.ClientId,
            hasClientSecret = !string.IsNullOrEmpty(p.ClientSecretEncrypted), // Never expose secret
            p.Scopes,
            p.RedirectUri,
            p.ClaimMappingJson,
            p.EnabledForAdmins,
            p.EnabledForUsers,
            p.IconUrl,
            p.ButtonColor,
            p.ButtonLabel,
            p.DisplayOrder,
            p.IsActive,
            p.CreatedAt,
            p.ModifiedAt,
        };
}

// ─── Request DTOs ─────────────────────────────────────────

public record CreateIdentityProviderRequest(
    string Name,
    string Slug,
    string? Protocol,
    string? Authority,
    string? ClientId,
    string? ClientSecret,
    string? Scopes,
    string? RedirectUri,
    string? ClaimMappingJson,
    bool EnabledForAdmins,
    bool EnabledForUsers,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder = 0
);

public record UpdateIdentityProviderRequest(
    string? Name = null,
    string? Slug = null,
    string? Protocol = null,
    string? Authority = null,
    string? ClientId = null,
    string? ClientSecret = null,
    string? Scopes = null,
    string? RedirectUri = null,
    string? ClaimMappingJson = null,
    bool? EnabledForAdmins = null,
    bool? EnabledForUsers = null,
    string? IconUrl = null,
    string? ButtonColor = null,
    string? ButtonLabel = null,
    int? DisplayOrder = null
);
