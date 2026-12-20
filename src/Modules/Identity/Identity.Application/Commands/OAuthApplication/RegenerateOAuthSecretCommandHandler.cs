using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Handler for RegenerateOAuthSecretCommand.
/// Regenerates the client secret for a confidential OAuth application in OpenIddict.
/// Returns the clientId and new plain secret (shown only once).
/// </summary>
public sealed class RegenerateOAuthSecretCommandHandler
    : IRequestHandler<RegenerateOAuthSecretCommand, Result<RegenerateOAuthSecretResult>>
{
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOAuthApplicationRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegenerateOAuthSecretCommandHandler"/> class.
    /// </summary>
    public RegenerateOAuthSecretCommandHandler(
        IOpenIddictApplicationManager applicationManager,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOAuthApplicationRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _applicationManager = applicationManager;
        _idEncryption = idEncryption;
        _l = localizer;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the regenerate o auth secret operation.
    /// </summary>
    public async Task<Result<RegenerateOAuthSecretResult>> Handle(
        RegenerateOAuthSecretCommand request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure<RegenerateOAuthSecretResult>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );
        var id = idDecrypted.Value;

        // Tenant-ownership guard MUST run before touching OpenIddict's own store: OpenIddict's
        // application manager has no tenant column of its own (the tenant tag lives only inside
        // an opaque JSON Properties blob, invisible to BaseDbContext's tenant filter), so
        // FindByIdAsync/UpdateAsync below would otherwise rotate ANY tenant's live client_secret
        // and hand the freshly-generated PLAINTEXT secret back to a caller from a different
        // tenant while simultaneously invalidating the real owner's secret -- our own mirror
        // table IS correctly tenant-filtered and must gate the entire operation, not just its
        // own masked-hint sync step at the end.
        var customApp = await _repository.GetByIdAsync(id, ct);
        if (customApp == null)
            return Result.Failure<RegenerateOAuthSecretResult>(
                Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
            );

        // OpenIddict's EF Core application store is classified as PlatformOnly. Elevate ONLY
        // OpenIddict store calls strictly AFTER tenant ownership on customApp is verified, and
        // update customApp OUTSIDE the elevation scope so HybridStrict RLS protects the mirror write.
        string clientId;
        string newSecret;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "RegenerateOAuthSecret.OpenIddictStore"
            )
        )
        {
            var application = await _applicationManager.FindByIdAsync(id.ToString(), ct);
            if (application == null)
                return Result.Failure<RegenerateOAuthSecretResult>(
                    Error.NotFound("NotFound", _l.NotFound("oauthApplication"))
                );

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, ct);

            if (descriptor.ClientType != "confidential")
                return Result.Failure<RegenerateOAuthSecretResult>(
                    Error.Validation(
                        "InvalidOperation",
                        _l["oauthApplication.publicClientNoSecret"]
                    )
                );

            newSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            descriptor.ClientSecret = newSecret; // OpenIddict hashes this automatically
            clientId = descriptor.ClientId!;

            await _applicationManager.UpdateAsync(application, descriptor, ct);
        }

        // Sync with domain entity (already loaded and tenant-verified above) — store only a
        // masked hint (OpenIddict handles the actual hash)
        customApp.ClientSecretHash = $"****{newSecret[^8..]}"; // Last 8 chars for display hint
        _repository.Update(customApp);

        await _unitOfWork.SaveChangesAsync(ct);

        return new RegenerateOAuthSecretResult(clientId, newSecret);
    }
}
