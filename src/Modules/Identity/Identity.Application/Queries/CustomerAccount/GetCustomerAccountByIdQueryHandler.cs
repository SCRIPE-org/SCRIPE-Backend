using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.CustomerAccount;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.CustomerAccount;

/// <summary>
/// Handler for GetCustomerAccountByIdQuery
/// </summary>
public sealed class GetCustomerAccountByIdQueryHandler
    : IRequestHandler<GetCustomerAccountByIdQuery, Result<CustomerAccountResponse>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCustomerAccountByIdQueryHandler"/>.
    /// </summary>
    /// <param name="customerAccountRepository">Repository for querying customer accounts.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    public GetCustomerAccountByIdQueryHandler(
        ICustomerAccountRepository customerAccountRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetCustomerAccountByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<CustomerAccountResponse>> Handle(
        GetCustomerAccountByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customerAccount") }]
            );
        }
        var id = idDecrypted.Value;

        var customerAccount = await _customerAccountRepository.GetByIdAsync(id, ct);
        if (customerAccount == null || customerAccount.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "customer-accounts.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(customerAccount.TenantId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
            }
        }

        return _mapper.Map<CustomerAccountResponse>(customerAccount);
    }
}
