using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles <see cref="GetPublicPasswordPolicyQuery"/> using <see cref="ISecurityPolicyService"/>,
/// failing closed on invalid encrypted <c>tenantId</c> hints while avoiding tenant enumeration.
/// </summary>
public sealed class GetPublicPasswordPolicyQueryHandler
    : IRequestHandler<GetPublicPasswordPolicyQuery, Result<PasswordPolicyDto>>
{
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetPublicPasswordPolicyQueryHandler"/> class.
    /// </summary>
    public GetPublicPasswordPolicyQueryHandler(
        ISecurityPolicyService securityPolicyService,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _securityPolicyService = securityPolicyService;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Resolves effective tenant ID (explicit encrypted ID, tenant code, or authenticated caller)
    /// and returns its <see cref="PasswordPolicyDto"/>.
    /// </summary>
    public async Task<Result<PasswordPolicyDto>> Handle(
        GetPublicPasswordPolicyQuery request,
        CancellationToken ct
    )
    {
        Guid? resolvedTenantId = null;

        if (!string.IsNullOrWhiteSpace(request.EncryptedTenantId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.EncryptedTenantId);
            if (!decrypted.HasValue)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant identifier.");
            }

            if (
                decrypted.Value != Guid.Empty
                && await _tenantRepository.IsActiveTenantAsync(decrypted.Value, ct)
            )
            {
                resolvedTenantId = decrypted.Value;
            }
        }
        else if (!string.IsNullOrWhiteSpace(request.TenantCode))
        {
            var tenant = await _tenantRepository.GetByCodeAsync(request.TenantCode.Trim(), ct);
            if (
                tenant is not null
                && tenant.IsActive
                && !tenant.IsSuspended
                && !tenant.IsDeleted
            )
            {
                resolvedTenantId = tenant.Id;
            }
        }
        else if (_currentUser.IsAuthenticated)
        {
            resolvedTenantId = _currentUser.EffectiveTenantId;
        }

        return await _securityPolicyService.GetPasswordPolicyAsync(resolvedTenantId, ct);
    }
}
