using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyCommand
/// </summary>
public sealed class UpdatePartyCommandHandler : IRequestHandler<UpdatePartyCommand, Result>
{
    private readonly IPartyRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly ILocalizer _l;

    public UpdatePartyCommandHandler(
        IPartyRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdatePartyCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        // ADR-002: the Party category is a canonical identity invariant, not an editable profile field.
        // In particular, a Person may not be relabelled Organization while its child profile exists.
        if (request.Type != entity.Type)
        {
            return Error.Validation(ErrorCodes.ValidationFailed, "Party type cannot be changed after creation.");
        }

        // Cross-module references: Admin/User live in Identity, which PartyKernel cannot
        // reference directly (rule 9). Validated via the read-only IAdminReader/IUserReader
        // adapters against the party's own tenant — see F-18b. A party with no tenant
        // (system-level) has no tenant context to validate against, so this check is
        // skipped for that pre-existing edge case rather than inventing new behavior for it.
        if (request.LinkedAdminId.HasValue && entity.TenantId.HasValue)
        {
            var adminResult = await _adminReader.GetByIdAsync(entity.TenantId.Value, request.LinkedAdminId.Value, ct);
            if (adminResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }

        if (request.LinkedUserId.HasValue && entity.TenantId.HasValue)
        {
            var userResult = await _userReader.GetByIdAsync(entity.TenantId.Value, request.LinkedUserId.Value, ct);
            if (userResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        entity.DisplayName = request.DisplayName;
        entity.LinkedAdminId = request.LinkedAdminId;
        entity.LinkedUserId = request.LinkedUserId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}