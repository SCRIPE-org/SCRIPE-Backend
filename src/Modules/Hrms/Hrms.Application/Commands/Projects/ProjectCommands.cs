using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Projects;

internal static class ProjectDtoMapper
{
    public static HrmsProjectDto ToDto(HrmsProject p, IIdEncryptionService enc) =>
        new(
            enc.Encrypt(p.Id),
            p.Code,
            p.Name,
            p.NameAr,
            p.Description,
            p.ClientName,
            p.ContractReference,
            p.Status,
            p.BranchId.HasValue ? enc.Encrypt(p.BranchId.Value) : null,
            p.DepartmentId.HasValue ? enc.Encrypt(p.DepartmentId.Value) : null,
            p.ProjectManagerStaffId.HasValue ? enc.Encrypt(p.ProjectManagerStaffId.Value) : null,
            p.ProjectManager?.DisplayName,
            p.StartDate,
            p.PlannedEndDate,
            p.ActualEndDate,
            p.BudgetAmount,
            p.Currency,
            p.Sites?.Count(s => !s.IsDeleted) ?? 0,
            p.Assignments?.Count(a => !a.IsDeleted && a.IsActive) ?? 0,
            p.CreatedAt,
            p.ModifiedAt
        );

    public static ConstructionSiteDto ToDto(ConstructionSite s, IIdEncryptionService enc) =>
        new(
            enc.Encrypt(s.Id),
            enc.Encrypt(s.ProjectId),
            s.Project?.Code ?? string.Empty,
            s.Project?.Name ?? string.Empty,
            s.Code,
            s.Name,
            s.NameAr,
            s.Address,
            s.City,
            s.OrganizationSiteId.HasValue ? enc.Encrypt(s.OrganizationSiteId.Value) : null,
            s.BranchId.HasValue ? enc.Encrypt(s.BranchId.Value) : null,
            s.SiteSupervisorStaffId.HasValue ? enc.Encrypt(s.SiteSupervisorStaffId.Value) : null,
            s.SiteSupervisor?.DisplayName,
            s.Status,
            s.Latitude,
            s.Longitude,
            s.GeofenceRadiusMeters,
            s.RequireGeofenceCheck,
            s.TimeZone,
            s.CreatedAt
        );

    public static ProjectStaffAssignmentDto ToDto(
        ProjectStaffAssignment a,
        IIdEncryptionService enc
    ) =>
        new(
            enc.Encrypt(a.Id),
            enc.Encrypt(a.ProjectId),
            a.Project?.Code ?? string.Empty,
            a.Project?.Name ?? string.Empty,
            a.ConstructionSiteId.HasValue ? enc.Encrypt(a.ConstructionSiteId.Value) : null,
            a.ConstructionSite?.Name,
            enc.Encrypt(a.StaffMemberId),
            a.StaffMember?.EmployeeCode ?? string.Empty,
            a.StaffMember?.DisplayName ?? string.Empty,
            a.RoleOnProject,
            a.AllocationPercentage,
            a.EffectiveFrom,
            a.EffectiveTo,
            a.IsPrimary,
            a.IsActive,
            a.Notes
        );
}

// ── CREATE PROJECT ───────────────────────────────────────────────────
public sealed record CreateHrmsProjectCommand(CreateHrmsProjectRequest Request)
    : ICommand<HrmsProjectDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateHrmsProjectCommandValidator : AbstractValidator<CreateHrmsProjectCommand>
{
    public CreateHrmsProjectCommandValidator()
    {
        RuleFor(x => x.Request.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.NameAr).MaximumLength(200);
        RuleFor(x => x.Request.Description).MaximumLength(1000);
        RuleFor(x => x.Request.ClientName).MaximumLength(200);
        RuleFor(x => x.Request.ContractReference).MaximumLength(100);
        RuleFor(x => x.Request.Currency).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Request.BudgetAmount).GreaterThanOrEqualTo(0).When(x => x.Request.BudgetAmount.HasValue);
        RuleFor(x => x.Request.PlannedEndDate)
            .GreaterThanOrEqualTo(x => x.Request.StartDate!.Value)
            .When(x => x.Request.StartDate.HasValue && x.Request.PlannedEndDate.HasValue)
            .WithMessage("Planned end date must be on or after start date.");
    }
}

