using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusByEncryptedIdCommand.</summary>
/// <summary>
/// Represents the UpdateLeadStatusByEncryptedIdCommandHandler type.
/// </summary>
public sealed class UpdateLeadStatusByEncryptedIdCommandHandler
    : IRequestHandler<UpdateLeadStatusByEncryptedIdCommand, Result>
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateLeadStatusByEncryptedIdCommandHandler(
        ISender mediator,
        IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateLeadStatusByEncryptedIdCommand request, CancellationToken ct)
    {
        var rawId = _idEncryption.TryDecrypt(request.EncryptedLeadId);
        if (rawId == null)
            return Error.Validation("invalid_id", "Invalid lead ID.");

        var innerCommand = new UpdateLeadStatusCommand(
            rawId.Value,
            request.NewStatus,
            request.Notes,
            request.SendNotification,
            request.EmailSubjectOverride,
            request.EmailBodyOverride);

        return await _mediator.Send(innerCommand, ct);
    }
}
