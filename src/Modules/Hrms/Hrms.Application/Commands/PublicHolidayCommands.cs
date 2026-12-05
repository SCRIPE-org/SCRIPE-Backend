using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record CreatePublicHolidayCommand(CreatePublicHolidayRequest Request)
    : ICommand<PublicHolidayResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreatePublicHolidayCommandHandler
    : IRequestHandler<CreatePublicHolidayCommand, Result<PublicHolidayResponse>>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public CreatePublicHolidayCommandHandler(
        IPublicHolidayRepository repository,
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

    public async Task<Result<PublicHolidayResponse>> Handle(
        CreatePublicHolidayCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(req.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(req.BranchId);
            if (!branchId.HasValue)
            {
                return Error.Validation("InvalidBranchId", "Invalid branch ID.");
            }
        }

        if (await _repository.ExistsOnDateAsync(req.Date, branchId, null, ct))
        {
            return Error.Conflict(
                "DuplicateHolidayDate",
                $"A public holiday on date {req.Date:yyyy-MM-dd} already exists for this scope."
            );
        }

        var entity = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            NameEn = req.NameEn.Trim(),
            NameAr = req.NameAr.Trim(),
            Date = req.Date,
            Year = req.Date.Year,
            BranchId = branchId,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(entity.ToResponse(_ids));
    }
}

public sealed record UpdatePublicHolidayCommand(string Id, UpdatePublicHolidayRequest Request)
    : ICommand<PublicHolidayResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdatePublicHolidayCommandHandler
    : IRequestHandler<UpdatePublicHolidayCommand, Result<PublicHolidayResponse>>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;

    public UpdatePublicHolidayCommandHandler(
        IPublicHolidayRepository repository,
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

    public async Task<Result<PublicHolidayResponse>> Handle(
        UpdatePublicHolidayCommand command,
        CancellationToken ct
    )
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

        var req = command.Request;
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(req.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(req.BranchId);
            if (!branchId.HasValue)
            {
                return Error.Validation("InvalidBranchId", "Invalid branch ID.");
            }
        }

        if (await _repository.ExistsOnDateAsync(req.Date, branchId, id.Value, ct))
        {
            return Error.Conflict(
                "DuplicateHolidayDate",
                $"A public holiday on date {req.Date:yyyy-MM-dd} already exists for this scope."
            );
        }

        entity.NameEn = req.NameEn.Trim();
        entity.NameAr = req.NameAr.Trim();
        entity.Date = req.Date;
        entity.Year = req.Date.Year;
        entity.BranchId = branchId;
        entity.IsActive = req.IsActive;

        _repository.Update(entity);
        await _uow.SaveChangesAsync(ct);

        return Result.Success(entity.ToResponse(_ids));
    }
}

public sealed record DeletePublicHolidayCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DeletePublicHolidayCommandHandler
    : IRequestHandler<DeletePublicHolidayCommand, Result>
{
    private readonly IPublicHolidayRepository _repository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;

    public DeletePublicHolidayCommandHandler(
        IPublicHolidayRepository repository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _uow = uow;
        _idEncryption = idEncryption;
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

        _repository.Delete(entity);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
