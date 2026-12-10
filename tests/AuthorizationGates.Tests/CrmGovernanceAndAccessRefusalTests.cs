using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Grants;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Pipelines;
using CRM.Application.Queries.Grants;
using CRM.Application.Queries.Opportunities;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage for CRM manager visibility grants, unassigned lead claiming,
/// stage approval decisions/reads, and restricted pipeline ACL governance handlers.
/// </summary>
public sealed class CrmGovernanceAndAccessRefusalTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid RecordId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PipelineId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private const string IdempotencyToken = "idem-crm-refusal-0001";

    private readonly FakeIdEncryptionService _enc = new();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();

    private static FakeCurrentUser UnprivilegedCaller() =>
        FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantId);

    private ICrmPipelineRepository PipelineRepoReturningTenantPipeline()
    {
        var pipeline = new CrmPipeline
        {
            Id = PipelineId,
            TenantId = TenantId,
            Key = "enterprise.restricted",
            NameEn = "Enterprise Pipeline",
            EntityType = "deal",
            AccessMode = CrmPipelineAccessMode.Restricted,
        };
        var repo = Substitute.For<ICrmPipelineRepository>();
        repo.GetByIdWithStagesTrackingAsync(PipelineId, Arg.Any<CancellationToken>())
            .Returns(pipeline);
        repo.GetByIdWithStagesAsync(PipelineId, Arg.Any<CancellationToken>()).Returns(pipeline);
        return repo;
    }

    private static ICrmRecordVisibilityPolicy EmptyGrantsVisibilityPolicy()
    {
        var policy = Substitute.For<ICrmRecordVisibilityPolicy>();
        policy
            .ResolveActiveGrantsAsync(
                TenantId,
                CallerId,
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        return policy;
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateCrmManagerGrantCommandHandler),
        "caller lacking crm.grants.manage cannot create CRM manager visibility grants"
    )]
    public async Task CreateCrmManagerGrant_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new CreateCrmManagerGrantCommandHandler(
            Substitute.For<ICrmRecordManagerGrantRepository>(),
            _unitOfWork,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new CreateCrmManagerGrantCommand(
                CallerId.ToString(),
                "UserDirect",
                IdempotencyKey: IdempotencyToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RevokeCrmManagerGrantCommandHandler),
        "caller lacking crm.grants.manage cannot revoke CRM manager visibility grants"
    )]
    public async Task RevokeCrmManagerGrant_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new RevokeCrmManagerGrantCommandHandler(
            Substitute.For<ICrmRecordManagerGrantRepository>(),
            _unitOfWork,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new RevokeCrmManagerGrantCommand(RecordId.ToString(), IdempotencyKey: IdempotencyToken),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetCrmManagerGrantsQueryHandler),
        "caller lacking crm.grants.manage cannot read tenant CRM manager visibility grants"
    )]
    public async Task GetCrmManagerGrants_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new GetCrmManagerGrantsQueryHandler(
            Substitute.For<ICrmRecordManagerGrantRepository>(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(new GetCrmManagerGrantsQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ClaimUnassignedLeadCommandHandler),
        "caller lacking crm.leads.triage_unassigned or crm.records.assign cannot claim unassigned leads"
    )]
    public async Task ClaimUnassignedLead_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new ClaimUnassignedLeadCommandHandler(
            Substitute.For<ICrmLeadRepository>(),
            _unitOfWork,
            Substitute.For<ICrmRecordVisibilityPolicy>(),
            UnprivilegedCaller(),
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new ClaimUnassignedLeadCommand(RecordId.ToString(), IdempotencyKey: IdempotencyToken),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RecordOpportunityApprovalCommandHandler),
        "caller lacking crm.approvals.decide cannot record opportunity stage approval decisions"
    )]
    public async Task RecordOpportunityApproval_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new RecordOpportunityApprovalCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmApprovalDecisionRepository>(),
            _unitOfWork,
            Substitute.For<ICrmRecordVisibilityPolicy>(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new RecordOpportunityApprovalCommand(
                RecordId.ToString(),
                "default.negotiation",
                "pipe_role:deal_desk",
                "Approved",
                IdempotencyKey: IdempotencyToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetOpportunityApprovalsQueryHandler),
        "caller lacking crm.opportunities.read and crm.approvals.decide cannot inspect opportunity approval decisions"
    )]
    public async Task GetOpportunityApprovals_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new GetOpportunityApprovalsQueryHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmApprovalDecisionRepository>(),
            Substitute.For<ICrmRecordVisibilityPolicy>(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new GetOpportunityApprovalsQuery(RecordId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpsertPipelineAccessCommandHandler),
        "caller lacking crm.pipelines.manage, restricted override, and Pipeline Manager ACL cannot upsert pipeline access"
    )]
    public async Task UpsertPipelineAccess_ShouldRefuse_WhenCallerCannotManagePipelineAcl()
    {
        var handler = new UpsertPipelineAccessCommandHandler(
            PipelineRepoReturningTenantPipeline(),
            Substitute.For<ICrmPipelineAccessRepository>(),
            _unitOfWork,
            EmptyGrantsVisibilityPolicy(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new UpsertPipelineAccessCommand(
                PipelineId.ToString(),
                "User",
                CallerId.ToString(),
                "Participant",
                IdempotencyKey: IdempotencyToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RevokePipelineAccessCommandHandler),
        "caller lacking crm.pipelines.manage, restricted override, and Pipeline Manager ACL cannot revoke pipeline access"
    )]
    public async Task RevokePipelineAccess_ShouldRefuse_WhenCallerCannotManagePipelineAcl()
    {
        var handler = new RevokePipelineAccessCommandHandler(
            PipelineRepoReturningTenantPipeline(),
            Substitute.For<ICrmPipelineAccessRepository>(),
            _unitOfWork,
            EmptyGrantsVisibilityPolicy(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new RevokePipelineAccessCommand(
                PipelineId.ToString(),
                RecordId.ToString(),
                IdempotencyKey: IdempotencyToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPipelineAccessQueryHandler),
        "caller lacking crm.pipelines.manage, restricted override, and Pipeline Manager ACL cannot read pipeline ACL entries"
    )]
    public async Task GetPipelineAccess_ShouldRefuse_WhenCallerCannotManagePipelineAcl()
    {
        var handler = new GetPipelineAccessQueryHandler(
            PipelineRepoReturningTenantPipeline(),
            Substitute.For<ICrmPipelineAccessRepository>(),
            EmptyGrantsVisibilityPolicy(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new GetPipelineAccessQuery(PipelineId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdatePipelineCommandHandler),
        "caller lacking crm.pipelines.manage and SystemProtectedAdmin cannot create or update CRM pipelines"
    )]
    public async Task UpdatePipeline_ShouldRefuse_WhenCallerLacksPipelinesManage()
    {
        var handler = new UpdatePipelineCommandHandler(
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new UpdatePipelineCommand(
                PipelineId.ToString(),
                "Enterprise Sales",
                null,
                [],
                IdempotencyKey: IdempotencyToken
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPipelineTemplatesQueryHandler),
        "caller lacking crm.pipelines.read and SystemProtectedAdmin cannot list pipeline workflow templates"
    )]
    public async Task GetPipelineTemplates_ShouldRefuse_WhenCallerLacksPipelinesRead()
    {
        var handler = new GetPipelineTemplatesQueryHandler(
            Substitute.For<ICrmPipelineTemplateProvider>(),
            UnprivilegedCaller()
        );

        var result = await handler.Handle(new GetPipelineTemplatesQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
