using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdateContactPointCommand
/// </summary>
public sealed class UpdateContactPointCommandHandler
    : IRequestHandler<UpdateContactPointCommand, Result>
{
    private readonly IContactPointRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateContactPointCommandHandler(
        IContactPointRepository repository,
        IPartyRepository partyRepository,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateContactPointCommand request, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var entity = await _repository.GetByIdAsync(request.Id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactPoint"));
        }

        var party = await _partyRepository.GetByIdAsync(request.PartyId, ct);
        if (party == null || party.IsDeleted || !party.IsActive)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        entity.PartyId = request.PartyId;
        entity.Type = request.Type;
        entity.Value = request.Value;
        entity.IsPrimary = request.IsPrimary;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
