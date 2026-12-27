using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Activities;
using CRM.Application.DTOs.Activities;
using CRM.Application.Queries.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Unit tests for SCRIPE-739 (CRM Activities, Notes, Call/Meeting Logs, and WorkManagement Follow-ups):
/// Tests creation, queries, parent scoping, PII masking, and cross-module task scheduling.
/// </summary>
public class CrmActivitiesTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICrmFollowUpTaskService _followUpTaskService;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    private readonly ICrmSalesActivityRepository _activityRepository;
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmAccountContactRefRepository _accountRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;

    public CrmActivitiesTests()
    {
        _currentUser = Substitute.For<ICurrentUser>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_userId);
        _currentUser.Username.Returns("test.manager@scripe-dev.local");
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.HasPermission("crm.activities.read").Returns(true);
        _currentUser.HasPermission("crm.activities.create").Returns(true);
        _currentUser.HasPermission("crm.activities.followup").Returns(true);

        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var str = callInfo.Arg<string>();
                return Guid.TryParse(str, out var g) ? g : null;
            });
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(callInfo => callInfo.Arg<Guid>().ToString());

        _unitOfWork = Substitute.For<ICRMUnitOfWork>();
        _visibilityPolicy = Substitute.For<ICrmRecordVisibilityPolicy>();
        _followUpTaskService = Substitute.For<ICrmFollowUpTaskService>();
        _restrictedFieldsResolver = Substitute.For<IRestrictedFieldsResolver>();
        _restrictedFieldsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>());

        _activityRepository = Substitute.For<ICrmSalesActivityRepository>();
        _leadRepository = Substitute.For<ICrmLeadRepository>();
        _accountRepository = Substitute.For<ICrmAccountContactRefRepository>();
        _opportunityRepository = Substitute.For<ICrmOpportunityRepository>();
    }

    [Fact]
    public async Task CreateActivity_OnAccount_ShouldSucceed()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        var handler = new CreateSalesActivityCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateSalesActivityCommand(
            ActivityKind: "MeetingLog",
            Summary: "Q4 Sponsorship Alignment Meeting",
            BodyText: "Met with Managing Director to finalize sponsorship package.",
            AccountId: accountId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Summary.Should().Be("Q4 Sponsorship Alignment Meeting");
        result.Value.ActivityKind.Should().Be(SalesActivityKind.MeetingLog);
        await _activityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.AccountId == accountId
                    && a.ActivityKind == SalesActivityKind.MeetingLog
                    && a.TenantId == _tenantId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateActivity_WithoutParent_ShouldFailWithValidationError()
    {
        // Arrange
        var handler = new CreateSalesActivityCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateSalesActivityCommand(
            ActivityKind: "Note",
            Summary: "Floating Note without parent"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACTIVITY_PARENT_REQUIRED");
    }

    [Fact]
    public async Task GetActivities_WithoutParentFilter_ShouldFailWithValidationError()
    {
        // Arrange
        var handler = new GetSalesActivitiesQueryHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetSalesActivitiesQuery();

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACTIVITIES_PARENT_REQUIRED");
    }

    [Fact]
    public async Task GetActivities_WhenIncludeAllVisibleTrue_WithoutParent_ShouldReturnPagedActivities()
    {
        // Arrange
        var activities = new List<CrmSalesActivity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Workspace-wide call summary",
                BodyText = "Discussed seasonal sponsorship packages across accounts",
                ActorUserId = _userId,
                ActorDisplaySnapshot = "Commercial Director",
                OccurredAtUtc = DateTime.UtcNow.AddHours(-1),
            },
        };

        _activityRepository
            .GetPagedActivitiesAsync(1, 20, null, null, null, null, Arg.Any<CancellationToken>())
            .Returns((activities, 1));

        var handler = new GetSalesActivitiesQueryHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetSalesActivitiesQuery(IncludeAllVisible: true);

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(1);
        result.Value.Items[0].Summary.Should().Be("Workspace-wide call summary");
        result
            .Value.Items[0]
            .BodyText.Should()
            .Be("Discussed seasonal sponsorship packages across accounts");
    }

    [Fact]
    public async Task GetActivities_ForValidAccount_ShouldReturnPagedActivities()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        var activities = new List<CrmSalesActivity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                AccountId = accountId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Contract discussions started",
                BodyText = "Initial scope shared with legal team",
                ActorUserId = _userId,
                ActorDisplaySnapshot = "Test Manager",
                OccurredAtUtc = DateTime.UtcNow.AddDays(-2),
            },
        };

        _activityRepository
            .GetPagedActivitiesAsync(
                1,
                20,
                null,
                accountId,
                null,
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns((activities, 1));

        var handler = new GetSalesActivitiesQueryHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _currentUser,
            _idEncryption,
            _restrictedFieldsResolver
        );

        var query = new GetSalesActivitiesQuery(AccountId: accountId.ToString());

        // Act
        var result = await handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().HaveCount(1);
        result.Value.Items[0].Summary.Should().Be("Contract discussions started");
    }

    [Fact]
    public async Task CreateFollowUp_ForExistingActivity_ShouldCallTaskServiceAndLinkActivity()
    {
        // Arrange
        var activityId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var workItemId = Guid.NewGuid();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Cairo Beverage Co. Official Hydration Partner",
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        var activity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = _tenantId,
            OpportunityId = oppId,
            ActivityKind = SalesActivityKind.MeetingLog,
            Summary = "Contract signing meeting",
            ActorUserId = _userId,
            ActorDisplaySnapshot = "Test Manager",
            OccurredAtUtc = DateTime.UtcNow.AddDays(-1),
            IsActive = true,
        };

        _activityRepository
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(activity);
        _opportunityRepository.GetByIdAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        _visibilityPolicy
            .IsVisible(
                opp,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _followUpTaskService
            .CreateFollowUpWorkItemAsync(
                "crm.opportunity",
                oppId,
                "Send updated proposal document",
                Arg.Any<string?>(),
                _userId,
                Arg.Any<DateTime?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result<Guid>.Success(workItemId));

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Send updated proposal document",
            Description: "Include updated pricing schedules per meeting notes.",
            AssigneeUserId: _userId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.WorkItemRefId.Should().Be(workItemId.ToString());
        result.Value.WorkItemStatus.Should().Be("Todo");
        result.Value.FollowUpActivity.ActivityKind.Should().Be(SalesActivityKind.FollowUpLinked);
        await _activityRepository
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    a.OpportunityId == oppId
                    && a.ActivityKind == SalesActivityKind.FollowUpLinked
                    && a.WorkItemRefId == workItemId
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFollowUp_OnRetryWithSameTitle_ShouldReturnExistingWorkItemIdempotentlyWithoutDuplicating()
    {
        // Arrange
        var activityId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var existingWorkItemId = Guid.NewGuid();
        var existingFollowUpActivityId = Guid.NewGuid();

        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        var sourceActivity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = _tenantId,
            AccountId = accountId,
            ActivityKind = SalesActivityKind.CallLog,
            Summary = "Sponsorship renewal call",
            ActorUserId = _userId,
            ActorDisplaySnapshot = "Test Manager",
            OccurredAtUtc = DateTime.UtcNow.AddHours(-2),
            IsActive = true,
        };

        var existingFollowUpActivity = new CrmSalesActivity
        {
            Id = existingFollowUpActivityId,
            TenantId = _tenantId,
            AccountId = accountId,
            ActivityKind = SalesActivityKind.FollowUpLinked,
            Summary = "Follow-up scheduled: Send revised sponsorship schedule",
            BodyText = "Attach updated rate card",
            WorkItemRefId = existingWorkItemId,
            ActorUserId = _userId,
            ActorDisplaySnapshot = "Test Manager",
            OccurredAtUtc = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        _activityRepository
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(sourceActivity);
        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);
        _activityRepository
            .GetActivitiesByParentAsync(null, accountId, null, Arg.Any<CancellationToken>())
            .Returns(new List<CrmSalesActivity> { existingFollowUpActivity, sourceActivity });
        _followUpTaskService
            .GetWorkItemStatusesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success<IReadOnlyDictionary<Guid, string>>(
                    new Dictionary<Guid, string> { [existingWorkItemId] = "Todo" }
                )
            );

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Send revised sponsorship schedule",
            Description: "Attach updated rate card",
            AssigneeUserId: _userId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.WorkItemRefId.Should().Be(existingWorkItemId.ToString());
        result.Value.WorkItemStatus.Should().Be("Todo");
        result.Value.FollowUpActivity.ActivityId.Should().Be(existingFollowUpActivityId.ToString());
        await _followUpTaskService
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                default,
                default!,
                default!,
                default
            );
        await _activityRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task CreateFollowUp_WhenParentRecordNotVisible_ShouldReturnForbiddenAccessDenied()
    {
        // Arrange
        var activityId = Guid.NewGuid();
        var accountId = Guid.NewGuid();

        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = Guid.NewGuid(),
            IsDeleted = false,
        };

        var sourceActivity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = _tenantId,
            AccountId = accountId,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Restricted account note",
            ActorUserId = Guid.NewGuid(),
            ActorDisplaySnapshot = "Other Rep",
            OccurredAtUtc = DateTime.UtcNow.AddHours(-3),
            IsActive = true,
        };

        _activityRepository
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(sourceActivity);
        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(false);

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Attempt unauthorized follow-up",
            Description: null,
            AssigneeUserId: _userId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCESS_DENIED");
        await _followUpTaskService
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                default,
                default!,
                default!,
                default
            );
    }

    [Fact]
    public async Task CreateFollowUp_WhenCrossTenantActivityRequested_ShouldReturnNotFound()
    {
        // Arrange
        var activityId = Guid.NewGuid();
        var otherTenantActivity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = Guid.NewGuid(), // Different tenant
            AccountId = Guid.NewGuid(),
            ActivityKind = SalesActivityKind.Note,
            Summary = "Cross-tenant activity",
            ActorUserId = Guid.NewGuid(),
            ActorDisplaySnapshot = "Other Tenant User",
            OccurredAtUtc = DateTime.UtcNow,
            IsActive = true,
        };

        _activityRepository
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(otherTenantActivity);

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Cross-tenant follow-up attempt",
            Description: null,
            AssigneeUserId: _userId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_RECORD_NOT_FOUND");
        await _followUpTaskService
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                default,
                default!,
                default!,
                default
            );
    }

    [Fact]
    public async Task CreateFollowUp_WhenOpportunityParentNotVisibleDespiteVisibleAccount_ShouldReturnForbiddenAccessDenied()
    {
        // Arrange
        var activityId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var oppId = Guid.NewGuid();

        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        var restrictedOpp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Restricted Strategic Opportunity",
            OwnerUserId = Guid.NewGuid(),
            IsDeleted = false,
        };

        var sourceActivity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = _tenantId,
            AccountId = accountId,
            OpportunityId = oppId,
            ActivityKind = SalesActivityKind.MeetingLog,
            Summary = "Joint account and opportunity review",
            ActorUserId = _userId,
            ActorDisplaySnapshot = "Test Manager",
            OccurredAtUtc = DateTime.UtcNow.AddHours(-1),
            IsActive = true,
        };

        _activityRepository
            .GetByIdAsync(activityId, Arg.Any<CancellationToken>())
            .Returns(sourceActivity);
        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _opportunityRepository
            .GetByIdAsync(oppId, Arg.Any<CancellationToken>())
            .Returns(restrictedOpp);

        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);
        _visibilityPolicy
            .IsVisible(
                restrictedOpp,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(false);

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Follow up on restricted opportunity",
            Description: null,
            AssigneeUserId: _userId.ToString()
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_ACCESS_DENIED");
        await _followUpTaskService
            .DidNotReceiveWithAnyArgs()
            .CreateFollowUpWorkItemAsync(
                default!,
                default,
                default!,
                default,
                default,
                default,
                default!,
                default!,
                default
            );
    }

    [Fact]
    public async Task CreateActivity_WithIdempotencyReplay_ReturnsCachedDtoWithIsReplayTrue()
    {
        var accountId = Guid.NewGuid();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        CrmIdempotencyReceipt? storedReceipt = null;
        CrmSalesActivity? storedActivity = null;

        _activityRepository
            .When(r => r.AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>()))
            .Do(ci => storedActivity = ci.Arg<CrmSalesActivity>());
        _activityRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => storedActivity);

        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => storedReceipt = ci.Arg<CrmIdempotencyReceipt>());
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.activities.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => storedReceipt);

        var handler = new CreateSalesActivityCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            idempotencyStore
        );

        var command = new CreateSalesActivityCommand(
            ActivityKind: "MeetingLog",
            Summary: "Q4 Sponsorship Alignment Meeting",
            BodyText: "Notes",
            AccountId: accountId.ToString(),
            IdempotencyKey: "idem-activity-create-001"
        );

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.IsReplay.Should().BeFalse();

        var second = await handler.Handle(command, CancellationToken.None);
        second.IsSuccess.Should().BeTrue();
        second.Value.IsReplay.Should().BeTrue();
        second.Value.ActivityId.Should().Be(first.Value.ActivityId);

        var mismatched = command with { Summary = "Different Summary" };
        var mismatchResult = await handler.Handle(mismatched, CancellationToken.None);
        mismatchResult.IsSuccess.Should().BeFalse();
        mismatchResult.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH");
    }

    [Fact]
    public async Task CreateActivity_WhenIdempotencyReplayButParentVisibilityRevoked_ReturnsForbiddenWithoutUpdatingReplayCount()
    {
        var accountId = Guid.NewGuid();
        var account = new CrmAccountContactRef
        {
            Id = accountId,
            TenantId = _tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        _accountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(account);
        var visible = true;
        _visibilityPolicy
            .IsVisible(
                account,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(_ => visible);

        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        CrmIdempotencyReceipt? storedReceipt = null;
        CrmSalesActivity? storedActivity = null;

        _activityRepository
            .When(r => r.AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>()))
            .Do(ci => storedActivity = ci.Arg<CrmSalesActivity>());
        _activityRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => storedActivity);

        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => storedReceipt = ci.Arg<CrmIdempotencyReceipt>());
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.activities.create",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => storedReceipt);

        var handler = new CreateSalesActivityCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            idempotencyStore
        );

        var command = new CreateSalesActivityCommand(
            ActivityKind: "MeetingLog",
            Summary: "Private Account Meeting",
            BodyText: "Notes",
            AccountId: accountId.ToString(),
            IdempotencyKey: "idem-activity-d4-001"
        );

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();

        // Revoke D4 visibility for replay caller
        visible = false;
        var replay = await handler.Handle(command, CancellationToken.None);
        replay.IsSuccess.Should().BeFalse();
        replay.Error.Code.Should().Be("CRM_ACCESS_DENIED");
        await idempotencyStore
            .DidNotReceive()
            .UpdateReplayAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateFollowUp_WithIdempotencyStore_ReplaysCachedResponseAndRejectsPayloadMismatch()
    {
        var activityId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var workItemId = Guid.NewGuid();

        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = _tenantId,
            Title = "Kit Deal",
            PipelineId = Guid.NewGuid(),
            StageId = Guid.NewGuid(),
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            Status = OpportunityStatus.Open,
            OwnerUserId = _userId,
            IsDeleted = false,
        };

        var sourceActivity = new CrmSalesActivity
        {
            Id = activityId,
            TenantId = _tenantId,
            OpportunityId = oppId,
            ActivityKind = SalesActivityKind.MeetingLog,
            Summary = "Contract signing meeting",
            ActorUserId = _userId,
            ActorDisplaySnapshot = "Test Manager",
            OccurredAtUtc = DateTime.UtcNow.AddDays(-1),
            IsActive = true,
        };

        CrmSalesActivity? createdFollowUp = null;
        _activityRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var id = ci.Arg<Guid>();
                if (id == activityId)
                    return sourceActivity;
                if (createdFollowUp is not null && id == createdFollowUp.Id)
                    return createdFollowUp;
                return null;
            });
        _activityRepository
            .When(r => r.AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>()))
            .Do(ci => createdFollowUp = ci.Arg<CrmSalesActivity>());

        _opportunityRepository.GetByIdAsync(oppId, Arg.Any<CancellationToken>()).Returns(opp);
        _visibilityPolicy
            .IsVisible(
                opp,
                _tenantId,
                _userId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CrmActiveGrants>()
            )
            .Returns(true);

        _followUpTaskService
            .CreateFollowUpWorkItemAsync(
                "crm.opportunity",
                oppId,
                "Send updated proposal document",
                Arg.Any<string?>(),
                _userId,
                Arg.Any<DateTime?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result<Guid>.Success(workItemId));

        var idempotencyStore = Substitute.For<ICrmIdempotencyStore>();
        CrmIdempotencyReceipt? storedReceipt = null;
        idempotencyStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci => storedReceipt = ci.Arg<CrmIdempotencyReceipt>());
        idempotencyStore
            .GetReceiptAsync(
                _tenantId,
                "crm.activities.create_follow_up",
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => storedReceipt);

        var handler = new CreateActivityFollowUpCommandHandler(
            _activityRepository,
            _leadRepository,
            _accountRepository,
            _opportunityRepository,
            _visibilityPolicy,
            _followUpTaskService,
            _unitOfWork,
            _currentUser,
            _idEncryption,
            idempotencyStore
        );

        var command = new CreateActivityFollowUpCommand(
            ActivityId: activityId.ToString(),
            Title: "Send updated proposal document",
            Description: "Include updated pricing schedules",
            AssigneeUserId: _userId.ToString(),
            IdempotencyKey: "idem-followup-001"
        );

        var first = await handler.Handle(command, CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        first.Value.IsReplay.Should().BeFalse();

        var second = await handler.Handle(command, CancellationToken.None);
        second.IsSuccess.Should().BeTrue();
        second.Value.IsReplay.Should().BeTrue();
        second.Value.WorkItemRefId.Should().Be(first.Value.WorkItemRefId);
        await idempotencyStore
            .Received(1)
            .UpdateReplayAsync(
                storedReceipt!.Id,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );

        var mismatched = command with { Title = "Different follow-up title" };
        var mismatchResult = await handler.Handle(mismatched, CancellationToken.None);
        mismatchResult.IsSuccess.Should().BeFalse();
        mismatchResult.Error.Code.Should().Be("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH");
    }
}
