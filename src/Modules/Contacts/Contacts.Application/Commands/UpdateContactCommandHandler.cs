using System;
using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateContactCommand
/// </summary>
public sealed class UpdateContactCommandHandler : IRequestHandler<UpdateContactCommand, Result>
{
    private readonly IContactRepository _repository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly IUserReader _userReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly ILocalizer _l;

    public UpdateContactCommandHandler(
        IContactRepository repository,
        IContactsUnitOfWork unitOfWork,
        IUserReader userReader,
        ICustomerAccountReader customerAccountReader,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _userReader = userReader;
        _customerAccountReader = customerAccountReader;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateContactCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contact") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        // Contact is tenant-owned. Platform scope can surface legacy rows with no
        // TenantId, but there is no tenant against which linked User/CustomerAccount
        // references can be validated. Fail closed rather than mutate an
        // unscoped identity through this command.
        if (!entity.TenantId.HasValue || entity.TenantId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }
        var tenantId = entity.TenantId.Value;

        // Cross-module references: User/CustomerAccount live in Identity, which Contacts cannot
        // reference directly (rule 9). Validated via the read-only IUserReader/ICustomerAccountReader
        // adapters against the contact's own tenant — see F-18b. A contact with no tenant
        // cannot be safely updated through this tenant-facing command.
        if (request.LinkedUserId.HasValue)
        {
            var userResult = await _userReader.GetByIdAsync(
                tenantId,
                request.LinkedUserId.Value,
                ct
            );
            if (userResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        if (request.LinkedCustomerAccountId.HasValue)
        {
            var userResult = await _customerAccountReader.GetByIdAsync(
                tenantId,
                request.LinkedCustomerAccountId.Value,
                ct
            );
            if (userResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
            }
        }

        if (entity.Type != request.Type)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Contact type is immutable after creation."
            );
        }

        if (!MatchesCurrentVersion(entity.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed after it was read. Reload the profile and retry the update."
            );
        }

        entity.DisplayName = request.DisplayName;
        entity.LinkedUserId = request.LinkedUserId;
        entity.LinkedCustomerAccountId = request.LinkedCustomerAccountId;
        entity.AdvanceRowVersion();

        var outcome = await _unitOfWork.SaveContactUpdateChangesAsync(ct);
        return outcome == ContactUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        requested is null || current is not null && current.AsSpan().SequenceEqual(requested);
}