public sealed class CreateHrmsProjectCommandHandler(
    IHrmsProjectRepository projectRepo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser,
    IBranchReader? branchReader = null,
    IDepartmentReader? departmentReader = null
) : IRequestHandler<CreateHrmsProjectCommand, Result<HrmsProjectDto>>
{
    public async Task<Result<HrmsProjectDto>> Handle(
        CreateHrmsProjectCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;
        var code = req.Code.Trim().ToUpperInvariant();

        if (await projectRepo.GetByCodeAsync(tenantId, code, ct) is not null)
            return Error.Conflict("ProjectCodeExists", $"Project code '{code}' already exists.");

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(req.BranchId))
        {
            branchId = enc.TryDecrypt(req.BranchId);
            if (!branchId.HasValue)
                return Error.Validation("InvalidBranchId", "Invalid branch ID.");
            if (branchReader is not null)
            {
                var br = await branchReader.GetByIdAsync(tenantId, branchId.Value, ct);
                if (br.IsFailure)
                    return Error.Validation("BranchNotFound", "Referenced branch not found.");
            }
        }

        Guid? deptId = null;
        if (!string.IsNullOrWhiteSpace(req.DepartmentId))
        {
            deptId = enc.TryDecrypt(req.DepartmentId);
            if (!deptId.HasValue)
                return Error.Validation("InvalidDepartmentId", "Invalid department ID.");
            if (departmentReader is not null)
            {
                var dr = await departmentReader.GetByIdAsync(tenantId, deptId.Value, ct);
                if (dr.IsFailure)
                    return Error.Validation("DepartmentNotFound", "Referenced department not found.");
            }
        }

        Guid? pmId = null;
        StaffMember? pm = null;
        if (!string.IsNullOrWhiteSpace(req.ProjectManagerStaffId))
        {
            pmId = enc.TryDecrypt(req.ProjectManagerStaffId);
            if (!pmId.HasValue)
                return Error.Validation("InvalidManagerId", "Invalid project manager ID.");
            pm = await staffRepo.GetByIdAsync(pmId.Value, ct);
            if (pm is null || pm.TenantId != tenantId)
                return Error.Validation("ManagerNotFound", "Project manager not found.");
        }

        var project = new HrmsProject
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = code,
            Name = req.Name.Trim(),
            NameAr = req.NameAr?.Trim(),
            Description = req.Description?.Trim(),
            ClientName = req.ClientName?.Trim(),
            ContractReference = req.ContractReference?.Trim(),
            Status = HrmsProjectStatus.Planned,
            BranchId = branchId,
            DepartmentId = deptId,
            ProjectManagerStaffId = pmId,
            ProjectManager = pm,
            StartDate = req.StartDate,
            PlannedEndDate = req.PlannedEndDate,
            BudgetAmount = req.BudgetAmount,
            Currency = req.Currency.Trim().ToUpperInvariant(),
        };

        await projectRepo.AddAsync(project, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(project, enc);
    }
}

// ── UPDATE PROJECT ───────────────────────────────────────────────────
public sealed record UpdateHrmsProjectCommand(string Id, UpdateHrmsProjectRequest Request)
    : ICommand<HrmsProjectDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateHrmsProjectCommandValidator : AbstractValidator<UpdateHrmsProjectCommand>
{
    public UpdateHrmsProjectCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.NameAr).MaximumLength(200);
        RuleFor(x => x.Request.Description).MaximumLength(1000);
        RuleFor(x => x.Request.ClientName).MaximumLength(200);
        RuleFor(x => x.Request.ContractReference).MaximumLength(100);
        RuleFor(x => x.Request.Currency).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Request.BudgetAmount).GreaterThanOrEqualTo(0).When(x => x.Request.BudgetAmount.HasValue);
    }
}

