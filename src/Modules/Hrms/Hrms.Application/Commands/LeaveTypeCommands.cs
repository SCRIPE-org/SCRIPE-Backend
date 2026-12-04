using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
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

    public CreateLeaveTypeCommandHandler(
        ILeaveTypeRepository repository,
        IHrmsUnitOfWork uow,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _uow = uow;
        _ids = ids;
    }

    public async Task<Result<LeaveTypeResponse>> Handle(
        CreateLeaveTypeCommand command,
        CancellationToken ct
    )
    {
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

    public UpdateLeaveTypeCommandHandler(
        ILeaveTypeRepository repository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids
    )
    {
        _repository = repository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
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

public sealed record SeedDefaultLeaveTypesCommand
    : ICommand<int>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SeedDefaultLeaveTypesCommandHandler
    : IRequestHandler<SeedDefaultLeaveTypesCommand, Result<int>>
{
    private readonly ILeaveTypeRepository _repository;
    private readonly IHrmsUnitOfWork _uow;

    public SeedDefaultLeaveTypesCommandHandler(ILeaveTypeRepository repository, IHrmsUnitOfWork uow)
    {
        _repository = repository;
        _uow = uow;
    }

    public async Task<Result<int>> Handle(
        SeedDefaultLeaveTypesCommand command,
        CancellationToken ct
    )
    {
        var defaults = new (
            string Code,
            string NameEn,
            string NameAr,
            LeaveCategory Category,
            bool DeductsAnnual,
            int? MaxConsec,
            int? MaxYear,
            bool ReqAttach,
            bool IsPaid
        )[]
        {
            (
                "ANNUAL",
                "Annual Leave",
                "إجازة سنوية",
                LeaveCategory.Annual,
                true,
                null,
                null,
                false,
                true
            ),
            (
                "CASUAL",
                "Casual Leave",
                "إجازة عارضة",
                LeaveCategory.Casual,
                true,
                2,
                7,
                false,
                true
            ),
            (
                "SICK",
                "Sick Leave",
                "إجازة مرضية",
                LeaveCategory.Sick,
                false,
                null,
                null,
                true,
                true
            ),
            (
                "MATERNITY",
                "Maternity Leave",
                "إجازة وضع",
                LeaveCategory.Maternity,
                false,
                90,
                90,
                true,
                true
            ),
            (
                "UNPAID",
                "Unpaid Leave",
                "إجازة بدون راتب",
                LeaveCategory.Unpaid,
                false,
                null,
                null,
                false,
                false
            ),
            (
                "STUDY",
                "Study & Exam Leave",
                "إجازة دراسية / امتحانات",
                LeaveCategory.Study,
                false,
                null,
                null,
                true,
                true
            ),
            (
                "SPECIAL",
                "Special Statutory Leave",
                "إجازة خاصة ورسمية",
                LeaveCategory.Special,
                false,
                null,
                null,
                false,
                true
            ),
        };

        int addedCount = 0;
        foreach (var d in defaults)
        {
            if (!await _repository.ExistsByCodeAsync(d.Code, null, ct))
            {
                var item = new LeaveType
                {
                    Id = Guid.NewGuid(),
                    Code = d.Code,
                    NameEn = d.NameEn,
                    NameAr = d.NameAr,
                    Category = d.Category,
                    DeductsFromAnnualBalance = d.DeductsAnnual,
                    MaxConsecutiveDays = d.MaxConsec,
                    MaxDaysPerYear = d.MaxYear,
                    RequiresAttachment = d.ReqAttach,
                    IsPaid = d.IsPaid,
                    IsActive = true,
                };
                await _repository.AddAsync(item, ct);
                addedCount++;
            }
        }

        if (addedCount > 0)
        {
            await _uow.SaveChangesAsync(ct);
        }

        return Result.Success(addedCount);
    }
}
