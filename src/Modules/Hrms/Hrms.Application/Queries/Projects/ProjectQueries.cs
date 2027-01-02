using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Commands.Projects;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Projects;

public sealed record GetHrmsProjectsQuery(
    string? Search = null,
    HrmsProjectStatus? Status = null,
    string? BranchId = null,
    int Page = 1,
    int PageSize = 50
) : IQuery<Result<HrmsProjectListResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetHrmsProjectsQueryHandler(
    IHrmsProjectRepository repo,
    IIdEncryptionService enc
) : IRequestHandler<GetHrmsProjectsQuery, Result<HrmsProjectListResponse>>
{
    public async Task<Result<HrmsProjectListResponse>> Handle(
        GetHrmsProjectsQuery query,
        CancellationToken ct
    )
    {
        Guid? branchId = !string.IsNullOrWhiteSpace(query.BranchId)
            ? enc.TryDecrypt(query.BranchId)
            : null;
        var items = await repo.ListAsync(
            query.Search,
            query.Status,
            branchId,
            query.Page,
            query.PageSize,
            ct
        );
        var count = await repo.CountAsync(query.Search, query.Status, branchId, ct);
        return new HrmsProjectListResponse(
            items.Select(p => ProjectDtoMapper.ToDto(p, enc)).ToList(),
            count,
            query.Page,
            query.PageSize
        );
    }
}

public sealed record GetHrmsProjectByIdQuery(string Id)
    : IQuery<Result<HrmsProjectDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetHrmsProjectByIdQueryHandler(
    IHrmsProjectRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetHrmsProjectByIdQuery, Result<HrmsProjectDto>>
{
    public async Task<Result<HrmsProjectDto>> Handle(
        GetHrmsProjectByIdQuery query,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(query.Id);
        if (!id.HasValue) return Error.Validation("InvalidProjectId", "Invalid project ID.");
        var p = await repo.GetByIdAsync(id.Value, ct);
        if (p is null || p.TenantId != currentUser.TenantId)
            return Error.NotFound("ProjectNotFound", "Project not found.");
        return ProjectDtoMapper.ToDto(p, enc);
    }
}

public sealed record GetConstructionSitesQuery(
    string? ProjectId = null,
    ConstructionSiteStatus? Status = null,
    string? BranchId = null,
    string? Search = null
) : IQuery<Result<IReadOnlyList<ConstructionSiteDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetConstructionSitesQueryHandler(
    IConstructionSiteRepository repo,
    IIdEncryptionService enc
) : IRequestHandler<GetConstructionSitesQuery, Result<IReadOnlyList<ConstructionSiteDto>>>
{
    public async Task<Result<IReadOnlyList<ConstructionSiteDto>>> Handle(
        GetConstructionSitesQuery query,
        CancellationToken ct
    )
    {
        Guid? projectId = !string.IsNullOrWhiteSpace(query.ProjectId)
            ? enc.TryDecrypt(query.ProjectId)
            : null;
        Guid? branchId = !string.IsNullOrWhiteSpace(query.BranchId)
            ? enc.TryDecrypt(query.BranchId)
            : null;
        var sites = await repo.ListAsync(projectId, query.Status, branchId, query.Search, ct);
        return sites.Select(s => ProjectDtoMapper.ToDto(s, enc)).ToList();
    }
}

public sealed record GetProjectStaffAssignmentsQuery(
    string? ProjectId = null,
    string? ConstructionSiteId = null,
    string? StaffMemberId = null,
    bool? ActiveOnly = null
) : IQuery<Result<IReadOnlyList<ProjectStaffAssignmentDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetProjectStaffAssignmentsQueryHandler(
    IProjectStaffAssignmentRepository repo,
    IIdEncryptionService enc
) : IRequestHandler<GetProjectStaffAssignmentsQuery, Result<IReadOnlyList<ProjectStaffAssignmentDto>>>
{
    public async Task<Result<IReadOnlyList<ProjectStaffAssignmentDto>>> Handle(
        GetProjectStaffAssignmentsQuery query,
        CancellationToken ct
    )
    {
        Guid? projectId = !string.IsNullOrWhiteSpace(query.ProjectId)
            ? enc.TryDecrypt(query.ProjectId)
            : null;
        Guid? siteId = !string.IsNullOrWhiteSpace(query.ConstructionSiteId)
            ? enc.TryDecrypt(query.ConstructionSiteId)
            : null;
        Guid? staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId)
            ? enc.TryDecrypt(query.StaffMemberId)
            : null;
        var list = await repo.ListAsync(projectId, siteId, staffId, query.ActiveOnly, ct);
        return list.Select(a => ProjectDtoMapper.ToDto(a, enc)).ToList();
    }
}
