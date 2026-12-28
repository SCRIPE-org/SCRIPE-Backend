using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Commands.Auth;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Handles retrieving all external logins linked to a customer account.
/// </summary>
/// <param name="externalLoginRepo">Repository for retrieving linked external login accounts.</param>
public sealed class GetCustomerAccountExternalLoginsQueryHandler(
    IExternalLoginRepository externalLoginRepo
)
    : IRequestHandler<
        GetCustomerAccountExternalLoginsQuery,
        Result<IReadOnlyList<ExternalLoginItemDto>>
    >
{
    /// <summary>
    /// Handles <see cref="GetCustomerAccountExternalLoginsQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<IReadOnlyList<ExternalLoginItemDto>>> Handle(
        GetCustomerAccountExternalLoginsQuery request,
        CancellationToken ct
    )
    {
        var logins = await externalLoginRepo.GetByCustomerAccountIdAsync(
            request.CustomerAccountId,
            ct
        );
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
