using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.CustomerAccount;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Handler for GetCurrentCustomerAccountQuery - for authenticated customer accounts getting their own profile
/// </summary>
public sealed class GetCurrentCustomerAccountQueryHandler
    : IRequestHandler<GetCurrentCustomerAccountQuery, Result<CustomerAccountResponse>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentCustomerAccountQueryHandler"/>.
    /// </summary>
    /// <param name="customerAccountRepository">Repository for querying customer accounts.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCurrentCustomerAccountQueryHandler(
        ICustomerAccountRepository customerAccountRepository,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentCustomerAccountQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<CustomerAccountResponse>> Handle(
        GetCurrentCustomerAccountQuery request,
        CancellationToken ct
    )
    {
        if (
            !_currentUser.IsAuthenticated
            || _currentUser.IsAdmin
            || _currentUser.GetClaim(AccountPrincipalTypes.ClaimName)
                != AccountPrincipalTypes.CustomerAccount
            || _currentUser.Id is not Guid accountId
            || accountId == Guid.Empty
            || _currentUser.ClaimTenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || _currentUser.TenantId != tenantId
        )
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);
        }

        var user = await _customerAccountRepository.GetByIdAsync(accountId, ct);
        if (user == null || user.IsDeleted || !user.IsActive || user.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
        }

        return _mapper.Map<CustomerAccountResponse>(user);
    }
}
