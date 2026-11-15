using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.IdentityProvider;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for testing an Identity Provider connection via its discovery endpoint.
/// </summary>
public sealed class TestIdentityProviderConnectionCommandHandler
    : IRequestHandler<TestIdentityProviderConnectionCommand, Result<TestConnectionResult>>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestIdentityProviderConnectionCommandHandler"/> class.
    /// </summary>
    public TestIdentityProviderConnectionCommandHandler(
        IIdentityProviderRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IHttpClientFactory httpClientFactory
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
        _httpClientFactory = httpClientFactory;
    }

    /// <summary>
    /// Handles the test identity provider connection operation.
    /// </summary>
    public async Task<Result<TestConnectionResult>> Handle(
        TestIdentityProviderConnectionCommand request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure<TestConnectionResult>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );
        var id = idDecrypted.Value;

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null)
            return Result.Failure<TestConnectionResult>(
                Error.NotFound("NotFound", _l.NotFound("identityProvider"))
            );

        if (provider.Protocol != "oidc")
            return new TestConnectionResult(
                IsSuccess: true,
                Message: "Only OIDC connections support auto-discovery testing right now.",
                DiscoveredIssuer: null,
                DiscoveredEndpoints: null
            );

        if (string.IsNullOrWhiteSpace(provider.Authority))
            return new TestConnectionResult(
                IsSuccess: false,
                Message: "Authority URL is missing.",
                DiscoveredIssuer: null,
                DiscoveredEndpoints: null
            );

        try
        {
            var discoveryUrl =
                provider.Authority.TrimEnd('/') + "/.well-known/openid-configuration";
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);

            var response = await client.GetAsync(discoveryUrl, ct);

            if (!response.IsSuccessStatusCode)
            {
                return new TestConnectionResult(
                    IsSuccess: false,
                    Message: $"Failed to fetch discovery document from {discoveryUrl}. HTTP Status: {response.StatusCode}",
                    DiscoveredIssuer: null,
                    DiscoveredEndpoints: null
                );
            }

            var content = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;

            var issuer = root.TryGetProperty("issuer", out var iss) ? iss.GetString() : null;
            var endpoints = new List<string>();

            if (root.TryGetProperty("authorization_endpoint", out _))
                endpoints.Add("authorization");
            if (root.TryGetProperty("token_endpoint", out _))
                endpoints.Add("token");
            if (root.TryGetProperty("userinfo_endpoint", out _))
                endpoints.Add("userinfo");

            return new TestConnectionResult(
                IsSuccess: true,
                Message: "Successfully discovered OIDC configuration.",
                DiscoveredIssuer: issuer,
                DiscoveredEndpoints: endpoints
            );
        }
        catch (Exception ex)
        {
            return new TestConnectionResult(
                IsSuccess: false,
                Message: $"Connection test failed: {ex.Message}",
                DiscoveredIssuer: null,
                DiscoveredEndpoints: null
            );
        }
    }
}
