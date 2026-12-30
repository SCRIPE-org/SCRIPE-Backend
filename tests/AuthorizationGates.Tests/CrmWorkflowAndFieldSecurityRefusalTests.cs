using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Commands.Settings;
using CRM.Application.Queries.Opportunities;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage for CRM lead conversion, opportunity lifecycle,
/// deal buying-committee contact roles, pipeline reads, and tenant settings mutations.
/// </summary>
public sealed class CrmWorkflowAndFieldSecurityRefusalTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid RecordId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private const string Key = "1234567890abcdef";

    private readonly FakeIdEncryptionService _enc = new();
    private readonly ICRMUnitOfWork _unitOfWork = Substitute.For<ICRMUnitOfWork>();
    private readonly ICrmIdempotencyStore _idempotency = Substitute.For<ICrmIdempotencyStore>();
    private readonly ICrmRecordVisibilityPolicy _visibility =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly IRestrictedFieldsResolver _restrictedFields =
        Substitute.For<IRestrictedFieldsResolver>();

    private static FakeCurrentUser UnprivilegedCaller() =>
        FakeCurrentUser.Authenticated().WithId(CallerId).ForTenant(TenantId);

    [Fact]
    [AuthorizationRefusal(
        typeof(ConvertLeadToOpportunityCommandHandler),
        "caller without crm.opportunities.create cannot convert a lead into an opportunity"
    )]
    public async Task ConvertLeadToOpportunity_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new ConvertLeadToOpportunityCommandHandler(
            Substitute.For<ICrmLeadRepository>(),
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new ConvertLeadToOpportunityCommand(
                RecordId.ToString(),
                "Deal",
                10_000m,
                IdempotencyKey: Key
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(MoveLeadStageCommandHandler),
        "caller without crm.leads.update, crm.leads.qualify, or crm.leads.convert cannot move lead stages"
    )]
    public async Task MoveLeadStage_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new MoveLeadStageCommandHandler(
            Substitute.For<ICrmLeadRepository>(),
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            UnprivilegedCaller(),
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new MoveLeadStageCommand(RecordId.ToString(), "lead.qualified"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateOpportunityCommandHandler),
        "caller without crm.opportunities.create cannot create an opportunity"
    )]
    public async Task CreateOpportunity_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new CreateOpportunityCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new CreateOpportunityCommand("Deal", 10_000m, IdempotencyKey: Key),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(MoveOpportunityStageCommandHandler),
        "caller without crm.opportunities.stage cannot move opportunity pipeline stages"
    )]
    public async Task MoveOpportunityStage_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new MoveOpportunityStageCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new MoveOpportunityStageCommand(
                RecordId.ToString(),
                "default.proposal",
                IdempotencyKey: Key
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(AssignOpportunityOwnerCommandHandler),
        "caller without crm.records.assign or crm.opportunities.update cannot reassign opportunity ownership"
    )]
    public async Task AssignOpportunityOwner_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new AssignOpportunityOwnerCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new AssignOpportunityOwnerCommand(
                RecordId.ToString(),
                CallerId.ToString(),
                IdempotencyKey: Key
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(CloseOpportunityCommandHandler),
        "caller without crm.opportunities.close cannot close an opportunity"
    )]
    public async Task CloseOpportunity_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new CloseOpportunityCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new CloseOpportunityCommand(
                RecordId.ToString(),
                OpportunityStatus.Won,
                IdempotencyKey: Key
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ReopenOpportunityCommandHandler),
        "caller without crm.opportunities.reopen cannot reopen a closed opportunity"
    )]
    public async Task ReopenOpportunity_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new ReopenOpportunityCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            Substitute.For<ICrmPipelineRepository>(),
            _unitOfWork,
            _idempotency,
            UnprivilegedCaller(),
            _visibility,
            _enc,
            _restrictedFields
        );

        var result = await handler.Handle(
            new ReopenOpportunityCommand(
                RecordId.ToString(),
                "Reopened after review",
                IdempotencyKey: Key
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(AddDealContactRoleCommandHandler),
        "caller without crm.opportunities.update or crm.opportunities.stage cannot add buying committee contact roles"
    )]
    public async Task AddDealContactRole_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new AddDealContactRoleCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            _visibility,
            _unitOfWork,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new AddDealContactRoleCommand(RecordId.ToString(), RecordId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RemoveDealContactRoleCommandHandler),
        "caller without crm.opportunities.update or crm.opportunities.stage cannot remove buying committee contact roles"
    )]
    public async Task RemoveDealContactRole_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new RemoveDealContactRoleCommandHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            _visibility,
            _unitOfWork,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new RemoveDealContactRoleCommand(RecordId.ToString(), RecordId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDealContactRolesQueryHandler),
        "caller without crm.opportunities.read or crm.opportunities.update cannot read buying committee contact roles"
    )]
    public async Task GetDealContactRoles_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new GetDealContactRolesQueryHandler(
            Substitute.For<ICrmOpportunityRepository>(),
            _visibility,
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(
            new GetDealContactRolesQuery(RecordId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateCrmTenantSettingsCommandHandler),
        "caller without crm.settings.manage cannot update CRM tenant governance settings"
    )]
    public async Task UpdateCrmTenantSettings_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new UpdateCrmTenantSettingsCommandHandler(
            Substitute.For<ICrmSettingsRepository>(),
            UnprivilegedCaller()
        );

        var result = await handler.Handle(
            new UpdateCrmTenantSettingsCommand(
                "SAR",
                "SAR",
                false,
                true,
                "Strict",
                true,
                true,
                "inbound",
                24,
                14
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetAllPipelinesQueryHandler),
        "caller without crm.pipelines.read cannot enumerate CRM pipeline definitions"
    )]
    public async Task GetAllPipelines_ShouldRefuse_WhenPermissionMissing()
    {
        var handler = new GetAllPipelinesQueryHandler(
            Substitute.For<ICrmPipelineRepository>(),
            UnprivilegedCaller(),
            _enc
        );

        var result = await handler.Handle(new GetAllPipelinesQuery(), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
