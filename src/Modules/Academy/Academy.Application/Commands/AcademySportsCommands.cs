using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Academy.Application.Commands;

[NaturallyIdempotent("Toggles a tenant sport flag idempotently to active for the same sport ID")]
public sealed record EnableAcademySportCommand(Guid SportId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class EnableAcademySportCommandHandler
    : IRequestHandler<EnableAcademySportCommand, Result>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ISportsCoreContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public EnableAcademySportCommandHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        IAcademyUnitOfWork unitOfWork,
        ISportsCoreContract sportsContract,
        ICurrentUser currentUser
    )
    {
        _tenantSportRepository = tenantSportRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(EnableAcademySportCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));
        }

        if (request.SportId == Guid.Empty)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.InvalidId, "Invalid sport identifier.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        var sportResult = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (!sportResult.IsSuccess)
        {
            return Result.Failure(sportResult.Error);
        }

        var sport = sportResult.Value;
        if (sport == null || !sport.IsActive)
        {
            return Result.Failure(Error.NotFound("Sport not found in canonical catalog."));
        }

        var existing = (
            await _tenantSportRepository.FindAsync(
                ts => ts.TenantId == tenantId && ts.SportId == request.SportId,
                ct
            )
        ).FirstOrDefault();

        if (existing == null)
        {
            var tenantSport = new AcademyTenantSport
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SportId = request.SportId,
                IsActive = true,
                EnabledAt = DateTime.UtcNow,
                DisabledAt = null,
            };
            await _tenantSportRepository.AddAsync(tenantSport, ct);
        }
        else
        {
            existing.IsActive = true;
            existing.EnabledAt = DateTime.UtcNow;
            existing.DisabledAt = null;
            _tenantSportRepository.Update(existing);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

[NaturallyIdempotent("Toggles a tenant sport flag idempotently to inactive for the same sport ID")]
public sealed record DisableAcademySportCommand(Guid SportId) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class DisableAcademySportCommandHandler
    : IRequestHandler<DisableAcademySportCommand, Result>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DisableAcademySportCommandHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _tenantSportRepository = tenantSportRepository;
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DisableAcademySportCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));
        }

        if (request.SportId == Guid.Empty)
        {
            return Result.Failure(
                Error.Validation(ErrorCodes.InvalidId, "Invalid sport identifier.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        var activePrograms = await _programRepository.FindAsync(
            p => p.TenantId == tenantId && p.SportId == request.SportId && !p.IsDeleted,
            ct
        );

        if (activePrograms.Count > 0)
        {
            var programNames = string.Join(", ", activePrograms.Select(p => p.NameEn));
            return Result.Failure(
                Error.Conflict(
                    $"Cannot disable sport while active programs exist ({programNames}). Please archive or reassign programs first."
                )
            );
        }

        var existing = (
            await _tenantSportRepository.FindAsync(
                ts => ts.TenantId == tenantId && ts.SportId == request.SportId,
                ct
            )
        ).FirstOrDefault();

        if (existing != null)
        {
            existing.IsActive = false;
            existing.DisabledAt = DateTime.UtcNow;
            _tenantSportRepository.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return Result.Success();
    }
}
