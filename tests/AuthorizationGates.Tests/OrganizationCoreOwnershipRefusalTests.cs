using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Commands;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Queries;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the twelve OrganizationCore Update/Delete command handlers that were
/// touched by this morning's null-tenant ownership-guard fix (Branch, BusinessUnit, Department,
/// LegalEntity, Site, Team).
///
/// <para>
/// <b>What changed and why it needs a test.</b> Every one of these twelve handlers used to read
/// <c>if (_currentUser.TenantId.HasValue &amp;&amp; entity.TenantId != _currentUser.TenantId) return
/// Forbidden;</c> -- a caller with no tenant claim at all skipped the check entirely and reached
/// the mutation. The fix splits the null-tenant case into its own branch that refuses unless the
/// caller is a Super Admin. That branch is new, untested code on the authorization surface, so
/// <see cref="AuthorizationRefusalCoverageTests"/> counts each of these twelve handlers as an
/// in-code Forbidden-producing gate that needs a refusal test naming it -- exactly the gap this
/// file closes.
/// </para>
///
/// <para>
/// <b>Shape, modelled on <see cref="BookingAuthorizationRefusalTests"/>.</b> Each handler gets two
/// tests: one caller with no tenant claim and <c>IsSuperAdmin == false</c>, asserting the
/// TENANT_ACCESS_DENIED refusal fires; one caller with no tenant claim and <c>IsSuperAdmin ==
/// true</c>, asserting the SAME refusal does NOT fire -- it does not need to reach
/// <c>Result.Success()</c>, only past this specific gate, so it is free to land on a different
/// NotFound from an unconfigured related-repository substitute (the pattern the booking
/// suite's "ShouldReachPastTheGate" tests already use). All twelve handlers read
/// <c>IsSuperAdmin</c>, not <c>IsSystemProtectedAdmin</c>, confirmed by reading each handler
/// before writing its tests.
/// </para>
///
/// <para>
/// <b>Why the entity must exist for both tests.</b> Every handler fetches the row before it
/// checks tenancy (<c>GetByIdAsync</c> then <c>entity == null -&gt; NotFound</c>, THEN the
/// ownership branch), so a substitute repository left unconfigured would return null and the
/// handler would refuse with <c>NotFound</c> before ever reaching the branch under test -- a false
/// green that proves nothing. Each helper below seeds the substitute with a real (in-memory) row
/// at the requested id so execution actually reaches the ownership check.
/// </para>
///
/// <para>
/// Mutation-tested: for each handler, the null-tenant <c>else if (!_currentUser.IsSuperAdmin)</c>
/// branch was temporarily commented out, the corresponding refusal test was confirmed to go RED,
/// and the handler was restored and confirmed GREEN again.
/// </para>
/// </summary>
public sealed class OrganizationCoreOwnershipRefusalTests
{
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Branch ──────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateBranchCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a branch unless they are a Super Admin"
    )]
    public async Task UpdateBranch_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var branchId = Guid.NewGuid();
        var entity = new Branch { Id = branchId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateBranchHandler(caller, entity)
            .Handle(NewUpdateBranchCommand(branchId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateBranch_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var branchId = Guid.NewGuid();
        var entity = new Branch { Id = branchId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateBranchHandler(caller, entity)
            .Handle(NewUpdateBranchCommand(branchId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteBranchCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a branch unless they are a Super Admin"
    )]
    public async Task DeleteBranch_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var branchId = Guid.NewGuid();
        var entity = new Branch { Id = branchId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteBranchHandler(caller, entity)
            .Handle(new DeleteBranchCommand(branchId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteBranch_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var branchId = Guid.NewGuid();
        var entity = new Branch { Id = branchId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteBranchHandler(caller, entity)
            .Handle(new DeleteBranchCommand(branchId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── BusinessUnit ────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateBusinessUnitCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a business unit unless they are a Super Admin"
    )]
    public async Task UpdateBusinessUnit_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var businessUnitId = Guid.NewGuid();
        var entity = new BusinessUnit { Id = businessUnitId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateBusinessUnitHandler(caller, entity)
            .Handle(NewUpdateBusinessUnitCommand(businessUnitId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateBusinessUnit_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var businessUnitId = Guid.NewGuid();
        var entity = new BusinessUnit { Id = businessUnitId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateBusinessUnitHandler(caller, entity)
            .Handle(NewUpdateBusinessUnitCommand(businessUnitId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteBusinessUnitCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a business unit unless they are a Super Admin"
    )]
    public async Task DeleteBusinessUnit_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var businessUnitId = Guid.NewGuid();
        var entity = new BusinessUnit { Id = businessUnitId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteBusinessUnitHandler(caller, entity)
            .Handle(
                new DeleteBusinessUnitCommand(businessUnitId.ToString()),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteBusinessUnit_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var businessUnitId = Guid.NewGuid();
        var entity = new BusinessUnit { Id = businessUnitId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteBusinessUnitHandler(caller, entity)
            .Handle(
                new DeleteBusinessUnitCommand(businessUnitId.ToString()),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── Department ──────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateDepartmentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a department unless they are a Super Admin"
    )]
    public async Task UpdateDepartment_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateDepartmentHandler(caller, entity)
            .Handle(NewUpdateDepartmentCommand(departmentId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateDepartment_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateDepartmentHandler(caller, entity)
            .Handle(NewUpdateDepartmentCommand(departmentId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteDepartmentCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a department unless they are a Super Admin"
    )]
    public async Task DeleteDepartment_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteDepartmentHandler(caller, entity)
            .Handle(new DeleteDepartmentCommand(departmentId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteDepartment_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteDepartmentHandler(caller, entity)
            .Handle(new DeleteDepartmentCommand(departmentId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(SetDepartmentStatusCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating department status unless they are a Super Admin"
    )]
    public async Task SetDepartmentStatus_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildSetDepartmentStatusHandler(caller, entity)
            .Handle(
                new SetDepartmentStatusCommand(departmentId.ToString(), false),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task SetDepartmentStatus_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildSetDepartmentStatusHandler(caller, entity)
            .Handle(
                new SetDepartmentStatusCommand(departmentId.ToString(), false),
                CancellationToken.None
            );

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetDepartmentByIdQueryHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller reading a department unless they are a Super Admin"
    )]
    public async Task GetDepartmentById_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildGetDepartmentByIdHandler(caller, entity)
            .Handle(new GetDepartmentByIdQuery(departmentId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task GetDepartmentById_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var departmentId = Guid.NewGuid();
        var entity = new Department { Id = departmentId };
        // ADR-025 / fail-closed P0 remediation limits unconditional null-tenant/branch bypass on reads to IsSystemProtectedAdmin.
        var caller = FakeCurrentUser.SystemProtectedAdmin();

        var result = await BuildGetDepartmentByIdHandler(caller, entity)
            .Handle(new GetDepartmentByIdQuery(departmentId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── LegalEntity ─────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateLegalEntityCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a legal entity unless they are a Super Admin"
    )]
    public async Task UpdateLegalEntity_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var legalEntityId = Guid.NewGuid();
        var entity = new LegalEntity { Id = legalEntityId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateLegalEntityHandler(caller, entity)
            .Handle(NewUpdateLegalEntityCommand(legalEntityId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateLegalEntity_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var legalEntityId = Guid.NewGuid();
        var entity = new LegalEntity { Id = legalEntityId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateLegalEntityHandler(caller, entity)
            .Handle(NewUpdateLegalEntityCommand(legalEntityId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteLegalEntityCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a legal entity unless they are a Super Admin"
    )]
    public async Task DeleteLegalEntity_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var legalEntityId = Guid.NewGuid();
        var entity = new LegalEntity { Id = legalEntityId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteLegalEntityHandler(caller, entity)
            .Handle(new DeleteLegalEntityCommand(legalEntityId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteLegalEntity_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var legalEntityId = Guid.NewGuid();
        var entity = new LegalEntity { Id = legalEntityId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteLegalEntityHandler(caller, entity)
            .Handle(new DeleteLegalEntityCommand(legalEntityId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── Site ────────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateSiteCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a site unless they are a Super Admin"
    )]
    public async Task UpdateSite_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var siteId = Guid.NewGuid();
        var entity = new Site { Id = siteId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateSiteHandler(caller, entity)
            .Handle(NewUpdateSiteCommand(siteId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateSite_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var siteId = Guid.NewGuid();
        var entity = new Site { Id = siteId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateSiteHandler(caller, entity)
            .Handle(NewUpdateSiteCommand(siteId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteSiteCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a site unless they are a Super Admin"
    )]
    public async Task DeleteSite_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var siteId = Guid.NewGuid();
        var entity = new Site { Id = siteId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteSiteHandler(caller, entity)
            .Handle(new DeleteSiteCommand(siteId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteSite_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var siteId = Guid.NewGuid();
        var entity = new Site { Id = siteId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteSiteHandler(caller, entity)
            .Handle(new DeleteSiteCommand(siteId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── Team ────────────────────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpdateTeamCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller updating a team unless they are a Super Admin"
    )]
    public async Task UpdateTeam_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var teamId = Guid.NewGuid();
        var entity = new Team { Id = teamId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildUpdateTeamHandler(caller, entity)
            .Handle(NewUpdateTeamCommand(teamId), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task UpdateTeam_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var teamId = Guid.NewGuid();
        var entity = new Team { Id = teamId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildUpdateTeamHandler(caller, entity)
            .Handle(NewUpdateTeamCommand(teamId), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteTeamCommandHandler),
        "TENANT_ACCESS_DENIED refuses a null-tenant caller deleting a team unless they are a Super Admin"
    )]
    public async Task DeleteTeam_ShouldRefuse_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        var teamId = Guid.NewGuid();
        var entity = new Team { Id = teamId };
        var caller = FakeCurrentUser.Authenticated();

        var result = await BuildDeleteTeamHandler(caller, entity)
            .Handle(new DeleteTeamCommand(teamId.ToString()), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task DeleteTeam_ShouldReachPastTheGate_WhenCallerIsSuperAdmin()
    {
        var teamId = Guid.NewGuid();
        var entity = new Team { Id = teamId };
        var caller = FakeCurrentUser.SuperAdmin();

        var result = await BuildDeleteTeamHandler(caller, entity)
            .Handle(new DeleteTeamCommand(teamId.ToString()), CancellationToken.None);

        result.Error?.Code.Should().NotBe(ErrorCodes.TenantAccessDenied);
    }

    // ── Command construction ─────────────────────────────────────────────────────
    //
    // Foreign ids are fresh, valid guids the related-repository substitutes below are never
    // configured to recognise -- irrelevant to the refusal test (never reached: the gate is the
    // second thing the handler does) and, for the reach-past-the-gate test, exactly what drives
    // the handler to its own NotFound past the gate instead of a contrived success.

    private static UpdateBranchCommand NewUpdateBranchCommand(Guid id) =>
        new(id.ToString(), "Name", Guid.NewGuid().ToString(), null);

    private static UpdateBusinessUnitCommand NewUpdateBusinessUnitCommand(Guid id) =>
        new(id.ToString(), "Name", Guid.NewGuid().ToString(), null);

    private static UpdateDepartmentCommand NewUpdateDepartmentCommand(Guid id) =>
        new(id.ToString(), "Name", Guid.NewGuid().ToString(), null);

    private static UpdateLegalEntityCommand NewUpdateLegalEntityCommand(Guid id) =>
        new(id.ToString(), "Name", null, "EG", null);

    private static UpdateSiteCommand NewUpdateSiteCommand(Guid id) =>
        new(id.ToString(), "Name", Guid.NewGuid().ToString(), null, null);

    private static UpdateTeamCommand NewUpdateTeamCommand(Guid id) =>
        new(id.ToString(), "Name", Guid.NewGuid().ToString());

    // ── Handler construction ──────────────────────────────────────────────────────
    //
    // The ownership gate is reached immediately after GetByIdAsync in every one of these
    // handlers, so no other collaborator matters to the refusal path; each repository substitute
    // below is configured only with the one row the command's id resolves to, exactly as much as
    // the gate itself needs to be reached.

    private UpdateBranchCommandHandler BuildUpdateBranchHandler(
        ICurrentUser caller,
        Branch entity
    ) =>
        new(
            BranchRepoReturning(entity),
            Substitute.For<IBusinessUnitRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteBranchCommandHandler BuildDeleteBranchHandler(
        ICurrentUser caller,
        Branch entity
    ) =>
        new(
            BranchRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private UpdateBusinessUnitCommandHandler BuildUpdateBusinessUnitHandler(
        ICurrentUser caller,
        BusinessUnit entity
    ) =>
        new(
            BusinessUnitRepoReturning(entity),
            Substitute.For<ILegalEntityRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteBusinessUnitCommandHandler BuildDeleteBusinessUnitHandler(
        ICurrentUser caller,
        BusinessUnit entity
    ) =>
        new(
            BusinessUnitRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private UpdateDepartmentCommandHandler BuildUpdateDepartmentHandler(
        ICurrentUser caller,
        Department entity
    ) =>
        new(
            DepartmentRepoReturning(entity),
            Substitute.For<IBranchRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteDepartmentCommandHandler BuildDeleteDepartmentHandler(
        ICurrentUser caller,
        Department entity
    ) =>
        new(
            DepartmentRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private SetDepartmentStatusCommandHandler BuildSetDepartmentStatusHandler(
        ICurrentUser caller,
        Department entity
    ) =>
        new(
            DepartmentRepoReturning(entity),
            Substitute.For<IBranchRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private GetDepartmentByIdQueryHandler BuildGetDepartmentByIdHandler(
        ICurrentUser caller,
        Department entity
    )
    {
        return new(
            DepartmentRepoReturning(entity),
            _enc,
            new SecureIdMapper(new TestSecureIdCodec()),
            _l,
            caller,
            Substitute.For<IOperationalScopeAccessResolver>()
        );
    }

    private UpdateLegalEntityCommandHandler BuildUpdateLegalEntityHandler(
        ICurrentUser caller,
        LegalEntity entity
    ) =>
        new(
            LegalEntityRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteLegalEntityCommandHandler BuildDeleteLegalEntityHandler(
        ICurrentUser caller,
        LegalEntity entity
    ) =>
        new(
            LegalEntityRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private UpdateSiteCommandHandler BuildUpdateSiteHandler(ICurrentUser caller, Site entity) =>
        new(
            SiteRepoReturning(entity),
            Substitute.For<IBranchRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteSiteCommandHandler BuildDeleteSiteHandler(ICurrentUser caller, Site entity) =>
        new(
            SiteRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private UpdateTeamCommandHandler BuildUpdateTeamHandler(ICurrentUser caller, Team entity) =>
        new(
            TeamRepoReturning(entity),
            Substitute.For<IDepartmentRepository>(),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    private DeleteTeamCommandHandler BuildDeleteTeamHandler(ICurrentUser caller, Team entity) =>
        new(
            TeamRepoReturning(entity),
            _enc,
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _l,
            caller
        );

    // ── Repository substitutes ────────────────────────────────────────────────────

    private static IBranchRepository BranchRepoReturning(Branch entity)
    {
        var repo = Substitute.For<IBranchRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    private static IBusinessUnitRepository BusinessUnitRepoReturning(BusinessUnit entity)
    {
        var repo = Substitute.For<IBusinessUnitRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    private static IDepartmentRepository DepartmentRepoReturning(Department entity)
    {
        var repo = Substitute.For<IDepartmentRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        repo.GetDetailedByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    private static ILegalEntityRepository LegalEntityRepoReturning(LegalEntity entity)
    {
        var repo = Substitute.For<ILegalEntityRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    private static ISiteRepository SiteRepoReturning(Site entity)
    {
        var repo = Substitute.For<ISiteRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    private static ITeamRepository TeamRepoReturning(Team entity)
    {
        var repo = Substitute.For<ITeamRepository>();
        repo.GetByIdAsync(entity.Id, Arg.Any<CancellationToken>()).Returns(entity);
        return repo;
    }

    // ── TeamMembership (HasPermissionForTenant NotFound-surface) ────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpsertTeamMemberCommandHandler),
        "caller lacking organization.teams.edit for team tenant receives NotFound"
    )]
    public async Task UpsertTeamMember_ShouldReturnNotFound_WhenCallerLacksTeamsEditForTeamTenant()
    {
        var teamId = Guid.NewGuid();
        var team = new Team
        {
            Id = teamId,
            TenantId = Guid.NewGuid(),
            Name = "Sales Pod A",
        };
        var handler = new UpsertTeamMemberCommandHandler(
            TeamRepoReturning(team),
            Substitute.For<ITeamMembershipRepository>(),
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _enc,
            FakeCurrentUser.Authenticated()
        );

        var result = await handler.Handle(
            new UpsertTeamMemberCommand(teamId.ToString(), Guid.NewGuid().ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(RevokeTeamMemberCommandHandler),
        "caller lacking organization.teams.edit for team tenant receives NotFound"
    )]
    public async Task RevokeTeamMember_ShouldReturnNotFound_WhenCallerLacksTeamsEditForTeamTenant()
    {
        var teamId = Guid.NewGuid();
        var team = new Team
        {
            Id = teamId,
            TenantId = Guid.NewGuid(),
            Name = "Sales Pod A",
        };
        var handler = new RevokeTeamMemberCommandHandler(
            TeamRepoReturning(team),
            Substitute.For<ITeamMembershipRepository>(),
            Substitute.For<IOrganizationCoreUnitOfWork>(),
            _enc,
            FakeCurrentUser.Authenticated()
        );

        var result = await handler.Handle(
            new RevokeTeamMemberCommand(teamId.ToString(), Guid.NewGuid().ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetTeamMembers_ShouldReturnNotFound_WhenCallerLacksTeamsViewForTeamTenant()
    {
        var teamId = Guid.NewGuid();
        var team = new Team
        {
            Id = teamId,
            TenantId = Guid.NewGuid(),
            Name = "Sales Pod A",
        };
        var handler = new GetTeamMembersQueryHandler(
            TeamRepoReturning(team),
            Substitute.For<ITeamMembershipRepository>(),
            _enc,
            FakeCurrentUser.Authenticated()
        );

        var result = await handler.Handle(
            new GetTeamMembersQuery(teamId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }
}
