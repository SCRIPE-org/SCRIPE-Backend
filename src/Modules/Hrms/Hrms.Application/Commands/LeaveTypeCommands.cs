using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record CreateLeaveTypeCommand(CreateLeaveTypeRequest Request)
    : ICommand<LeaveTypeResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateLeaveTypeCommandHandler
    : IRequestHandler<CreateLeaveTypeCommand, Result<LeaveTypeResponse>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateLeaveTypeCommandHandler(
        ILeaveTypeRepository repository,
        IHrmsUnitOfWork uow,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _uow = uow;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveTypeResponse>> Handle(
        CreateLeaveTypeCommand command,
        CancellationToken ct
    )
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            tenantId
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        var req = command.Request;
        var cleanCode = req.Code.Trim().ToUpperInvariant();

        if (await _repository.ExistsByCodeAsync(cleanCode, null, ct))
        {
            return Error.Conflict(
                "DuplicateLeaveTypeCode",
                $"Leave type with code '{cleanCode}' already exists."
            );
        }

        var entity = new LeaveType
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = req.NameEn.Trim(),
            NameAr = req.NameAr.Trim(),
            Code = cleanCode,
            Category = req.Category,
            DeductsFromAnnualBalance =
                req.Category == LeaveCategory.Casual ? true : req.DeductsFromAnnualBalance,
            MaxConsecutiveDays = req.MaxConsecutiveDays,
            MaxDaysPerYear = req.MaxDaysPerYear,
            RequiresAttachment = req.RequiresAttachment,
            IsPaid = req.IsPaid,
            IsActive = true,
            Description = req.Description?.Trim(),
        };

        await _repository.AddAsync(entity, ct);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(entity.ToResponse(_ids));
    }
}

public sealed record UpdateLeaveTypeCommand(string Id, UpdateLeaveTypeRequest Request)
    : ICommand<LeaveTypeResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateLeaveTypeCommandHandler
    : IRequestHandler<UpdateLeaveTypeCommand, Result<LeaveTypeResponse>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateLeaveTypeCommandHandler(
        ILeaveTypeRepository repository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<LeaveTypeResponse>> Handle(
        UpdateLeaveTypeCommand command,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue)
        {
            return Error.Validation("InvalidId", "Invalid leave type ID.");
        }

        var entity = await _repository.GetByIdAsync(id.Value, ct);
        if (entity is null)
        {
            return Error.NotFound("LeaveTypeNotFound", "Leave type not found.");
        }

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            entity.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            entity.TenantId
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        var req = command.Request;
        var cleanCode = req.Code.Trim().ToUpperInvariant();

        if (await _repository.ExistsByCodeAsync(cleanCode, id.Value, ct))
        {
            return Error.Conflict(
                "DuplicateLeaveTypeCode",
                $"Leave type with code '{cleanCode}' already exists."
            );
        }

        entity.NameEn = req.NameEn.Trim();
        entity.NameAr = req.NameAr.Trim();
        entity.Code = cleanCode;
        entity.Category = req.Category;
        entity.DeductsFromAnnualBalance =
            req.Category == LeaveCategory.Casual ? true : req.DeductsFromAnnualBalance;
        entity.MaxConsecutiveDays = req.MaxConsecutiveDays;
        entity.MaxDaysPerYear = req.MaxDaysPerYear;
        entity.RequiresAttachment = req.RequiresAttachment;
        entity.IsPaid = req.IsPaid;
        entity.IsActive = req.IsActive;
        entity.Description = req.Description?.Trim();

        _repository.Update(entity);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(entity.ToResponse(_ids));
    }
}
