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

    public CreatePartyCommandHandler(
        IPartyRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreatePartyCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var maxParties = await _featureChecker.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", ct);
        if (maxParties >= 0)
        {
            var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxParties)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum party profiles limit reached ({maxParties}).");
            }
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
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}