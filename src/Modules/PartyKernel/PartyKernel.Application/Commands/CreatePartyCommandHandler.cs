using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for CreatePartyCommand
/// </summary>
public sealed class CreatePartyCommandHandler : IRequestHandler<CreatePartyCommand, Result<string>>
{
    private readonly IPartyRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IPartyTenantUsageStore _partyUsage;

    public CreatePartyCommandHandler(
        IPartyRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IPartyTenantUsageStore partyUsage)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _partyUsage = partyUsage;
    }

    public async Task<Result<string>> Handle(CreatePartyCommand request, CancellationToken ct)
    {
        // Guard against a null tenant context (e.g. a platform Super Admin who hasn't drilled
        // into/impersonated a tenant): BaseDbContext's global tenant query filter treats a NULL
        // TenantId row as visible to every tenant, so skipping this turns a missing guard into
        // a live cross-tenant leak. Must run before any entity construction. This also closes
        // the quota-check bug below: the party-limit feature check for a no-tenant caller
        // previously fell back to Guid.Empty and always rejected on the feature's default
        // limit of 0 — that code is now unreachable for a no-tenant caller.
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var tenantId = _currentUser.TenantId.Value;
        var maxParties = await _featureChecker.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", ct);
        if (!await _partyUsage.TryReserveAsync(tenantId, maxParties, ct))
        {
            return Error.Validation(ErrorCodes.QuotaExceeded, $"Maximum party profiles limit reached ({maxParties}).");
        }
        // Cross-module references: Admin/User live in Identity, which PartyKernel cannot
        // reference directly (rule 9). Validated via the read-only IAdminReader/IUserReader
        // adapters against the current tenant — see F-18b. No tenant context (system-level
        // creation) skips this check rather than inventing new behavior for that edge case.
        if (request.LinkedAdminId.HasValue && _currentUser.TenantId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(_currentUser.TenantId.Value, request.LinkedAdminId.Value, ct);
            if (adminResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        if (request.LinkedUserId.HasValue && _currentUser.TenantId.HasValue)
        {
            var userResult = await _userReader.GetByIdAsync(_currentUser.TenantId.Value, request.LinkedUserId.Value, ct);
            if (userResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        var entity = new Party
        {
            TenantId = _currentUser.TenantId,
            Type = request.Type,
            DisplayName = request.DisplayName,
            LinkedAdminId = request.LinkedAdminId,
            LinkedUserId = request.LinkedUserId,
        };

        await _repository.AddAsync(entity, ct);
        var saveOutcome = await _unitOfWork.SavePartyCreateChangesAsync(ct);
        if (saveOutcome == PartyCreateSaveOutcome.QuotaChangedConcurrently)
        {
            return Error.Validation(
                ErrorCodes.QuotaExceeded,
                "The maximum party profiles limit was reached by a concurrent create.");
        }

        return _idEncryption.Encrypt(entity.Id);
    }
}