public sealed class UpdateHrmsProjectCommandHandler(
    IHrmsProjectRepository projectRepo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<UpdateHrmsProjectCommand, Result<HrmsProjectDto>>
{
    public async Task<Result<HrmsProjectDto>> Handle(
        UpdateHrmsProjectCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue)
            return Error.Validation("InvalidProjectId", "Invalid project ID.");

        var project = await projectRepo.GetByIdAsync(id.Value, ct);
        if (project is null || project.TenantId != currentUser.TenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");

        if (project.Status == HrmsProjectStatus.Archived)
            return Error.Conflict("ProjectArchived", "Archived projects cannot be edited.");

        var req = command.Request;
        if (req.StartDate.HasValue && req.PlannedEndDate.HasValue && req.PlannedEndDate < req.StartDate)
            return Error.Validation("InvalidDates", "Planned end date must be on or after start date.");

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(req.BranchId))
        {
            branchId = enc.TryDecrypt(req.BranchId);
            if (!branchId.HasValue) return Error.Validation("InvalidBranchId", "Invalid branch ID.");
        }

        Guid? deptId = null;
        if (!string.IsNullOrWhiteSpace(req.DepartmentId))
        {
            deptId = enc.TryDecrypt(req.DepartmentId);
            if (!deptId.HasValue) return Error.Validation("InvalidDepartmentId", "Invalid department ID.");
        }

        Guid? pmId = null;
        StaffMember? pm = null;
        if (!string.IsNullOrWhiteSpace(req.ProjectManagerStaffId))
        {
            pmId = enc.TryDecrypt(req.ProjectManagerStaffId);
            if (!pmId.HasValue) return Error.Validation("InvalidManagerId", "Invalid project manager ID.");
            pm = await staffRepo.GetByIdAsync(pmId.Value, ct);
            if (pm is null || pm.TenantId != currentUser.TenantId)
                return Error.Validation("ManagerNotFound", "Project manager not found.");
        }

        project.Name = req.Name.Trim();
        project.NameAr = req.NameAr?.Trim();
        project.Description = req.Description?.Trim();
        project.ClientName = req.ClientName?.Trim();
        project.ContractReference = req.ContractReference?.Trim();
        project.BranchId = branchId;
        project.DepartmentId = deptId;
        project.ProjectManagerStaffId = pmId;
        project.ProjectManager = pm;
        project.StartDate = req.StartDate;
        project.PlannedEndDate = req.PlannedEndDate;
        project.ActualEndDate = req.ActualEndDate;
        project.BudgetAmount = req.BudgetAmount;
        project.Currency = req.Currency.Trim().ToUpperInvariant();

        await projectRepo.UpdateAsync(project, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(project, enc);
    }
}

// ── CHANGE PROJECT STATUS ────────────────────────────────────────────
public sealed record ChangeHrmsProjectStatusCommand(
    string Id,
    ChangeHrmsProjectStatusRequest Request
) : ICommand<HrmsProjectDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ChangeHrmsProjectStatusCommandHandler(
    IHrmsProjectRepository projectRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ChangeHrmsProjectStatusCommand, Result<HrmsProjectDto>>
{
    public async Task<Result<HrmsProjectDto>> Handle(
        ChangeHrmsProjectStatusCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidProjectId", "Invalid project ID.");

        var project = await projectRepo.GetByIdAsync(id.Value, ct);
        if (project is null || project.TenantId != currentUser.TenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");

        if (project.Status == HrmsProjectStatus.Archived && command.Request.Status != HrmsProjectStatus.Archived)
            return Error.Conflict("ProjectArchived", "Archived projects cannot transition back.");

        project.Status = command.Request.Status;
        if (command.Request.Status == HrmsProjectStatus.Completed)
            project.ActualEndDate = command.Request.ActualEndDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        await projectRepo.UpdateAsync(project, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(project, enc);
    }
}

// ── DELETE PROJECT ───────────────────────────────────────────────────
public sealed record DeleteHrmsProjectCommand(string Id)
    : ICommand<bool>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DeleteHrmsProjectCommandHandler(
    IHrmsProjectRepository projectRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<DeleteHrmsProjectCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteHrmsProjectCommand command, CancellationToken ct)
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidProjectId", "Invalid project ID.");

        var project = await projectRepo.GetByIdAsync(id.Value, ct);
        if (project is null || project.TenantId != currentUser.TenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");

        if (await projectRepo.HasBlockingChildrenAsync(project.Id, ct))
            return Error.Conflict(
                "ProjectHasReferences",
                "Cannot delete project with linked sites, workforce assignments, daily wages, or labour cost lines. Archive it instead."
            );

        await projectRepo.DeleteAsync(project, ct);
        await uow.SaveChangesAsync(ct);
        return true;
    }
}

// ── CREATE CONSTRUCTION SITE ─────────────────────────────────────────
public sealed record CreateConstructionSiteCommand(CreateConstructionSiteRequest Request)
    : ICommand<ConstructionSiteDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateConstructionSiteCommandValidator
    : AbstractValidator<CreateConstructionSiteCommand>
{
    public CreateConstructionSiteCommandValidator()
    {
        RuleFor(x => x.Request.ProjectId).NotEmpty();
        RuleFor(x => x.Request.Code).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Address).MaximumLength(500);
        RuleFor(x => x.Request.GeofenceRadiusMeters).InclusiveBetween(10, 50_000);
        RuleFor(x => x.Request.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Request.Latitude.HasValue);
        RuleFor(x => x.Request.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Request.Longitude.HasValue);
        RuleFor(x => x.Request.TimeZone).NotEmpty().MaximumLength(64);
    }
}

public sealed class CreateConstructionSiteCommandHandler(
    IConstructionSiteRepository siteRepo,
    IHrmsProjectRepository projectRepo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser,
    ISiteReader? orgSiteReader = null
) : IRequestHandler<CreateConstructionSiteCommand, Result<ConstructionSiteDto>>
{
    public async Task<Result<ConstructionSiteDto>> Handle(
        CreateConstructionSiteCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var projectId = enc.TryDecrypt(req.ProjectId);
        if (!projectId.HasValue) return Error.Validation("InvalidProjectId", "Invalid project ID.");
        var project = await projectRepo.GetByIdAsync(projectId.Value, ct);
        if (project is null || project.TenantId != tenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");

        var code = req.Code.Trim().ToUpperInvariant();
        if (await siteRepo.GetByCodeAsync(tenantId, code, ct) is not null)
            return Error.Conflict("SiteCodeExists", $"Site code '{code}' already exists.");

        if (req.Latitude.HasValue != req.Longitude.HasValue)
            return Error.Validation("IncompleteCoordinates", "Provide both latitude and longitude.");

        Guid? orgSiteId = null;
        if (!string.IsNullOrWhiteSpace(req.OrganizationSiteId))
        {
            orgSiteId = enc.TryDecrypt(req.OrganizationSiteId);
            if (!orgSiteId.HasValue)
                return Error.Validation("InvalidOrganizationSiteId", "Invalid organization site ID.");
            if (orgSiteReader is not null)
            {
                var sr = await orgSiteReader.GetByIdAsync(tenantId, orgSiteId.Value, ct);
                if (sr.IsFailure)
                    return Error.Validation("OrganizationSiteNotFound", "Organization site not found.");
            }
        }

        Guid? supervisorId = null;
        StaffMember? supervisor = null;
        if (!string.IsNullOrWhiteSpace(req.SiteSupervisorStaffId))
        {
            supervisorId = enc.TryDecrypt(req.SiteSupervisorStaffId);
            if (!supervisorId.HasValue)
                return Error.Validation("InvalidSupervisorId", "Invalid site supervisor ID.");
            supervisor = await staffRepo.GetByIdAsync(supervisorId.Value, ct);
            if (supervisor is null || supervisor.TenantId != tenantId)
                return Error.Validation("SupervisorNotFound", "Site supervisor not found.");
        }

        var site = new ConstructionSite
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Project = project,
            Code = code,
            Name = req.Name.Trim(),
            NameAr = req.NameAr?.Trim(),
            Address = req.Address?.Trim(),
            City = req.City?.Trim(),
            OrganizationSiteId = orgSiteId,
            BranchId = !string.IsNullOrWhiteSpace(req.BranchId) ? enc.TryDecrypt(req.BranchId) : project.BranchId,
            SiteSupervisorStaffId = supervisorId,
            SiteSupervisor = supervisor,
            Status = ConstructionSiteStatus.Active,
            Latitude = req.Latitude,
            Longitude = req.Longitude,
            GeofenceRadiusMeters = req.GeofenceRadiusMeters,
            RequireGeofenceCheck = req.RequireGeofenceCheck,
            TimeZone = string.IsNullOrWhiteSpace(req.TimeZone) ? "Africa/Cairo" : req.TimeZone.Trim(),
        };

        await siteRepo.AddAsync(site, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(site, enc);
    }
}

// ── UPDATE CONSTRUCTION SITE ─────────────────────────────────────────
public sealed record UpdateConstructionSiteCommand(string Id, UpdateConstructionSiteRequest Request)
    : ICommand<ConstructionSiteDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class UpdateConstructionSiteCommandValidator
    : AbstractValidator<UpdateConstructionSiteCommand>
{
    public UpdateConstructionSiteCommandValidator()
    {
        RuleFor(x => x.Request.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Request.Address).MaximumLength(500);
        RuleFor(x => x.Request.GeofenceRadiusMeters).InclusiveBetween(10, 50_000);
        RuleFor(x => x.Request.Latitude).InclusiveBetween(-90m, 90m).When(x => x.Request.Latitude.HasValue);
        RuleFor(x => x.Request.Longitude).InclusiveBetween(-180m, 180m).When(x => x.Request.Longitude.HasValue);
        RuleFor(x => x.Request.TimeZone).NotEmpty().MaximumLength(64);
    }
}

public sealed class UpdateConstructionSiteCommandHandler(
    IConstructionSiteRepository siteRepo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<UpdateConstructionSiteCommand, Result<ConstructionSiteDto>>
{
    public async Task<Result<ConstructionSiteDto>> Handle(
        UpdateConstructionSiteCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidSiteId", "Invalid site ID.");

        var site = await siteRepo.GetByIdAsync(id.Value, ct);
        if (site is null || site.TenantId != currentUser.TenantId)
            return Error.NotFound("SiteNotFound", "Construction site not found.");

        var req = command.Request;
        if (req.Latitude.HasValue != req.Longitude.HasValue)
            return Error.Validation("IncompleteCoordinates", "Provide both latitude and longitude.");

        Guid? supervisorId = null;
        StaffMember? supervisor = null;
        if (!string.IsNullOrWhiteSpace(req.SiteSupervisorStaffId))
        {
            supervisorId = enc.TryDecrypt(req.SiteSupervisorStaffId);
            if (!supervisorId.HasValue)
                return Error.Validation("InvalidSupervisorId", "Invalid site supervisor ID.");
            supervisor = await staffRepo.GetByIdAsync(supervisorId.Value, ct);
            if (supervisor is null || supervisor.TenantId != currentUser.TenantId)
                return Error.Validation("SupervisorNotFound", "Site supervisor not found.");
        }

        site.Name = req.Name.Trim();
        site.NameAr = req.NameAr?.Trim();
        site.Address = req.Address?.Trim();
        site.City = req.City?.Trim();
        site.SiteSupervisorStaffId = supervisorId;
        site.SiteSupervisor = supervisor;
        site.Latitude = req.Latitude;
        site.Longitude = req.Longitude;
        site.GeofenceRadiusMeters = req.GeofenceRadiusMeters;
        site.RequireGeofenceCheck = req.RequireGeofenceCheck;
        site.TimeZone = req.TimeZone.Trim();

        await siteRepo.UpdateAsync(site, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(site, enc);
    }
}

// ── CHANGE SITE STATUS ───────────────────────────────────────────────
public sealed record ChangeConstructionSiteStatusCommand(
    string Id,
    ChangeConstructionSiteStatusRequest Request
) : ICommand<ConstructionSiteDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ChangeConstructionSiteStatusCommandHandler(
    IConstructionSiteRepository siteRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ChangeConstructionSiteStatusCommand, Result<ConstructionSiteDto>>
{
    public async Task<Result<ConstructionSiteDto>> Handle(
        ChangeConstructionSiteStatusCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidSiteId", "Invalid site ID.");

        var site = await siteRepo.GetByIdAsync(id.Value, ct);
        if (site is null || site.TenantId != currentUser.TenantId)
            return Error.NotFound("SiteNotFound", "Construction site not found.");

        site.Status = command.Request.Status;
        await siteRepo.UpdateAsync(site, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(site, enc);
    }
}

// ── DELETE SITE ──────────────────────────────────────────────────────
public sealed record DeleteConstructionSiteCommand(string Id)
    : ICommand<bool>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class DeleteConstructionSiteCommandHandler(
    IConstructionSiteRepository siteRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<DeleteConstructionSiteCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        DeleteConstructionSiteCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidSiteId", "Invalid site ID.");

        var site = await siteRepo.GetByIdAsync(id.Value, ct);
        if (site is null || site.TenantId != currentUser.TenantId)
            return Error.NotFound("SiteNotFound", "Construction site not found.");

        if (await siteRepo.HasBlockingReferencesAsync(site.Id, ct))
            return Error.Conflict(
                "SiteHasReferences",
                "Cannot delete construction site with linked assignments, attendance, or daily wages."
            );

        await siteRepo.DeleteAsync(site, ct);
        await uow.SaveChangesAsync(ct);
        return true;
    }
}

// ── ASSIGN STAFF TO PROJECT ──────────────────────────────────────────
public sealed record AssignStaffToProjectCommand(CreateProjectStaffAssignmentRequest Request)
    : ICommand<ProjectStaffAssignmentDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class AssignStaffToProjectCommandValidator
    : AbstractValidator<AssignStaffToProjectCommand>
{
    public AssignStaffToProjectCommandValidator()
    {
        RuleFor(x => x.Request.ProjectId).NotEmpty();
        RuleFor(x => x.Request.StaffMemberId).NotEmpty();
        RuleFor(x => x.Request.AllocationPercentage).InclusiveBetween(0.01m, 100m);
        RuleFor(x => x.Request.RoleOnProject).MaximumLength(150);
        RuleFor(x => x.Request.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.Request.EffectiveFrom)
            .When(x => x.Request.EffectiveTo.HasValue);
    }
}

public sealed class AssignStaffToProjectCommandHandler(
    IProjectStaffAssignmentRepository assignRepo,
    IHrmsProjectRepository projectRepo,
    IConstructionSiteRepository siteRepo,
    IStaffMemberRepository staffRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<AssignStaffToProjectCommand, Result<ProjectStaffAssignmentDto>>
{
    public async Task<Result<ProjectStaffAssignmentDto>> Handle(
        AssignStaffToProjectCommand command,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty)
            return Error.Forbidden("TenantRequired", "Tenant context is required.");
        var tenantId = currentUser.TenantId.Value;
        var req = command.Request;

        var projectId = enc.TryDecrypt(req.ProjectId);
        var staffId = enc.TryDecrypt(req.StaffMemberId);
        if (!projectId.HasValue || !staffId.HasValue)
            return Error.Validation("InvalidReferenceId", "Invalid project or employee ID.");

        var project = await projectRepo.GetByIdAsync(projectId.Value, ct);
        if (project is null || project.TenantId != tenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");
        if (project.Status == HrmsProjectStatus.Archived)
            return Error.Conflict("ProjectArchived", "Cannot assign staff to an archived project.");

        var staff = await staffRepo.GetByIdAsync(staffId.Value, ct);
        if (staff is null || staff.TenantId != tenantId)
            return Error.NotFound("StaffNotFound", "Employee not found.");

        ConstructionSite? site = null;
        if (!string.IsNullOrWhiteSpace(req.ConstructionSiteId))
        {
            var siteId = enc.TryDecrypt(req.ConstructionSiteId);
            if (!siteId.HasValue) return Error.Validation("InvalidSiteId", "Invalid site ID.");
            site = await siteRepo.GetByIdAsync(siteId.Value, ct);
            if (site is null || site.TenantId != tenantId || site.ProjectId != project.Id)
                return Error.Validation("SiteProjectMismatch", "Construction site does not belong to the selected project.");
        }

        var effFrom = req.EffectiveFrom == default ? DateOnly.FromDateTime(DateTime.UtcNow) : req.EffectiveFrom;
        var overlapping = await assignRepo.GetOverlappingForStaffAsync(
            staff.Id,
            effFrom,
            req.EffectiveTo,
            null,
            ct
        );
        var totalPct = overlapping.Sum(a => a.AllocationPercentage) + req.AllocationPercentage;
        if (totalPct > 100.001m)
            return Error.Validation(
                "AllocationExceeds100",
                $"Overlapping active project allocations for this employee would total {totalPct:0.##}% (max 100%)."
            );

        var assignment = new ProjectStaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProjectId = project.Id,
            Project = project,
            ConstructionSiteId = site?.Id,
            ConstructionSite = site,
            StaffMemberId = staff.Id,
            StaffMember = staff,
            RoleOnProject = req.RoleOnProject?.Trim(),
            AllocationPercentage = req.AllocationPercentage,
            EffectiveFrom = effFrom,
            EffectiveTo = req.EffectiveTo,
            IsPrimary = req.IsPrimary || overlapping.Count == 0,
            IsActive = true,
            Notes = req.Notes?.Trim(),
        };

        await assignRepo.AddAsync(assignment, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(assignment, enc);
    }
}

// ── END PROJECT ASSIGNMENT ───────────────────────────────────────────
public sealed record EndProjectStaffAssignmentCommand(
    string Id,
    EndProjectStaffAssignmentRequest Request
) : ICommand<ProjectStaffAssignmentDto>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class EndProjectStaffAssignmentCommandHandler(
    IProjectStaffAssignmentRepository assignRepo,
    IHrmsUnitOfWork uow,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<EndProjectStaffAssignmentCommand, Result<ProjectStaffAssignmentDto>>
{
    public async Task<Result<ProjectStaffAssignmentDto>> Handle(
        EndProjectStaffAssignmentCommand command,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(command.Id);
        if (!id.HasValue) return Error.Validation("InvalidAssignmentId", "Invalid assignment ID.");

        var a = await assignRepo.GetByIdAsync(id.Value, ct);
        if (a is null || a.TenantId != currentUser.TenantId)
            return Error.NotFound("AssignmentNotFound", "Project assignment not found.");

        if (command.Request.EffectiveTo < a.EffectiveFrom)
            return Error.Validation("InvalidEndDate", "End date cannot be before assignment start date.");

        a.EffectiveTo = command.Request.EffectiveTo;
        a.IsActive = false;
        if (!string.IsNullOrWhiteSpace(command.Request.Notes))
            a.Notes = command.Request.Notes.Trim();

        await assignRepo.UpdateAsync(a, ct);
        await uow.SaveChangesAsync(ct);
        return ProjectDtoMapper.ToDto(a, enc);
    }
}
