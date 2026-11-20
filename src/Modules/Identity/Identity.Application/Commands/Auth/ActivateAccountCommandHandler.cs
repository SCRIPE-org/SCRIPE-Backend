using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Activates an admin account by consuming the setup token and setting the password.
/// Public endpoint — no auth required (token IS the authentication).
/// Single-use: token is cleared after successful activation.
/// </summary>
public sealed class ActivateAccountCommandHandler
    : IRequestHandler<ActivateAccountCommand, Result<ActivateAccountResult>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly IImageService? _imageService;
    private readonly IMediaFileRegistrar? _mediaFileRegistrar;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActivateAccountCommandHandler"/> class.
    /// </summary>
    public ActivateAccountCommandHandler(
        IAdminRepository adminRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IIdentityUnitOfWork unitOfWork,
        ISetupAccountCustomFieldService? customFieldService = null,
        IImageService? imageService = null,
        IMediaFileRegistrar? mediaFileRegistrar = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _adminRepository = adminRepository;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _unitOfWork = unitOfWork;
        _customFieldService = customFieldService;
        _imageService = imageService;
        _mediaFileRegistrar = mediaFileRegistrar;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the activate account operation.
    /// </summary>
    public async Task<Result<ActivateAccountResult>> Handle(
        ActivateAccountCommand request,
        CancellationToken ct
    )
    {
        // === VALIDATION ===
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return new ActivateAccountResult(false, ErrorMessage: "Invalid setup link");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            return new ActivateAccountResult(false, ErrorMessage: "Password is required");
        }

        if (request.Password != request.ConfirmPassword)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Passwords do not match");
        }

        // === TOKEN LOOKUP ===
        var tokenHash = HashToken(request.Token);
        var admin = await _adminRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (admin == null || admin.IsDeleted || !admin.IsActive)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Invalid or expired setup link");
        }

        if (
            (
                admin.Tenant is not null
                && (!admin.Tenant.IsActive || admin.Tenant.IsDeleted || admin.Tenant.IsSuspended)
            )
            || (
                admin.TenantId.HasValue
                && _tenantRepository is not null
                && !await _tenantRepository.IsActiveTenantAsync(admin.TenantId.Value, ct)
            )
        )
        {
            return new ActivateAccountResult(
                false,
                ErrorMessage: "Organization is inactive or suspended. Please contact support."
            );
        }

        if (admin.IsAccountActivated)
        {
            return new ActivateAccountResult(false, ErrorMessage: "Account already activated");
        }

        if (
            admin.AccountSetupTokenExpiry.HasValue
            && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return new ActivateAccountResult(
                false,
                ErrorMessage: "Setup link has expired. Please contact your administrator to resend the invitation."
            );
        }

        // Validate password against tenant policy
        var passwordResult = await _passwordValidator.ValidateAsync(
            request.Password,
            admin.TenantId,
            ct
        );
        if (passwordResult.IsFailure)
        {
            return new ActivateAccountResult(false, ErrorMessage: passwordResult.Error.Message);
        }

        // === CUSTOM FIELDS PERSISTENCE ===
        if (
            request.CustomFieldValues != null
            && request.CustomFieldValues.Count > 0
            && _customFieldService != null
        )
        {
            var customFieldResult = await _customFieldService.SaveFieldsFromSetupAsync(
                "identity.admin",
                admin.Id,
                admin.TenantId,
                request.CustomFieldValues,
                ct
            );

            if (!customFieldResult.IsSuccess)
            {
                return new ActivateAccountResult(
                    false,
                    ErrorMessage: customFieldResult.Error.Message
                );
            }
        }

        // === ACTIVATE ACCOUNT ===
        admin.PasswordHash = _passwordHasher.Hash(request.Password);
        admin.PasswordLastChanged = DateTime.UtcNow;
        admin.IsAccountActivated = true;
        admin.AccountSetupTokenHash = null; // Clear token — single use
        admin.AccountSetupTokenExpiry = null; // Clear expiry

        if (!string.IsNullOrWhiteSpace(request.FirstName))
        {
            admin.FirstName = request.FirstName.Trim();
        }

        if (request.LastName != null)
        {
            admin.LastName = request.LastName.Trim();
        }

        if (request.PhoneNumber != null)
        {
            admin.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber)
                ? null
                : request.PhoneNumber.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.ProfileImageUrl))
        {
            var rawImage = request.ProfileImageUrl.Trim();
            if (IsSafeRasterDataUrl(rawImage))
            {
                if (_imageService != null)
                {
                    try
                    {
                        var commaIdx = rawImage.IndexOf(',');
                        var base64Data = commaIdx >= 0 ? rawImage[(commaIdx + 1)..] : rawImage;
                        var bytes = Convert.FromBase64String(base64Data);
                        using var stream = new MemoryStream(bytes);

                        var imageUrl = await _imageService.ProcessAndSaveAsync(
                            stream,
                            $"{admin.Username}.png",
                            admin.Username,
                            "profile-image",
                            256,
                            2 * 1024 * 1024,
                            ct
                        );
                        admin.ProfileImageUrl = imageUrl;

                        if (_mediaFileRegistrar != null)
                        {
                            await _mediaFileRegistrar.RegisterAsync(
                                new MediaFileRegistration(
                                    Name: admin.Username,
                                    FileName: Path.GetFileName(imageUrl.Split('?')[0]),
                                    ContentType: "image/webp",
                                    Size: bytes.Length,
                                    StoragePath: imageUrl,
                                    PublicUrl: imageUrl,
                                    TenantId: admin.TenantId
                                ),
                                ct
                            );
                        }
                    }
                    catch
                    {
                        // Graceful degradation: never crash account activation if avatar parsing fails
                        admin.ProfileImageUrl = null;
                    }
                }
                else
                {
                    // ImageService not available; avoid storing raw base64 data URL that exceeds varchar(500)
                    admin.ProfileImageUrl = null;
                }
            }
            else if (
                rawImage.Length <= 500
                && rawImage.StartsWith("/api/files/", StringComparison.Ordinal)
                && !rawImage.Contains("..", StringComparison.Ordinal)
                && !rawImage.Any(char.IsWhiteSpace)
            )
            {
                admin.ProfileImageUrl = rawImage;
            }
            else
            {
                admin.ProfileImageUrl = null;
            }
        }
        else if (request.ProfileImageUrl != null)
        {
            admin.ProfileImageUrl = null;
        }

        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return new ActivateAccountResult(
            Success: true,
            AdminUsername: admin.Username,
            TenantName: admin.Tenant?.Name ?? ""
        );
    }

    private static bool IsSafeRasterDataUrl(string value) =>
        value.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/jpg;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/webp;base64,", StringComparison.OrdinalIgnoreCase);

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
