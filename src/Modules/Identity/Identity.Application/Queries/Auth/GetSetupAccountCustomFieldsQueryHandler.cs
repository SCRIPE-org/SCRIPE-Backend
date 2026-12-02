using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles retrieving custom fields and current values for an account being set up.
/// Validates the setup token without consuming it.
/// Public endpoint — no auth required.
/// </summary>
public sealed class GetSetupAccountCustomFieldsQueryHandler
    : IRequestHandler<GetSetupAccountCustomFieldsQuery, Result<IReadOnlyList<SetupCustomFieldDto>>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ISetupAccountCustomFieldService _customFieldService;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="GetSetupAccountCustomFieldsQueryHandler"/>.
    /// </summary>
    /// <param name="adminRepository">Repository for querying administrator entities.</param>
    /// <param name="customFieldService">Service for retrieving account setup custom field definitions.</param>
    /// <param name="tenantRepository">Optional repository for checking tenant active/suspension state.</param>
    public GetSetupAccountCustomFieldsQueryHandler(
        IAdminRepository adminRepository,
        ISetupAccountCustomFieldService customFieldService,
        ITenantRepository? tenantRepository = null
    )
    {
        _adminRepository = adminRepository;
        _customFieldService = customFieldService;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles <see cref="GetSetupAccountCustomFieldsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<SetupCustomFieldDto>>> Handle(
        GetSetupAccountCustomFieldsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Result.Success<IReadOnlyList<SetupCustomFieldDto>>(
                Array.Empty<SetupCustomFieldDto>()
            );
        }

        var tokenHash = HashToken(request.Token);
        var admin = await _adminRepository.GetBySetupTokenHashAsync(tokenHash, ct);

        if (
            admin == null
            || admin.IsAccountActivated
            || admin.IsDeleted
            || !admin.IsActive
            || admin.AccountSetupTokenFailedAttempts >= PasswordResetToken.MaxVerificationAttempts
            || await AccountSetupSecurityHelper.IsTenantUnavailableAsync(
                admin,
                _tenantRepository,
                ct
            )
        )
        {
            return Result.Success<IReadOnlyList<SetupCustomFieldDto>>(
                Array.Empty<SetupCustomFieldDto>()
            );
        }

        if (
            admin.AccountSetupTokenExpiry.HasValue
            && admin.AccountSetupTokenExpiry.Value < DateTime.UtcNow
        )
        {
            return Result.Success<IReadOnlyList<SetupCustomFieldDto>>(
                Array.Empty<SetupCustomFieldDto>()
            );
        }

        var fields = await _customFieldService.GetFieldsForSetupAsync(
            "identity.admin",
            admin.Id,
            admin.TenantId,
            ct
        );

        return Result.Success<IReadOnlyList<SetupCustomFieldDto>>(fields);
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(bytes);
    }
}
