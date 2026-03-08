using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for CreateOAuthApplicationCommand.
/// Generates client credentials and creates an OAuth application.
/// </summary>
public sealed class CreateOAuthApplicationCommandHandler
    : ICommandHandler<CreateOAuthApplicationCommand, CreateOAuthApplicationResult>
{
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public CreateOAuthApplicationCommandHandler(
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<CreateOAuthApplicationResult>> Handle(
        CreateOAuthApplicationCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;

        // Generate unique client_id
        var clientId = $"nexora_{Guid.NewGuid():N}"[..32];

        // Generate client secret for confidential clients
        string? plainSecret = null;
        string? secretHash = null;

        if ((request.ClientType ?? "confidential") == "confidential")
        {
            plainSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            secretHash = BCrypt.Net.BCrypt.HashPassword(plainSecret);
        }

        var app = new Identity.Domain.Entities.OAuthApplication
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

        await _repository.AddAsync(app, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new CreateOAuthApplicationResult(
            Id: _idEncryption.Encrypt(app.Id),
            ClientId: clientId,
            ClientSecret: plainSecret
        );
    }
}
