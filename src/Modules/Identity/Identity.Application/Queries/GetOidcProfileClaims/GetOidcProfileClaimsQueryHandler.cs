using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.GetOidcProfileClaims;

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcProfileClaimsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetOidcProfileClaimsQueryHandler
    : IRequestHandler<GetOidcProfileClaimsQuery, Result<OidcProfileDto>>
{
    private readonly IUserRepository _userRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcProfileClaimsQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for retrieving user account details.</param>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    public GetOidcProfileClaimsQueryHandler(
        IUserRepository userRepository,
        IAdminRepository adminRepository,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _adminRepository = adminRepository;
        _l = localizer;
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
        string? email = null;
        string? firstName = null;
        string? lastName = null;
        string? picture = null;
        string? phoneNumber = null;
        bool isEmailVerified = true;

        if (request.IsAdmin)
        {
            var admin = await _adminRepository.GetByIdAsync(request.UserId);
            if (admin == null || !admin.IsActive || admin.IsDeleted)
            {
                return Error.Problem(
                    _l["auth.accountDeactivated"] ?? "Admin user not found or inactive"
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
            var user = await _userRepository.GetByIdAsync(request.UserId);
            if (user == null || !user.IsActive || user.IsDeleted)
            {
                return Error.Problem(_l["auth.accountDeactivated"] ?? "User not found or inactive");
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
