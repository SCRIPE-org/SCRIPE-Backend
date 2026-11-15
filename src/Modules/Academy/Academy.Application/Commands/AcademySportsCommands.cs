using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Domain.Entities;

namespace Academy.Application.Commands;

public sealed record EnableAcademySportCommand(Guid SportId) : IRequest<Result>;

public sealed class EnableAcademySportCommandHandler : IRequestHandler<EnableAcademySportCommand, Result>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public EnableAcademySportCommandHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        ICurrentUser currentUser)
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

        var tenantId = _currentUser.TenantId.Value;

        var sport = await _sportsContract.GetSportByIdAsync(request.SportId, ct);
        if (sport == null || !sport.IsActive)
        {
            return Result.Failure(Error.NotFound("Sport not found in canonical catalog."));
        }

        var existing = (await _tenantSportRepository.FindAsync(
            ts => ts.TenantId == tenantId && ts.SportId == request.SportId, ct)).FirstOrDefault();

        if (existing == null)
        {
            var tenantSport = new AcademyTenantSport
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                SportId = request.SportId,
                IsActive = true,
                EnabledAt = DateTime.UtcNow,
                DisabledAt = null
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

public sealed record DisableAcademySportCommand(Guid SportId) : IRequest<Result>;

public sealed class DisableAcademySportCommandHandler : IRequestHandler<DisableAcademySportCommand, Result>
{
    private readonly IAcademyRepository<AcademyTenantSport> _tenantSportRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly IAcademySportsContract _sportsContract;
    private readonly ICurrentUser _currentUser;

    public DisableAcademySportCommandHandler(
        IAcademyRepository<AcademyTenantSport> tenantSportRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyUnitOfWork unitOfWork,
        IAcademySportsContract sportsContract,
        ICurrentUser currentUser)
    {
        _tenantSportRepository = tenantSportRepository;
        _programRepository = programRepository;
        _unitOfWork = unitOfWork;
        _sportsContract = sportsContract;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DisableAcademySportCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        var activePrograms = await _programRepository.FindAsync(
            p => p.TenantId == tenantId && p.SportId == request.SportId && !p.IsDeleted, ct);

        if (activePrograms.Count > 0)
        {
            var programNames = string.Join(", ", activePrograms.Select(p => p.NameEn));
            return Result.Failure(Error.Conflict(
                $"Cannot disable sport while active programs exist ({programNames}). Please archive or reassign programs first."));
        }

        var existing = (await _tenantSportRepository.FindAsync(
            ts => ts.TenantId == tenantId && ts.SportId == request.SportId, ct)).FirstOrDefault();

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
