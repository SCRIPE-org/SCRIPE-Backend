using AstraFlow.Mediator;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for DeletePersonProfileCommand
/// </summary>
public sealed class DeletePersonProfileCommandHandler
    : IRequestHandler<DeletePersonProfileCommand, Result>
{
    private readonly IPersonProfileRepository _repository;
    private readonly ILocalizer _l;

    public DeletePersonProfileCommandHandler(
        IPersonProfileRepository repository,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _l = localizer;
    }

    public async Task<Result> Handle(DeletePersonProfileCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("personProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("personProfile"));
        }

        return Error.Conflict(
            ErrorCodes.AlreadyExists,
            "Delete the owning Contact to retire this Person identity without leaving an active Contact without its required profile."
        );
    }
}
