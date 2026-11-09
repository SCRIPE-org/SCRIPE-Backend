using System.Security.Claims;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using OpenIddict.Abstractions;

namespace Identity.Application.Queries.GetOidcProfileClaims;

/// <summary>
/// Query criteria record used to fetch records for get oidc profile claims query.
/// Contains fields such as UserId, Email, FirstName, LastName.
/// </summary>
public sealed record GetOidcProfileClaimsQuery(
    Guid UserId,
    bool IsAdmin,
    IEnumerable<string> Scopes
) : IQuery<Result<OidcProfileDto>>;

/// <summary>
/// Defines utility methods and parameters for the Oidc Profile Dto component within the identity, billing, or system layers.
/// </summary>
public record OidcProfileDto(
    string? Email,
    string? FirstName,
    string? LastName,
    string? Picture,
    string? PhoneNumber,
    bool IsEmailVerified
);

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcProfileClaims"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public class GetOidcProfileClaimsQueryHandler
    : IRequestHandler<GetOidcProfileClaimsQuery, Result<OidcProfileDto>>
{
    private readonly IUserRepository _userRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ILocalizer _l;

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
