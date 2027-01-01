using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Integrations.Application.DTOs;
using Integrations.Application.Services;

namespace Integrations.Application.Queries;

/// <summary>
/// Lists active same-tenant operational users eligible to be assigned as an API key's
/// operational owner/alert contact. Intentionally omits email addresses.
/// </summary>
public sealed record GetApiKeyOwnerOptionsQuery(
    Guid TenantId,
    string? Search = null,
    int Take = 50
) : IQuery<Result<IReadOnlyList<ApiKeyOwnerOptionDto>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.ApiKeys.Enabled";

    /// <inheritdoc />
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.ApiKeys.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetApiKeyOwnerOptionsQuery"/>.
/// </summary>
public sealed class GetApiKeyOwnerOptionsQueryHandler(
    IUserReader userReader,
    IIdEncryptionService idEncryption
) : IRequestHandler<GetApiKeyOwnerOptionsQuery, Result<IReadOnlyList<ApiKeyOwnerOptionDto>>>
{
    private const int MinTake = 1;
    private const int MaxTake = 100;

    public async Task<Result<IReadOnlyList<ApiKeyOwnerOptionDto>>> Handle(
        GetApiKeyOwnerOptionsQuery request,
        CancellationToken ct
    )
    {
        if (request.TenantId == Guid.Empty)
            return Result.Success<IReadOnlyList<ApiKeyOwnerOptionDto>>([]);

        var take = Math.Clamp(request.Take, MinTake, MaxTake);
        var users = await userReader.GetUsersWithPermissionAsync(
            request.TenantId,
            "apikeys.view",
            branchId: null,
            ct
        );

        var needle = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();

        var options = users
            .Where(u => u.TenantId == request.TenantId && u.UserId != Guid.Empty)
            .DistinctBy(u => u.UserId)
            .Where(u =>
                needle is null
                || u.Username.Contains(needle, StringComparison.OrdinalIgnoreCase)
            )
            .OrderBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
            .Take(take)
            .Select(u =>
            {
                var displayName = !string.IsNullOrWhiteSpace(u.Username)
                    ? u.Username
                    : "User";
                return new ApiKeyOwnerOptionDto(
                    UserId: idEncryption.Encrypt(u.UserId),
                    DisplayName: displayName,
                    Initials: ApiKeyReadSecurityHelper.BuildInitials(displayName)
                );
            })
            .ToList();

        return Result.Success<IReadOnlyList<ApiKeyOwnerOptionDto>>(options);
    }
}
