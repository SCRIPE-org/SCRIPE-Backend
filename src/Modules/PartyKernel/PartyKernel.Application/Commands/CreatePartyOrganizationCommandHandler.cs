using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for CreatePartyOrganizationCommand
/// </summary>
public sealed class CreatePartyOrganizationCommandHandler : IRequestHandler<CreatePartyOrganizationCommand, Result<string>>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreatePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
        IPartyRepository partyRepository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreatePartyOrganizationCommand request, CancellationToken ct)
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

        var party = await _partyRepository.GetByIdAsync(request.PartyId, ct);
        if (party == null || party.IsDeleted || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // Type invariant: PartyOrganization is the Organization-side child table. Without this,
        // a Type=Person party could acquire an Organization child row (and vice versa via
        // CreatePartyPersonCommandHandler), even though PartyType models the two as mutually
        // exclusive.
        if (party.Type != PartyType.Organization)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a party of type Organization can have a PartyOrganization record.");
        }

        // Pre-empt the DB's real unique index on PartyId (PartyOrganizationConfiguration.cs)
        // with a clean Conflict instead of an unhandled DbUpdateException at SaveChanges.
        if (await _repository.PartyIdExistsAsync(request.PartyId, ct: ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("partyOrganization"));
        }

        var entity = new PartyOrganization
        {
            TenantId = tenantId,
            PartyId = request.PartyId,
            LegalName = request.LegalName,
            TaxId = request.TaxId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
