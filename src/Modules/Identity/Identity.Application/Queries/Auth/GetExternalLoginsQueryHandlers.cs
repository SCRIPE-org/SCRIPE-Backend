using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles retrieving all external logins linked to an Admin account.
/// </summary>
public sealed class GetAdminExternalLoginsQueryHandler(IExternalLoginRepository externalLoginRepo)
    : IRequestHandler<GetAdminExternalLoginsQuery, Result<IReadOnlyList<ExternalLoginItemDto>>>
{
    public async Task<Result<IReadOnlyList<ExternalLoginItemDto>>> Handle(
        GetAdminExternalLoginsQuery request,
        CancellationToken ct
    )
    {
        var logins = await externalLoginRepo.GetByAdminIdAsync(request.AdminId, ct);
        IReadOnlyList<ExternalLoginItemDto> items = logins
            .Select(el => new ExternalLoginItemDto(
                el.Id,
                el.ProviderName,
                el.ProviderKey,
                el.Email,
                el.DisplayName,
                el.LinkedAt,
                el.LastUsedAt
            ))
            .ToList();

        return Result.Success(items);
    }
}

/// <summary>
/// Handles retrieving all external logins linked to a User account.
/// </summary>
public sealed class GetUserExternalLoginsQueryHandler(IExternalLoginRepository externalLoginRepo)
    : IRequestHandler<GetUserExternalLoginsQuery, Result<IReadOnlyList<ExternalLoginItemDto>>>
{
    public async Task<Result<IReadOnlyList<ExternalLoginItemDto>>> Handle(
        GetUserExternalLoginsQuery request,
        CancellationToken ct
    )
    {
        var logins = await externalLoginRepo.GetByUserIdAsync(request.UserId, ct);
        IReadOnlyList<ExternalLoginItemDto> items = logins
            .Select(el => new ExternalLoginItemDto(
                el.Id,
                el.ProviderName,
                el.ProviderKey,
                el.Email,
                el.DisplayName,
                el.LinkedAt,
                el.LastUsedAt
            ))
            .ToList();

        return Result.Success(items);
    }
}
