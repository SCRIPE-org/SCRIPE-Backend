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
/// Handler for CreateOrganizationProfileCommand
/// </summary>
public sealed class CreateOrganizationProfileCommandHandler
    : IRequestHandler<CreateOrganizationProfileCommand, Result<Guid>>
{
    private readonly IOrganizationProfileRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateOrganizationProfileCommandHandler(
        IOrganizationProfileRepository repository,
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

    public async Task<Result<Guid>> Handle(
        CreateOrganizationProfileCommand request,
        CancellationToken ct
    )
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

        // Type invariant: OrganizationProfile is the Organization-side child table. Without this,
        // a Type=Person contact could acquire an Organization child row (and vice versa via
        // CreatePersonProfileCommandHandler), even though ContactType models the two as mutually
        // exclusive.
        if (contact.Type != ContactType.Organization)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a contact of type Organization can have a OrganizationProfile record."
            );
        }

        // Pre-empt the DB's real unique index on ContactId (OrganizationProfileConfiguration.cs)
        // with a clean Conflict instead of an unhandled DbUpdateException at SaveChanges.
        if (await _repository.ContactIdExistsAsync(request.ContactId, tenantId.Value, ct: ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l.AlreadyExists("organizationProfile")
            );
        }

        var entity = new OrganizationProfile
        {
            TenantId = tenantId,
            ContactId = request.ContactId,
            LegalName = request.LegalName,
            TaxId = request.TaxId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
    }
}
