using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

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
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public SeedDefaultLeaveTypesCommandHandler(
        ILeaveTypeRepository repository,
        IHrmsUnitOfWork uow,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _uow = uow;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<int>> Handle(
        SeedDefaultLeaveTypesCommand command,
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
                    TenantId = tenantId,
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
