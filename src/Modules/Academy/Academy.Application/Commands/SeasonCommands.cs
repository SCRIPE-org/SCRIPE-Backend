using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;

namespace Academy.Application.Commands;

public sealed record CreateSeasonCommand(
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate
) : IRequest<Result<SeasonDto>>;

public sealed class CreateSeasonCommandHandler : IRequestHandler<CreateSeasonCommand, Result<SeasonDto>>
{
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateSeasonCommandHandler(
        IAcademyRepository<AcademySeason> seasonRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _seasonRepository = seasonRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<SeasonDto>> Handle(CreateSeasonCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<SeasonDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<SeasonDto>(Error.Validation("NameEn", "English season name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<SeasonDto>(Error.Validation("NameAr", "Arabic season name is required."));
        }

        if (request.EndDate < request.StartDate)
        {
            return Result.Failure<SeasonDto>(Error.Validation("EndDate", "End date must be on or after start date."));
        }

        var season = new AcademySeason
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = SeasonStatus.Draft
        };

        await _seasonRepository.AddAsync(season, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new SeasonDto(
            season.Id,
            season.NameEn,
            season.NameAr,
            season.StartDate,
            season.EndDate,
            season.Status.ToString()
        );

        return Result<SeasonDto>.Success(dto);
    }
}

public sealed record UpdateSeasonCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    SeasonStatus Status
) : IRequest<Result<SeasonDto>>;

public sealed class UpdateSeasonCommandHandler : IRequestHandler<UpdateSeasonCommand, Result<SeasonDto>>
{
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateSeasonCommandHandler(
        IAcademyRepository<AcademySeason> seasonRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _seasonRepository = seasonRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<SeasonDto>> Handle(UpdateSeasonCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<SeasonDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<SeasonDto>(Error.Validation("NameEn", "English season name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<SeasonDto>(Error.Validation("NameAr", "Arabic season name is required."));
        }

        if (request.EndDate < request.StartDate)
        {
            return Result.Failure<SeasonDto>(Error.Validation("EndDate", "End date must be on or after start date."));
        }

        var season = await _seasonRepository.GetByIdAsync(request.Id, ct);
        if (season == null || season.TenantId != _currentUser.TenantId)
        {
            return Result.Failure<SeasonDto>(Error.NotFound("Season", "The requested season was not found."));
        }

        season.NameEn = request.NameEn.Trim();
        season.NameAr = request.NameAr.Trim();
        season.StartDate = request.StartDate;
        season.EndDate = request.EndDate;
        season.Status = request.Status;

        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new SeasonDto(
            season.Id,
            season.NameEn,
            season.NameAr,
            season.StartDate,
            season.EndDate,
            season.Status.ToString()
        );

        return Result<SeasonDto>.Success(dto);
    }
}
