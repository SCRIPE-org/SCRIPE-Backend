using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Handler for DeleteCustomerAccountCommand
/// </summary>
public sealed class DeleteCustomerAccountCommandHandler
    : IRequestHandler<DeleteCustomerAccountCommand, Result>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteCustomerAccountCommandHandler"/> class.
    /// </summary>
    public DeleteCustomerAccountCommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Deletes a customer account.
    /// </summary>
    public async Task<Result> Handle(DeleteCustomerAccountCommand request, CancellationToken ct)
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
            "customer-accounts.delete",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(customerAccount.TenantId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
            }
        }

        // Raised BEFORE Delete and inside the same unit of work: BaseDbContext sweeps
        // domain events into the outbox before base.SaveChangesAsync, so the "identity.customer-account deleted"
        // record commits in the same transaction as the delete. Publishing after SaveChangesAsync
        // instead would leave a window where the customer account is gone and nothing says so, which is exactly
        // the dangling reference this event exists to prevent.
        customerAccount.RaiseDeletedEvent();

        _customerAccountRepository.Delete(customerAccount);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
