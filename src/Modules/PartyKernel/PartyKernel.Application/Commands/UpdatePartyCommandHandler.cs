using System;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyCommand
/// </summary>
public sealed class UpdatePartyCommandHandler : IRequestHandler<UpdatePartyCommand, Result>
{
    private readonly IPartyRepository _repository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly ILocalizer _l;

    public UpdatePartyCommandHandler(
        IPartyRepository repository,
        IPartyKernelUnitOfWork unitOfWork,
        IAdminReader adminReader,
        ICustomerAccountReader customerAccountReader,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _customerAccountReader = customerAccountReader;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdatePartyCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // Party is tenant-owned. Platform scope can surface legacy rows with no
        // TenantId, but there is no tenant against which linked Admin/User
        // references can be validated. Fail closed rather than mutate an
        // unscoped identity through this command.
        if (!entity.TenantId.HasValue || entity.TenantId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }
        var tenantId = entity.TenantId.Value;

        // Cross-module references: Admin/User live in Identity, which PartyKernel cannot
        // reference directly (rule 9). Validated via the read-only IAdminReader/ICustomerAccountReader
        // adapters against the party's own tenant — see F-18b. A party with no tenant
        // cannot be safely updated through this tenant-facing command.
        if (request.LinkedAdminId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(
                tenantId,
                request.LinkedAdminId.Value,
                ct
            );
            if (adminResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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
                "Party type is immutable after creation."
            );
        }

        if (!MatchesCurrentVersion(entity.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed after it was read. Reload the profile and retry the update."
            );
        }

        entity.DisplayName = request.DisplayName;
        entity.LinkedAdminId = request.LinkedAdminId;
        entity.LinkedCustomerAccountId = request.LinkedCustomerAccountId;
        entity.AdvanceRowVersion();

        var outcome = await _unitOfWork.SavePartyUpdateChangesAsync(ct);
        return outcome == PartyUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        requested is null || current is not null && current.AsSpan().SequenceEqual(requested);
}
