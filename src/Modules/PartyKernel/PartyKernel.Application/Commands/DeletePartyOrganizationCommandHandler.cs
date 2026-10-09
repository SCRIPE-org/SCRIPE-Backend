using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for DeletePartyOrganizationCommand
/// </summary>
public sealed class DeletePartyOrganizationCommandHandler : IRequestHandler<DeletePartyOrganizationCommand, Result>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public DeletePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
        IIdEncryptionService idEncryption,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result> Handle(DeletePartyOrganizationCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyOrganization") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyOrganization"));
        }

        return Error.Conflict(
            ErrorCodes.AlreadyExists,
            "Delete the owning Party to retire this Organization identity without leaving an active Party without its required profile.");
    }
}
