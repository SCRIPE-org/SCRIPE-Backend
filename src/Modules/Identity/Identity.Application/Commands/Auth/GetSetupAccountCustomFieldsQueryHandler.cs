using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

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

    public GetSetupAccountCustomFieldsQueryHandler(
        IAdminRepository adminRepository,
        ISetupAccountCustomFieldService customFieldService
    )
    {
        _adminRepository = adminRepository;
        _customFieldService = customFieldService;
    }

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

        if (admin == null || admin.IsAccountActivated)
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
