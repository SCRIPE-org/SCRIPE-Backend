using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Compensation;

public sealed record CancelCompensationComponentCommand(
    string Id,
    CancelCompensationComponentRequest Request
) : ICommand<CompensationComponentResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CancelCompensationComponentCommandValidator
    : AbstractValidator<CancelCompensationComponentCommand>
{
    public CancelCompensationComponentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Component ID is required.");

        RuleFor(x => x.Request.CancellationReason)
            .NotEmpty()
            .WithMessage("Cancellation reason is required.")
            .MaximumLength(500)
            .WithMessage("Cancellation reason cannot exceed 500 characters.");
    }
}

public sealed class CancelCompensationComponentCommandHandler
    : IRequestHandler<CancelCompensationComponentCommand, Result<CompensationComponentResponse>>
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CancelCompensationComponentCommandHandler(
        ICompensationComponentRepository componentRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        SecureIdMapper ids,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _componentRepository = componentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _ids = ids;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CompensationComponentResponse>> Handle(
        CancelCompensationComponentCommand command,
        CancellationToken ct
    )
    {
        var componentId = _idEncryption.TryDecrypt(command.Id);
        if (!componentId.HasValue)
        {
            return Error.Validation("InvalidComponentId", "Invalid compensation component ID.");
        }

        var component = await _componentRepository.GetByIdAsync(componentId.Value, ct);
        if (component is null)
        {
            return Error.NotFound("ComponentNotFound", "Compensation component not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                component.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepository,
            _scopeResolver,
            _currentUser,
            component.StaffMemberId,
            ct,
            "StaffNotFound",
            "Operational branch scope denies cancelling this compensation component."
        );
        if (staffAccess.IsFailure)
        {
            return Error.Forbidden(staffAccess.Error.Code, staffAccess.Error.Message);
        }

        if (component.Status == CompensationComponentStatus.Cancelled)
        {
            return Error.Conflict(
                "AlreadyCancelled",
                "This compensation component has already been cancelled."
            );
        }

        component.Status = CompensationComponentStatus.Cancelled;
        component.CancellationReason = command.Request.CancellationReason.Trim();
        component.CancelledAt = DateTime.UtcNow;
        component.CancelledByUserId = _currentUser.Id;

        _componentRepository.Update(component);
        await _unitOfWork.SaveChangesAsync(ct);

        var response = component.ToResponse(_ids);

        var canViewAmount =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("compensation-components.view")
            || _currentUser.HasPermission("compensation.view");

        return Result.Success(canViewAmount ? response : response with { Amount = null });
    }
}
