using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for CreatePersonProfileCommand
/// </summary>
public sealed class CreatePersonProfileCommandHandler
    : IRequestHandler<CreatePersonProfileCommand, Result<Guid>>
{
    private readonly IPersonProfileRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreatePersonProfileCommandHandler(
        IPersonProfileRepository repository,
        IContactRepository contactRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _contactRepository = contactRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(CreatePersonProfileCommand request, CancellationToken ct)
    {
        // Guard against a null tenant context (e.g. a platform Super User who hasn't drilled
        // into/impersonated a tenant): BaseDbContext's global tenant query filter treats a NULL
        // TenantId row as visible to every tenant, so skipping this turns a missing guard into
        // a live cross-tenant leak. Must run before any entity construction.
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var contact = await _contactRepository.GetByIdAsync(request.ContactId, ct);
        if (contact == null || contact.IsDeleted || contact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        // Type invariant: PersonProfile is the Person-side child table. Without this, a
        // Type=Organization contact could acquire a Person child row (and vice versa via
        // CreateOrganizationProfileCommandHandler), even though ContactType models the two as
        // mutually exclusive.
        if (contact.Type != ContactType.Person)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a contact of type Person can have a PersonProfile record."
            );
        }

        // Pre-empt the DB's real unique index on ContactId (PersonProfileConfiguration.cs) with a
        // clean Conflict instead of an unhandled DbUpdateException at SaveChanges.
        if (await _repository.ContactIdExistsAsync(request.ContactId, tenantId.Value, ct: ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("personProfile"));
        }

        var entity = new PersonProfile
        {
            TenantId = tenantId,
            ContactId = request.ContactId,
            FirstName = request.FirstName,
            LastName = request.LastName,
            DateOfBirth = request.DateOfBirth,
            IsMinor = request.IsMinor,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
    }
}
