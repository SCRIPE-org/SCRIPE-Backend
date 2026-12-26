using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for DeletePartyOrganizationCommand
/// </summary>
public sealed class DeletePartyOrganizationCommandHandler
    : IRequestHandler<DeletePartyOrganizationCommand, Result>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly ILocalizer _l;

    public DeletePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result> Handle(DeletePartyOrganizationCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("organizationProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationProfile"));
        }

        return Error.Conflict(
            ErrorCodes.AlreadyExists,
            "Delete the owning Contact to retire this Organization identity without leaving an active Contact without its required profile."
        );
    }
}
