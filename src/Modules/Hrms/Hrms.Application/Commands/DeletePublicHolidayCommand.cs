using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record DeletePublicHolidayCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Deletes a public holiday after verifying tenant ownership and operational branch scope.
/// </summary>
public sealed class DeletePublicHolidayCommandHandler
    : IRequestHandler<DeletePublicHolidayCommand, Result>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeletePublicHolidayCommandHandler(
        IPublicHolidayRepository repository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _uow = uow;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(DeletePublicHolidayCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid holiday ID.");
        }

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null)
        {
            return Error.NotFound("HolidayNotFound", "Public holiday not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            entity.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.BranchId,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies deleting this public holiday."
            );
        }

        _repository.Delete(entity);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
