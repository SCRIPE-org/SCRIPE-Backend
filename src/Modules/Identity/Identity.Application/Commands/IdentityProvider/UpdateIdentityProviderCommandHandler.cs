using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Handler for UpdateIdentityProviderCommand.
/// Partially updates an identity provider.
/// </summary>
public sealed class UpdateIdentityProviderCommandHandler
    : IRequestHandler<UpdateIdentityProviderCommand, Result>
{
    private readonly IIdentityProviderRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateIdentityProviderCommandHandler"/>.
    /// </summary>
    public UpdateIdentityProviderCommandHandler(
        IIdentityProviderRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Partially updates an existing identity provider configuration.
    /// </summary>
    public async Task<Result> Handle(UpdateIdentityProviderCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));
        var id = idDecrypted.Value;

        var (scopeAllowed, scopeTenantId) = IdentityProviderScope.Resolve(
            _currentUser,
            request.TargetTenantId
        );
        if (!scopeAllowed)
            return Result.Failure(Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]));

        var provider = await _repository.GetByIdAsync(id, ct);
        if (provider == null || !IdentityProviderScope.OwnsProvider(provider, scopeTenantId))
            return Result.Failure(Error.NotFound("NotFound", _l.NotFound("identityProvider")));

        if (
            request.RowVersion is { Length: > 0 }
            && provider.RowVersion is { Length: > 0 }
            && !provider.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The identity provider record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Check slug uniqueness if slug is being changed
        if (request.Slug != null && request.Slug != provider.Slug)
        {
            if (await _repository.SlugExistsAsync(request.Slug, provider.TenantId, id, ct))
            {
                return Result.Failure(
                    Error.Conflict("SlugExists", _l["identityProvider.slugAlreadyExists"])
                );
            }
        }

        // Partial update — only set fields that are provided
        if (request.Name != null)
            provider.Name = request.Name;
        if (request.Slug != null)
            provider.Slug = request.Slug;
        if (request.Protocol != null)
            provider.Protocol = request.Protocol;
        if (request.Authority != null)
            provider.Authority = request.Authority;
        if (request.AuthorizationEndpoint != null)
            provider.AuthorizationEndpoint = request.AuthorizationEndpoint;
        if (request.TokenEndpoint != null)
            provider.TokenEndpoint = request.TokenEndpoint;
        if (request.UserInformationEndpoint != null)
            provider.UserInformationEndpoint = request.UserInformationEndpoint;
        if (request.ClientId != null)
            provider.ClientId = request.ClientId;
        // null/blank = keep the stored secret (never encrypt an empty string); otherwise re-encrypt.
        if (!string.IsNullOrWhiteSpace(request.ClientSecret))
            provider.ClientSecretEncrypted = _idEncryption.EncryptString(request.ClientSecret);
        if (request.Scopes != null)
            provider.Scopes = request.Scopes;
        if (request.RedirectUri != null)
            provider.RedirectUri = request.RedirectUri;
        if (request.SamlIdpEntityId != null)
            provider.SamlIdpEntityId = request.SamlIdpEntityId;
        if (request.SamlSsoUrl != null)
            provider.SamlSsoUrl = request.SamlSsoUrl;
        if (request.SamlCertificate != null)
            provider.SamlCertificate = request.SamlCertificate;
        if (request.ClaimMappingJson != null)
            provider.ClaimMappingJson = request.ClaimMappingJson;
        if (request.EnabledForOperationalUsers.HasValue)
            provider.EnabledForOperationalUsers = request.EnabledForOperationalUsers.Value;
        if (request.EnabledForCustomerAccounts.HasValue)
            provider.EnabledForCustomerAccounts = request.EnabledForCustomerAccounts.Value;
        if (request.IconUrl != null)
            provider.IconUrl = request.IconUrl;
        if (request.ButtonColor != null)
            provider.ButtonColor = request.ButtonColor;
        if (request.ButtonLabel != null)
            provider.ButtonLabel = request.ButtonLabel;
        if (request.DisplayOrder.HasValue)
            provider.DisplayOrder = request.DisplayOrder.Value;
        if (request.IsActive.HasValue)
            provider.IsActive = request.IsActive.Value;
        if (request.TrustIdpMfa.HasValue)
            provider.TrustIdpMfa = request.TrustIdpMfa.Value;

        _repository.Update(provider);
        provider.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The identity provider record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
