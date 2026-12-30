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
/// Handler for CreateContactPointCommand
/// </summary>
public sealed class CreateContactPointCommandHandler
    : IRequestHandler<CreateContactPointCommand, Result<Guid>>
{
    private readonly IContactPointRepository _repository;
    private readonly IContactPointCreateReceiptRepository _receipts;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateContactPointCommandHandler(
        IContactPointRepository repository,
        IContactPointCreateReceiptRepository receipts,
        IContactRepository contactRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _receipts = receipts;
        _contactRepository = contactRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(CreateContactPointCommand request, CancellationToken ct)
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

        if (request.KeyHash is not null)
        {
            var existingReceipt = await _receipts.FindAsync(tenantId.Value, request.KeyHash, ct);
            if (existingReceipt is not null)
            {
                return request.MatchesReceiptHash(existingReceipt.RequestHash)
                    ? Result.Replay(existingReceipt.ContactPointId)
                    : Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        "Idempotency-Key was already used for a different request."
                    );
            }
        }

        var contact = await _contactRepository.GetByIdAsync(request.ContactId, ct);
        if (contact == null || contact.IsDeleted || !contact.IsActive || contact.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        var entity = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = request.ContactId,
            Type = request.Type,
            Value = request.Value,
            IsPrimary = request.IsPrimary,
        };

        await _repository.AddAsync(entity, ct);
        if (request.KeyHash is not null)
        {
            await _receipts.AddAsync(
                new ContactPointCreateReceipt
                {
                    TenantId = tenantId,
                    KeyHash = request.KeyHash,
                    RequestHash = request.RequestHash,
                    ContactPointId = entity.Id,
                },
                ct
            );
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception) when (request.KeyHash is not null && !ct.IsCancellationRequested)
        {
            // A concurrent request may win the tenant/key unique constraint. Only replay a
            // committed receipt for the same payload; otherwise preserve the original failure.
            var winner = await _receipts.FindAsync(
                tenantId.Value,
                request.KeyHash,
                CancellationToken.None
            );
            if (winner is not null)
            {
                return request.MatchesReceiptHash(winner.RequestHash)
                    ? Result.Replay(winner.ContactPointId)
                    : Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        "Idempotency-Key was already used for a different request."
                    );
            }

            throw;
        }

        return entity.Id;
    }
}
