using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

namespace Core.Application.Features.Webhooks.Queries;

/// <summary>
/// Lists active same-tenant operational users eligible to be assigned as a webhook's
/// operational steward/owner. Intentionally omits email addresses.
/// </summary>
public sealed record GetWebhookOwnerOptionsQuery(
    Guid TenantId,
    string? Search = null,
    int Take = 50
) : IQuery<Result<IReadOnlyList<WebhookOwnerOptionDto>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Integrations.Webhooks.Enabled";

    /// <summary>Dual module and sub-feature gates enforced alongside handler verification.</summary>
    public IReadOnlyList<string> RequiredFeatureNames =>
        ["Integrations.Enabled", "Integrations.Webhooks.Enabled"];
}

/// <summary>
/// Handler for <see cref="GetWebhookOwnerOptionsQuery"/>.
/// </summary>
public sealed class GetWebhookOwnerOptionsQueryHandler(
    IIdEncryptionService idEncryption,
    IUserReader? userReader = null,
    IFeatureChecker? featureChecker = null
) : IRequestHandler<GetWebhookOwnerOptionsQuery, Result<IReadOnlyList<WebhookOwnerOptionDto>>>
{
    private const int MinTake = 1;
    private const int MaxTake = 100;

    public async Task<Result<IReadOnlyList<WebhookOwnerOptionDto>>> Handle(
        GetWebhookOwnerOptionsQuery request,
        CancellationToken cancellationToken
    )
    {
        if (request.TenantId == Guid.Empty)
            return Result.Success<IReadOnlyList<WebhookOwnerOptionDto>>([]);

        if (featureChecker is not null)
        {
            var moduleEnabled = await featureChecker.IsEnabledAsync(
                request.TenantId,
                "Integrations.Enabled",
                cancellationToken
            );
            var webhooksEnabled = await featureChecker.IsEnabledAsync(
                request.TenantId,
                "Integrations.Webhooks.Enabled",
                cancellationToken
            );
            if (!moduleEnabled || !webhooksEnabled)
            {
                return Result.Failure<IReadOnlyList<WebhookOwnerOptionDto>>(
                    Error.Forbidden(
                        "Feature.Disabled",
                        "Webhooks feature is not enabled for this tenant."
                    )
                );
            }
        }

        if (userReader is null)
            return Result.Success<IReadOnlyList<WebhookOwnerOptionDto>>([]);

        var take = Math.Clamp(request.Take, MinTake, MaxTake);
        var users = await userReader.GetUsersWithPermissionAsync(
            request.TenantId,
            "webhooks.view",
            branchId: null,
            cancellationToken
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
                var displayName = !string.IsNullOrWhiteSpace(u.Username) ? u.Username : "User";
                return new WebhookOwnerOptionDto(
                    UserId: idEncryption.Encrypt(u.UserId),
                    DisplayName: displayName,
                    Initials: WebhookMetadataAllowlist.BuildInitials(displayName)
                );
            })
            .ToList();

        return Result.Success<IReadOnlyList<WebhookOwnerOptionDto>>(options);
    }
}
