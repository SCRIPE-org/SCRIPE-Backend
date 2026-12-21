using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.GetOidcProfileClaims;

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcProfileClaimsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetOidcProfileClaimsQueryHandler
    : IRequestHandler<GetOidcProfileClaimsQuery, Result<OidcProfileDto>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcProfileClaimsQueryHandler"/>.
    /// </summary>
    /// <param name="customerAccountRepository">Repository for retrieving user account details.</param>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    /// <param name="tenantRepository">Optional repository for tenant active-state verification.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for OIDC/SAML subject claim lookup.</param>
    public GetOidcProfileClaimsQueryHandler(
        ICustomerAccountRepository customerAccountRepository,
        IAdminRepository adminRepository,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _adminRepository = adminRepository;
        _l = localizer;
        _tenantRepository = tenantRepository;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles <see cref="GetOidcProfileClaimsQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<OidcProfileDto>> Handle(
        GetOidcProfileClaimsQuery request,
        CancellationToken cancellationToken
    )
    {
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.IdentityResolution,
            "GetOidcProfileClaimsQueryHandler.Handle"
        );
        string? email = null;
        string? firstName = null;
        string? lastName = null;
        string? picture = null;
        string? phoneNumber = null;
        bool isEmailVerified = true;

        if (request.IsAdmin)
        {
            var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(
                request.UserId,
                cancellationToken
            );
            if (
                admin is null
                || !admin.IsActive
                || admin.IsDeleted
                || !admin.IsAccountActivated
                || (admin.LockoutEnd.HasValue && admin.LockoutEnd > DateTime.UtcNow)
            )
            {
                return Error.Problem(
                    _l["auth.accountDeactivated"] ?? "Admin user not found or inactive"
                );
            }

            if (
                admin.TenantId.HasValue
                && _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(
                    admin.TenantId.Value,
                    cancellationToken
                )
            )
            {
                return Error.Problem(
                    _l["auth.tenantSuspended"] ?? "Tenant is inactive or suspended"
                );
            }

            email = admin.Email;
            firstName = admin.FirstName;
            lastName = admin.LastName;
            picture = admin.ProfileImageUrl;
            // Admins are assumed email-verified in this system
            isEmailVerified = true;
            phoneNumber = admin.PhoneNumber;
        }
        else
        {
            var user = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                request.UserId,
                cancellationToken
            );
            if (
                user is null
                || !user.IsActive
                || user.IsDeleted
                || !user.IsAccountActivated
                || (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
            )
            {
                return Error.Problem(_l["auth.accountDeactivated"] ?? "User not found or inactive");
            }

            if (
                _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(user.TenantId, cancellationToken)
            )
            {
                return Error.Problem(
                    _l["auth.tenantSuspended"] ?? "Tenant is inactive or suspended"
                );
            }

            email = user.Email;
            firstName = user.FirstName;
            lastName = user.LastName;
            picture = user.ImagePath;
            phoneNumber = user.PhoneNumber;
            isEmailVerified = user.IsEmailVerified;
        }

        return new OidcProfileDto(
            Email: email,
            FirstName: firstName,
            LastName: lastName,
            Picture: picture,
            PhoneNumber: phoneNumber,
            IsEmailVerified: isEmailVerified
        );
    }
}
