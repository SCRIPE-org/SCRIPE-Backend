using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for CreateContactRoleCommand
/// </summary>
public sealed class CreateContactRoleCommandHandler
    : IRequestHandler<CreateContactRoleCommand, Result<Guid>>
{
    private readonly IContactRoleRepository _repository;
    private readonly IContactRepository _partyRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateContactRoleCommandHandler(
        IContactRoleRepository repository,
        IContactRepository partyRepository,
        IContactsUnitOfWork unitOfWork,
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

    public async Task<Result<Guid>> Handle(CreateContactRoleCommand request, CancellationToken ct)
    {
        // Guard against a null tenant context (e.g. a platform Super Admin who hasn't drilled
        // into/impersonated a tenant): BaseDbContext's global tenant query filter treats a NULL
        // TenantId row as visible to every tenant, so skipping this turns a missing guard into
        // a live cross-tenant leak. Must run before any entity construction.
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var party = await _partyRepository.GetByIdAsync(request.ContactId, ct);
        if (party == null || party.IsDeleted || party.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var entity = new ContactRole
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = request.ContactId,
            RoleType = request.RoleType,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
    }
}
