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
    private readonly IUserRepository _userRepository;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcProfileClaimsQueryHandler"/>.
    /// </summary>
    /// <param name="customerAccountRepository">Repository for retrieving customer account details.</param>
    /// <param name="userRepository">Repository for querying operator accounts and workspace memberships.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    /// <param name="tenantRepository">Optional repository for tenant active-state verification.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for OIDC/SAML subject claim lookup.</param>
    public GetOidcProfileClaimsQueryHandler(
        ICustomerAccountRepository customerAccountRepository,
        IUserRepository userRepository,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _userRepository = userRepository;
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

        if (request.IsOperationalUser)
        {
            var operationalUser = await _userRepository.GetByIdIgnoreFiltersAsync(
                request.UserId,
                cancellationToken
            );
            if (
                operationalUser is null
                || !operationalUser.IsActive
                || operationalUser.IsDeleted
                || !operationalUser.IsAccountActivated
                || (operationalUser.LockoutEnd.HasValue && operationalUser.LockoutEnd > DateTime.UtcNow)
            )
            {
                return Error.Problem(
                    _l["auth.accountDeactivated"] ?? "Operational user not found or inactive"
                );
            }

            if (
                operationalUser.TenantId.HasValue
                && _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(
                    operationalUser.TenantId.Value,
                    cancellationToken
                )
            )
            {
                return Error.Problem(
                    _l["auth.tenantSuspended"] ?? "Tenant is inactive or suspended"
                );
            }

            email = operationalUser.Email;
            firstName = operationalUser.FirstName;
            lastName = operationalUser.LastName;
            picture = operationalUser.ProfileImageUrl;
            // Users are assumed email-verified in this system
            isEmailVerified = true;
            phoneNumber = operationalUser.PhoneNumber;
        }
        else
        {
            var customerAccount = await _customerAccountRepository.GetByIdIgnoreFiltersAsync(
                request.UserId,
                cancellationToken
            );
            if (
                customerAccount is null
                || !customerAccount.IsActive
                || customerAccount.IsDeleted
                || !customerAccount.IsAccountActivated
                || (customerAccount.LockoutEnd.HasValue && customerAccount.LockoutEnd > DateTime.UtcNow)
            )
            {
                return Error.Problem(_l["auth.accountDeactivated"] ?? "Customer account not found or inactive");
            }

            if (
                _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, cancellationToken)
            )
            {
                return Error.Problem(
                    _l["auth.tenantSuspended"] ?? "Tenant is inactive or suspended"
                );
            }

            email = customerAccount.Email;
            firstName = customerAccount.FirstName;
            lastName = customerAccount.LastName;
            picture = customerAccount.ImagePath;
            phoneNumber = customerAccount.PhoneNumber;
            isEmailVerified = customerAccount.IsEmailVerified;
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
