using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyRoleCommand
/// </summary>
public sealed class UpdatePartyRoleCommandHandler : IRequestHandler<UpdatePartyRoleCommand, Result>
{
    private readonly IPartyRoleRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdatePartyRoleCommandHandler(
        IPartyRoleRepository repository,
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

    public async Task<Result> Handle(UpdatePartyRoleCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyRole") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyRole"));
        }

        var party = await _partyRepository.GetByIdAsync(request.PartyId, ct);
        if (party == null || party.IsDeleted || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        entity.PartyId = request.PartyId;
        entity.RoleType = request.RoleType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
