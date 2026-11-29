using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles retrieving all external logins linked to an Admin account.
/// </summary>
/// <param name="externalLoginRepo">Repository for retrieving linked external login accounts.</param>
public sealed class GetAdminExternalLoginsQueryHandler(IExternalLoginRepository externalLoginRepo)
    : IRequestHandler<GetAdminExternalLoginsQuery, Result<IReadOnlyList<ExternalLoginItemDto>>>
{
    /// <summary>
    /// Handles <see cref="GetAdminExternalLoginsQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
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
