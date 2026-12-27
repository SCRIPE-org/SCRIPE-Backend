using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Handler for UpdateCustomerAccountCommand
/// </summary>
public sealed class UpdateCustomerAccountCommandHandler
    : IRequestHandler<UpdateCustomerAccountCommand, Result>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCustomerAccountCommandHandler"/>.
    /// </summary>
    public UpdateCustomerAccountCommandHandler(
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
    /// Updates profile attributes for an existing end user.
    /// </summary>
    public async Task<Result> Handle(UpdateCustomerAccountCommand request, CancellationToken ct)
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

        if (
            request.RowVersion is { Length: > 0 }
            && customerAccount.RowVersion is { Length: > 0 }
            && !customerAccount.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The customer account record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "customer-accounts.update",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(customerAccount.TenantId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
            }
        }

        // Update fields if provided
        if (request.FirstName != null)
            customerAccount.FirstName = request.FirstName;
        if (request.LastName != null)
            customerAccount.LastName = request.LastName;
        if (request.MiddleName != null)
            customerAccount.MiddleName = request.MiddleName;
        if (request.BirthDate.HasValue)
            customerAccount.BirthDate = request.BirthDate;
        if (request.Gender.HasValue)
            customerAccount.Gender = request.Gender;
        if (request.Country != null)
            customerAccount.Country = request.Country;
        if (request.Government != null)
            customerAccount.Government = request.Government;
        if (request.City != null)
            customerAccount.City = request.City;

        customerAccount.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The customer account record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }
        return Result.Success();
    }
}
