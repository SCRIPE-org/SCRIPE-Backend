using AstraFlow.Mediator;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for DeleteOrganizationProfileCommand
/// </summary>
public sealed class DeleteOrganizationProfileCommandHandler
    : IRequestHandler<DeleteOrganizationProfileCommand, Result>
{
    private readonly IOrganizationProfileRepository _repository;
    private readonly ILocalizer _l;

    public DeleteOrganizationProfileCommandHandler(
        IOrganizationProfileRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteOrganizationProfileCommand request, CancellationToken ct)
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
