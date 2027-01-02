using Hrms.Domain.Entities;

namespace Hrms.Application.Commands;

public sealed partial class UpdateStaffMemberCommandHandler
{
    private async Task ApplyProfileFieldsAsync(
        UpdateStaffMemberCommand request,
        StaffMember entity,
        Guid? identityUserId,
        Guid? jobDefGuid,
        CancellationToken ct
    )
    {
        var hasFullName = !string.IsNullOrWhiteSpace(request.FullName);
        var hasFirstName = !string.IsNullOrWhiteSpace(request.FirstName);
        var hasLastName = !string.IsNullOrWhiteSpace(request.LastName);

        var fullName = hasFullName
            ? request.FullName!.Trim()
            : (
                hasFirstName || hasLastName
                    ? $"{request.FirstName} {request.LastName}".Trim()
                    : entity.FullName
            );

        string firstName;
        string lastName;
        if (hasFirstName || hasLastName)
        {
            firstName = hasFirstName ? request.FirstName!.Trim() : entity.FirstName;
            lastName = hasLastName ? request.LastName!.Trim() : entity.LastName;
        }
        else if (hasFullName)
        {
            firstName = request.FullName!.Trim();
            lastName = string.Empty;
        }
        else
        {
            // Partial update omitting all name fields: preserve existing split untouched
            firstName = entity.FirstName;
            lastName = entity.LastName;
        }
        if (firstName.Length > 200)
            firstName = firstName.Substring(0, 200);
        if (lastName.Length > 200)
            lastName = lastName.Substring(0, 200);

        var jobTitle = request.JobTitle;
        if (
            string.IsNullOrWhiteSpace(jobTitle)
            && jobDefGuid.HasValue
            && jobDefGuid != entity.JobDefinitionId
        )
        {
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(jobDefGuid.Value, ct);
            if (jobDef != null && !string.IsNullOrWhiteSpace(jobDef.Title))
            {
                jobTitle = jobDef.Title;
            }
        }

        entity.IdentityUserId = identityUserId;
        entity.FullName = fullName;
        entity.FirstName = firstName;
        entity.LastName = lastName;

        if (ShouldClear(request, nameof(UpdateStaffMemberCommand.Email)) || request.Email == "")
        {
            entity.Email = null;
        }
        else if (
            IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.Email))
            || request.Email is not null
        )
        {
            entity.Email = request.Email?.Trim();
        }

        if (
            ShouldClear(request, nameof(UpdateStaffMemberCommand.Phone))
            || request.Phone == ""
            || (
                request.Phone is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.Phone))
            )
        )
        {
            entity.Phone = null;
        }
        else if (request.Phone is not null)
        {
            entity.Phone =
                Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                    request.Phone
                );
        }

        if (
            ShouldClear(request, nameof(UpdateStaffMemberCommand.JobTitle))
            || request.JobTitle == ""
            || (
                request.JobTitle is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(request, nameof(UpdateStaffMemberCommand.JobTitle))
            )
        )
        {
            entity.JobTitle = null;
        }
        else if (!string.IsNullOrWhiteSpace(jobTitle))
        {
            entity.JobTitle = jobTitle.Trim();
        }

        if (request.HireDate.HasValue)
        {
            entity.HireDate = DateTime.SpecifyKind(request.HireDate.Value.Date, DateTimeKind.Utc);
        }
    }

    private static void ApplyActiveStatus(UpdateStaffMemberCommand request, StaffMember entity)
    {
        if (request.IsActive.HasValue)
        {
            entity.IsActive = request.IsActive.Value;
            return;
        }

        if (string.IsNullOrWhiteSpace(request.Status))
            return;

        if (string.Equals(request.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            entity.IsActive = true;
        }
        else if (
            string.Equals(request.Status, "Inactive", StringComparison.OrdinalIgnoreCase)
            || string.Equals(request.Status, "Ended", StringComparison.OrdinalIgnoreCase)
            || string.Equals(request.Status, "Terminated", StringComparison.OrdinalIgnoreCase)
        )
        {
            entity.IsActive = false;
        }
    }

    private async Task RecordLifecycleChangeAsync(
        StaffMember entity,
        Guid? tenantId,
        Guid? prevBranch,
        Guid? homeBranchGuid,
        Guid? prevPrimaryDept,
        Guid? primaryDeptGuid,
        string? newBranchName,
        string? newPrimaryDeptName,
        CancellationToken ct
    )
    {
        var prevBranchName = "Unassigned";
        if (prevBranch.HasValue && tenantId.HasValue)
        {
            var prevBranchRes = await _branchReader.GetByIdAsync(
                tenantId.Value,
                prevBranch.Value,
                ct
            );
            if (prevBranchRes.IsSuccess && !string.IsNullOrWhiteSpace(prevBranchRes.Value.Name))
            {
                prevBranchName = prevBranchRes.Value.Name;
            }
        }

        var prevDeptName = "Unassigned";
        if (prevPrimaryDept.HasValue && tenantId.HasValue)
        {
            var prevDeptRes = await _departmentReader.GetByIdAsync(
                tenantId.Value,
                prevPrimaryDept.Value,
                ct
            );
            if (prevDeptRes.IsSuccess)
            {
                var resolved = !string.IsNullOrWhiteSpace(prevDeptRes.Value.NameEn)
                    ? prevDeptRes.Value.NameEn
                    : prevDeptRes.Value.Name;
                if (!string.IsNullOrWhiteSpace(resolved))
                {
                    prevDeptName = resolved;
                }
            }
        }

        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = homeBranchGuid != prevBranch ? "Transfer" : "DepartmentChange",
            EffectiveDate = DateTime.UtcNow.Date,
            Reason =
                homeBranchGuid != prevBranch
                    ? "Profile branch & department update"
                    : "Profile department assignment update",
            PreviousHomeBranchId = prevBranch,
            NewHomeBranchId = homeBranchGuid,
            PreviousPrimaryDepartmentId = prevPrimaryDept,
            NewPrimaryDepartmentId = primaryDeptGuid,
            PreviousSummary = $"Branch: {prevBranchName}, Dept: {prevDeptName}",
            NewSummary =
                $"Branch: {newBranchName ?? "Unassigned"}, Dept: {newPrimaryDeptName ?? "Unassigned"}",
        };

        await _lifecycleRepository!.AddAsync(change, ct);
    }
}
