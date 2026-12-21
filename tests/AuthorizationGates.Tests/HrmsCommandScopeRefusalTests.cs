using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Commands.Compensation;
using Hrms.Application.Commands.EmploymentContracts;
using Hrms.Application.Commands.Payroll;
using Hrms.Application.Commands.PersonalRecords;
using Hrms.Application.Commands.Recruitment;
using Hrms.Application.Commands.StaffDocuments;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace AuthorizationGates.Tests;

/// <summary>
/// Negative authorization suite proving fail-closed operational branch and tenant-wide scope
/// boundaries across every HRMS write command family (staff lifecycle, assignments, child
/// records, documents, personal records, contracts, compensation, leave admin/balances,
/// attendance/schedules/shifts, payroll, holidays, recruitment, and tenant-wide catalogs).
/// </summary>
public sealed class HrmsCommandScopeRefusalTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _otherTenantId = Guid.NewGuid();
    private readonly Guid _branchA = Guid.NewGuid();
    private readonly Guid _branchB = Guid.NewGuid();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly SecureIdMapper _ids;
    private readonly IOperationalScopeAccessResolver _branchAResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IHrmsUnitOfWork _uow = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IStaffMemberRepository _staffRepo = Substitute.For<IStaffMemberRepository>();
    private readonly IBranchReader _branchReader = Substitute.For<IBranchReader>();
    private readonly IDepartmentReader _deptReader = Substitute.For<IDepartmentReader>();
    private readonly IAdminReader _adminReader = Substitute.For<IAdminReader>();
    private readonly ICustomerAccountReader _customerAccountReader =
        Substitute.For<ICustomerAccountReader>();
    private readonly IJobDefinitionRepository _jobDefRepo =
        Substitute.For<IJobDefinitionRepository>();
    private readonly IJobGradeRepository _jobGradeRepo = Substitute.For<IJobGradeRepository>();
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepo =
        Substitute.For<IEmploymentLifecycleChangeRepository>();

    private readonly StaffMember _staffA;
    private readonly StaffMember _staffB;
    private readonly StaffMember _staffNull;
    private readonly StaffMember _staffForeign;

    public HrmsCommandScopeRefusalTests()
    {
        _enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                return
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParse(raw[4..], out var parsed)
                    ? parsed
                    : null;
            });
        _ids = new SecureIdMapper(new ScripeSecureIdCodec(_enc));

        _branchAResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchA,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _branchAResolver
            .CanAccessBranchAsync(
                _tenantId,
                _branchB,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _branchReader
            .GetByIdAsync(_tenantId, _branchA, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(_branchA, _tenantId, "Branch A", "BA", true));
        _branchReader
            .GetByIdAsync(_tenantId, _branchB, Arg.Any<CancellationToken>())
            .Returns(new BranchSummary(_branchB, _tenantId, "Branch B", "BB", true));

        _staffA = MakeStaff(_tenantId, _branchA, "EMP-A");
        _staffB = MakeStaff(_tenantId, _branchB, "EMP-B");
        _staffNull = MakeStaff(_tenantId, null, "EMP-NULL");
        _staffForeign = MakeStaff(_otherTenantId, _branchA, "EMP-FOR");

        foreach (var s in new[] { _staffA, _staffB, _staffNull, _staffForeign })
        {
            _staffRepo.GetByIdAsync(s.Id, Arg.Any<CancellationToken>()).Returns(s);
        }
    }

    private static StaffMember MakeStaff(Guid tenantId, Guid? branchId, string code) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            HomeBranchId = branchId,
            FirstName = code,
            LastName = "Staff",
            FullName = $"{code} Staff",
            EmployeeCode = code,
            Email = $"{code.ToLowerInvariant()}@scripe.test",
            IsActive = true,
            HireDate = DateTime.UtcNow,
        };

    private ICurrentUser BranchACaller(bool isPat = false)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(_tenantId);
        user.EffectiveTenantId.Returns(_tenantId);
        user.Id.Returns(Guid.NewGuid());
        user.Username.Returns("branch-a-operator");
        user.IsAuthenticated.Returns(true);
        user.IsPersonalAccessToken.Returns(isPat);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        user.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == _tenantId);
        return user;
    }

    private static void AssertForbidden<T>(Result<T> result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    private static void AssertForbidden(Result result)
    {
        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task StaffLifecycle_CreateUpdateDeleteTransferJobManagerProbationTerminate_RefuseOutOfScope()
    {
        var caller = BranchACaller();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        features
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var createHandler = new CreateStaffMemberCommandHandler(
            _staffRepo,
            _enc,
            _uow,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _deptReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            caller,
            features,
            scopeResolver: _branchAResolver
        );
        AssertForbidden(
            await createHandler.Handle(
                new CreateStaffMemberCommand(
                    null,
                    "N",
                    "B",
                    "nb@scripe.test",
                    HomeBranchId: _enc.Encrypt(_branchB)
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await createHandler.Handle(
                new CreateStaffMemberCommand(
                    null,
                    "N",
                    "Null",
                    "nn@scripe.test",
                    HomeBranchId: null
                ),
                CancellationToken.None
            )
        );

        var updateHandler = new UpdateStaffMemberCommandHandler(
            _staffRepo,
            _enc,
            _uow,
            _adminReader,
            _customerAccountReader,
            _branchReader,
            _deptReader,
            _jobDefRepo,
            _jobGradeRepo,
            _l,
            caller,
            scopeResolver: _branchAResolver
        );
        AssertForbidden(
            await updateHandler.Handle(
                new UpdateStaffMemberCommand(_enc.Encrypt(_staffB.Id), null, "X", "Y", "x@y.test"),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await updateHandler.Handle(
                new UpdateStaffMemberCommand(
                    _enc.Encrypt(_staffNull.Id),
                    null,
                    "X",
                    "Y",
                    "x@y.test"
                ),
                CancellationToken.None
            )
        );

        var deleteHandler = new DeleteStaffMemberCommandHandler(
            _staffRepo,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(
            await deleteHandler.Handle(new(_enc.Encrypt(_staffB.Id)), CancellationToken.None)
        );
        AssertForbidden(
            await deleteHandler.Handle(new(_enc.Encrypt(_staffNull.Id)), CancellationToken.None)
        );

        var transferHandler = new TransferEmployeeCommandHandler(
            _staffRepo,
            _lifecycleRepo,
            _branchReader,
            _deptReader,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        // Refuses inaccessible source staff (Branch B) even if target is Branch A, AND accessible Branch A -> inaccessible Branch B
        AssertForbidden(
            await transferHandler.Handle(
                new(_enc.Encrypt(_staffB.Id), _enc.Encrypt(_branchA), null, null, DateTime.UtcNow),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await transferHandler.Handle(
                new(_enc.Encrypt(_staffA.Id), _enc.Encrypt(_branchB), null, null, DateTime.UtcNow),
                CancellationToken.None
            )
        );

        var jobHandler = new ChangeEmployeeJobCommandHandler(
            _staffRepo,
            _lifecycleRepo,
            _jobDefRepo,
            _jobGradeRepo,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(
            await jobHandler.Handle(
                new(_enc.Encrypt(_staffB.Id), null, null, "Lead", DateTime.UtcNow),
                CancellationToken.None
            )
        );

        var mgrHandler = new ChangeEmployeeManagerCommandHandler(
            _staffRepo,
            _lifecycleRepo,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(
            await mgrHandler.Handle(
                new(_enc.Encrypt(_staffNull.Id), null, DateTime.UtcNow),
                CancellationToken.None
            )
        );

        var probHandler = new EvaluateProbationCommandHandler(
            _staffRepo,
            _lifecycleRepo,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(
            await probHandler.Handle(
                new(_enc.Encrypt(_staffB.Id), "Passed"),
                CancellationToken.None
            )
        );

        var termHandler = new TerminateEmploymentCommandHandler(
            _staffRepo,
            _lifecycleRepo,
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(
            await termHandler.Handle(
                new(_enc.Encrypt(_staffB.Id), DateTime.UtcNow, "Resignation"),
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task StaffAssignments_AndChildEntities_RefuseCrossBranchCrossTenantAndUnassignedStaff()
    {
        var caller = BranchACaller();
        var staffReader = Substitute.For<IStaffReader>();
        staffReader
            .GetByIdAsync(_tenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
                Result<StaffSummary>.Success(
                    new StaffSummary(ci.ArgAt<Guid>(1), _tenantId, "S", "s@t.co", true)
                )
            );
        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        entityTypes
            .GetAll()
            .Returns([
                new EntityTypeItem(
                    "organization.site",
                    "OrganizationCore",
                    "Site",
                    "موقع",
                    "sites"
                ),
            ]);
        var entityExistence = Substitute.For<IEntityExistenceRegistry>();
        var siteId = Guid.NewGuid();
        entityExistence
            .ExistsAsync("organization.site", siteId, _tenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var encA = _enc.Encrypt(_staffA.Id);
        var encB = _enc.Encrypt(_staffB.Id);
        var encNull = _enc.Encrypt(_staffNull.Id);
        var encSite = _enc.Encrypt(siteId);

        var assignRepo = Substitute.For<IStaffAssignmentRepository>();
        var createAssign = new CreateStaffAssignmentCommandHandler(
            assignRepo,
            _enc,
            _uow,
            staffReader,
            entityTypes,
            entityExistence,
            _l,
            caller,
            _staffRepo,
            _branchAResolver
        );
        AssertForbidden(
            await createAssign.Handle(
                new(encB, encSite, "Primary", DateTime.UtcNow, null),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await createAssign.Handle(
                new(encNull, encSite, "Primary", DateTime.UtcNow, null),
                CancellationToken.None
            )
        );

        var assignA = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encA,
            OrganizationUnitId = encSite,
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        var assignB = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encB,
            OrganizationUnitId = encSite,
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        var assignForeign = new StaffAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _otherTenantId,
            StaffMemberId = _enc.Encrypt(_staffForeign.Id),
            OrganizationUnitId = encSite,
            AssignmentType = "Primary",
            ValidFrom = DateTime.UtcNow,
        };
        assignRepo.GetByIdAsync(assignA.Id, Arg.Any<CancellationToken>()).Returns(assignA);
        assignRepo.GetByIdAsync(assignB.Id, Arg.Any<CancellationToken>()).Returns(assignB);
        assignRepo
            .GetByIdAsync(assignForeign.Id, Arg.Any<CancellationToken>())
            .Returns(assignForeign);

        var updateAssign = new UpdateStaffAssignmentCommandHandler(
            assignRepo,
            _enc,
            _uow,
            staffReader,
            entityTypes,
            entityExistence,
            _l,
            caller,
            _staffRepo,
            _branchAResolver
        );
        AssertForbidden(
            await updateAssign.Handle(
                new(_enc.Encrypt(assignB.Id), encA, encSite, "Primary", DateTime.UtcNow, null),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await updateAssign.Handle(
                new(_enc.Encrypt(assignA.Id), encB, encSite, "Primary", DateTime.UtcNow, null),
                CancellationToken.None
            )
        );

        var deleteAssign = new DeleteStaffAssignmentCommandHandler(
            assignRepo,
            _enc,
            _uow,
            _l,
            caller,
            _staffRepo,
            _branchAResolver
        );
        AssertForbidden(
            await deleteAssign.Handle(new(_enc.Encrypt(assignB.Id)), CancellationToken.None)
        );
        AssertForbidden(
            await deleteAssign.Handle(new(_enc.Encrypt(assignForeign.Id)), CancellationToken.None)
        );

        // Child entities: Certification, EmploymentRecord, Qualification, StaffAvailability, StaffCompetency (Update existing+target + Delete)
        var certRepo = Substitute.For<ICertificationRepository>();
        var certA = new Certification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encA,
            Name = "C",
            IssuedOn = DateTime.UtcNow,
        };
        var certB = new Certification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encB,
            Name = "C",
            IssuedOn = DateTime.UtcNow,
        };
        certRepo.GetByIdAsync(certA.Id, Arg.Any<CancellationToken>()).Returns(certA);
        certRepo.GetByIdAsync(certB.Id, Arg.Any<CancellationToken>()).Returns(certB);
        var updateCert = new UpdateCertificationCommandHandler(
            certRepo,
            _enc,
            _uow,
            staffReader,
            _l,
            caller,
            _staffRepo,
            _branchAResolver
        );
        AssertForbidden(
            await updateCert.Handle(
                new(_enc.Encrypt(certB.Id), encA, "X", null, DateTime.UtcNow, null),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await updateCert.Handle(
                new(_enc.Encrypt(certA.Id), encB, "X", null, DateTime.UtcNow, null),
                CancellationToken.None
            )
        );
        var delCert = new DeleteCertificationCommandHandler(
            certRepo,
            _enc,
            _uow,
            _l,
            caller,
            _staffRepo,
            _branchAResolver
        );
        AssertForbidden(await delCert.Handle(new(_enc.Encrypt(certB.Id)), CancellationToken.None));

        var recRepo = Substitute.For<IEmploymentRecordRepository>();
        var recB = new EmploymentRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encB,
            EmploymentType = "FullTime",
            StartDate = DateTime.UtcNow,
        };
        recRepo.GetByIdAsync(recB.Id, Arg.Any<CancellationToken>()).Returns(recB);
        AssertForbidden(
            await new UpdateEmploymentRecordCommandHandler(
                recRepo,
                _enc,
                _uow,
                staffReader,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(recB.Id), encA, "FullTime", DateTime.UtcNow, null),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeleteEmploymentRecordCommandHandler(
                recRepo,
                _enc,
                _uow,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(recB.Id)), CancellationToken.None)
        );

        var qualRepo = Substitute.For<IQualificationRepository>();
        var qualB = new Qualification
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encB,
            Title = "BSc",
        };
        qualRepo.GetByIdAsync(qualB.Id, Arg.Any<CancellationToken>()).Returns(qualB);
        AssertForbidden(
            await new UpdateQualificationCommandHandler(
                qualRepo,
                _enc,
                _uow,
                staffReader,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(qualB.Id), encA, "MSc", null, null), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteQualificationCommandHandler(
                qualRepo,
                _enc,
                _uow,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(qualB.Id)), CancellationToken.None)
        );

        var availRepo = Substitute.For<IStaffAvailabilityRepository>();
        var availB = new StaffAvailability
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encNull,
            DayOfWeek = 1,
            StartTime = "09:00",
            EndTime = "17:00",
            IsAvailable = true,
        };
        availRepo.GetByIdAsync(availB.Id, Arg.Any<CancellationToken>()).Returns(availB);
        AssertForbidden(
            await new UpdateStaffAvailabilityCommandHandler(
                availRepo,
                _enc,
                _uow,
                staffReader,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(availB.Id), encA, 1, "09:00", "17:00", true),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeleteStaffAvailabilityCommandHandler(
                availRepo,
                _enc,
                _uow,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(availB.Id)), CancellationToken.None)
        );

        var compRepo = Substitute.For<IStaffCompetencyRepository>();
        var compB = new StaffCompetency
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = encB,
            CompetencyName = "K",
            Level = "A",
        };
        compRepo.GetByIdAsync(compB.Id, Arg.Any<CancellationToken>()).Returns(compB);
        AssertForbidden(
            await new UpdateStaffCompetencyCommandHandler(
                compRepo,
                _enc,
                _uow,
                staffReader,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(compB.Id), encA, "K", "B"), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteStaffCompetencyCommandHandler(
                compRepo,
                _enc,
                _uow,
                _l,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(compB.Id)), CancellationToken.None)
        );
    }

    [Fact]
    public async Task StaffDocuments_PersonalRecords_Contracts_AndCompensation_RefuseOutOfScope()
    {
        var caller = BranchACaller();
        var encB = _enc.Encrypt(_staffB.Id);
        var encNull = _enc.Encrypt(_staffNull.Id);

        // StaffDocuments & PersonalRecords
        var docRepo = Substitute.For<IStaffDocumentRepository>();
        var docB = new StaffDocument
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            Title = "ID",
            DocumentMediaId = "m1",
            FileName = "id.pdf",
        };
        docRepo.GetByIdAsync(docB.Id, Arg.Any<CancellationToken>()).Returns(docB);
        AssertForbidden(
            await new CreateStaffDocumentCommandHandler(
                _staffRepo,
                docRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new CreateStaffDocumentCommand(
                    new(
                        encB,
                        "Contract",
                        "Title",
                        "m1",
                        "doc.pdf",
                        10,
                        "application/pdf",
                        null,
                        null,
                        false,
                        null
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeleteStaffDocumentCommandHandler(
                docRepo,
                _enc,
                _uow,
                _staffRepo,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(docB.Id)), CancellationToken.None)
        );
        AssertForbidden(
            await new CreateStaffDocumentDownloadSessionCommandHandler(
                docRepo,
                _staffRepo,
                _enc,
                Substitute.For<IDownloadService>(),
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(docB.Id)), CancellationToken.None)
        );
        AssertForbidden(
            await new UpsertStaffPersonalRecordCommandHandler(
                _staffRepo,
                Substitute.For<IStaffPersonalRecordRepository>(),
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new UpsertStaffPersonalRecordCommand(
                    encNull,
                    new(
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        0,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null
                    )
                ),
                CancellationToken.None
            )
        );

        // EmploymentContracts
        var contractRepo = Substitute.For<IEmploymentContractRepository>();
        var sp = Substitute.For<IServiceProvider>();
        var contractB = new EmploymentContract
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            Status = EmploymentContractStatus.Draft,
            ContractNumber = "CNT-B",
        };
        contractRepo.GetByIdAsync(contractB.Id, Arg.Any<CancellationToken>()).Returns(contractB);
        var encContractB = _enc.Encrypt(contractB.Id);
        AssertForbidden(
            await new CreateEmploymentContractCommandHandler(
                contractRepo,
                _staffRepo,
                _lifecycleRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(
                    new(
                        encB,
                        null,
                        "FixedTerm",
                        DateTime.UtcNow,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new UpdateEmploymentContractDraftCommandHandler(
                contractRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(
                new(
                    encContractB,
                    new(
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new RenewEmploymentContractCommandHandler(
                contractRepo,
                _staffRepo,
                _lifecycleRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(
                    new(
                        encContractB,
                        null,
                        "FixedTerm",
                        DateTime.UtcNow,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        null,
                        "Renew"
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new TerminateEmploymentContractCommandHandler(
                contractRepo,
                _lifecycleRepo,
                _enc,
                _uow,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(encContractB, new(DateTime.UtcNow, "End")), CancellationToken.None)
        );

        // Compensation rates & components
        var rateRepo = Substitute.For<ICompensationRecordRepository>();
        var rateB = new CompensationRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            BaseRate = 10000m,
        };
        rateRepo.GetByIdAsync(rateB.Id, Arg.Any<CancellationToken>()).Returns(rateB);
        AssertForbidden(
            await new RegisterCompensationRateCommandHandler(
                rateRepo,
                _staffRepo,
                contractRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(new(encB, WageBasis.Monthly, 5000m)), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateCompensationRateCommandHandler(
                rateRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(rateB.Id), new(WageBasis.Monthly, 6000m)),
                CancellationToken.None
            )
        );

        var compRepo = Substitute.For<ICompensationComponentRepository>();
        var compB = new CompensationComponent
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            Title = "Housing",
            Amount = 500m,
            Currency = "EGP",
            Status = CompensationComponentStatus.Active,
        };
        compRepo.GetByIdAsync(compB.Id, Arg.Any<CancellationToken>()).Returns(compB);
        var encCompB = _enc.Encrypt(compB.Id);
        AssertForbidden(
            await new CreateCompensationComponentCommandHandler(
                compRepo,
                _staffRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(
                    new(
                        encNull,
                        CompensationComponentCategory.Allowance,
                        CompensationComponentFrequency.MonthlyRecurring,
                        "Transport"
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new UpdateCompensationComponentCommandHandler(
                compRepo,
                _enc,
                _uow,
                _ids,
                caller,
                staffRepository: _staffRepo,
                scopeResolver: _branchAResolver
            ).Handle(
                new(
                    encCompB,
                    new(
                        "Transport",
                        null,
                        500m,
                        "EGP",
                        new DateOnly(2026, 1, 1),
                        null,
                        false,
                        false,
                        CompensationComponentStatus.Active
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new CancelCompensationComponentCommandHandler(
                compRepo,
                _enc,
                _uow,
                _ids,
                caller,
                _staffRepo,
                _branchAResolver
            ).Handle(new(encCompB, new("Stop")), CancellationToken.None)
        );
        AssertForbidden(
            await new ReviseCompensationComponentCommandHandler(
                compRepo,
                _enc,
                _uow,
                _ids,
                caller,
                staffRepository: _staffRepo,
                scopeResolver: _branchAResolver
            ).Handle(
                new(encCompB, new(800m, "EGP", new DateOnly(2026, 2, 1))),
                CancellationToken.None
            )
        );
    }

    [Fact]
    public async Task Leaves_Attendance_Schedules_AndShifts_RefuseBranchBAndNullBranchMutations()
    {
        var caller = BranchACaller();
        var encB = _enc.Encrypt(_staffB.Id);
        var encNull = _enc.Encrypt(_staffNull.Id);

        // Leave approvals, rejections, balances, carryover & settlement require strict branch/tenant-wide scope
        var leaveReqRepo = Substitute.For<ILeaveRequestRepository>();
        var leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
        var balRepo = Substitute.For<ILeaveBalanceRepository>();
        var movRepo = Substitute.For<ILeaveBalanceMovementRepository>();
        var leaveB = new LeaveRequest
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            LeaveTypeId = Guid.NewGuid(),
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2026, 6, 2),
            TotalDays = 2m,
            Status = LeaveRequestStatus.Pending,
        };
        leaveReqRepo.GetByIdAsync(leaveB.Id, Arg.Any<CancellationToken>()).Returns(leaveB);
        var encLeaveB = _enc.Encrypt(leaveB.Id);

        AssertForbidden(
            await new ApproveLeaveRequestCommandHandler(
                leaveReqRepo,
                _staffRepo,
                leaveTypeRepo,
                balRepo,
                movRepo,
                _uow,
                caller,
                _enc,
                _ids,
                scopeResolver: _branchAResolver
            ).Handle(new(encLeaveB, new("Approve")), CancellationToken.None)
        );
        AssertForbidden(
            await new RejectLeaveRequestCommandHandler(
                leaveReqRepo,
                _staffRepo,
                leaveTypeRepo,
                _uow,
                caller,
                _enc,
                _ids,
                scopeResolver: _branchAResolver
            ).Handle(new(encLeaveB, new("Reject")), CancellationToken.None)
        );
        AssertForbidden(
            await new AdjustLeaveBalanceCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(encB, 2026, new(1m, "Manual")), CancellationToken.None)
        );
        AssertForbidden(
            await new SetOpeningBalanceCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(encNull, 2026, new(21m, "Opening")), CancellationToken.None)
        );
        AssertForbidden(
            await new CalculateAnnualEntitlementCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                Substitute.For<IStaffPersonalRecordRepository>(),
                Substitute.For<IEgyptAnnualLeaveCalculator>(),
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(encB, 2026, new()), CancellationToken.None)
        );
        AssertForbidden(
            await new ExecuteAnnualLeaveCarryoverCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(new(new(2025, 2026, _enc.Encrypt(_branchB), 15m)), CancellationToken.None)
        );
        AssertForbidden(
            await new ExecuteAnnualLeaveCarryoverCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(new(new(2025, 2026, null, 15m)), CancellationToken.None)
        );
        AssertForbidden(
            await new RecordLeaveSettlementCommandHandler(
                balRepo,
                movRepo,
                _staffRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(new(new(encB, 2026, 2m, "Exit")), CancellationToken.None)
        );

        // Attendance, Corrections, Overtime, Absence, Schedules, Shifts
        var attRepo = Substitute.For<IAttendanceRecordRepository>();
        var attB = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            Date = new DateOnly(2026, 6, 1),
            Status = AttendanceStatus.Present,
        };
        attRepo.GetByIdAsync(attB.Id, Arg.Any<CancellationToken>()).Returns(attB);
        attRepo.GetByIdWithDetailsAsync(attB.Id, Arg.Any<CancellationToken>()).Returns(attB);
        var encAttB = _enc.Encrypt(attB.Id);

        var schedAssignRepo = Substitute.For<IStaffScheduleAssignmentRepository>();
        var shiftRepo = Substitute.For<IShiftTemplateRepository>();
        var workSchedRepo = Substitute.For<IWorkScheduleRepository>();
        var shiftAssignRepo = Substitute.For<IStaffShiftAssignmentRepository>();

        AssertForbidden(
            await new CreateManualAttendancePunchCommandHandler(
                attRepo,
                _staffRepo,
                schedAssignRepo,
                shiftRepo,
                workSchedRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(
                new(new(encB, new DateOnly(2026, 6, 1), DateTimeOffset.UtcNow, null)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new UpdateAttendancePunchCommandHandler(
                attRepo,
                shiftRepo,
                workSchedRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(encAttB, new(DateTimeOffset.UtcNow, null)), CancellationToken.None)
        );
        AssertForbidden(
            await new SubmitAttendanceCorrectionCommandHandler(
                attRepo,
                shiftRepo,
                workSchedRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(encAttB, new(DateTimeOffset.UtcNow, null, "Fix")), CancellationToken.None)
        );
        AssertForbidden(
            await new ApproveOvertimeCommandHandler(
                attRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(encAttB, new(60, "Approved")), CancellationToken.None)
        );
        AssertForbidden(
            await new ConfirmAbsenceCommandHandler(
                _staffRepo,
                attRepo,
                schedAssignRepo,
                shiftAssignRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(new(new(encNull, new DateOnly(2026, 6, 2), "Absent")), CancellationToken.None)
        );

        var schedAssignB = new StaffScheduleAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffB.Id,
            WorkScheduleId = Guid.NewGuid(),
        };
        schedAssignRepo
            .GetByIdAsync(schedAssignB.Id, Arg.Any<CancellationToken>())
            .Returns(schedAssignB);
        var encSchedId = _enc.Encrypt(Guid.NewGuid());
        AssertForbidden(
            await new CreateScheduleAssignmentCommandHandler(
                schedAssignRepo,
                _staffRepo,
                workSchedRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(
                new(new(encB, encSchedId, new DateOnly(2026, 6, 1), null)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new UpdateScheduleAssignmentCommandHandler(
                schedAssignRepo,
                workSchedRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(schedAssignB.Id), new(encSchedId, new DateOnly(2026, 6, 1), null)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeleteScheduleAssignmentCommandHandler(
                schedAssignRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(schedAssignB.Id)), CancellationToken.None)
        );

        var shiftAssignB = new StaffShiftAssignment
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            StaffMemberId = _staffNull.Id,
            ShiftTemplateId = Guid.NewGuid(),
            Date = new DateOnly(2026, 6, 1),
        };
        shiftAssignRepo
            .GetByIdAsync(shiftAssignB.Id, Arg.Any<CancellationToken>())
            .Returns(shiftAssignB);
        var encShiftId = _enc.Encrypt(Guid.NewGuid());
        AssertForbidden(
            await new CreateShiftAssignmentCommandHandler(
                shiftAssignRepo,
                _staffRepo,
                shiftRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(
                new(new(encNull, encShiftId, new DateOnly(2026, 6, 1))),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new UpdateShiftAssignmentCommandHandler(
                shiftAssignRepo,
                shiftRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(shiftAssignB.Id), new(encShiftId)), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteShiftAssignmentCommandHandler(
                shiftAssignRepo,
                _uow,
                caller,
                _enc,
                _staffRepo,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(shiftAssignB.Id)), CancellationToken.None)
        );
    }

    [Fact]
    public async Task Payroll_Holidays_Recruitment_AndTenantCatalogs_RequireProperBranchOrTenantWideScope()
    {
        var caller = BranchACaller();

        // 1. Payroll (all 5 require tenant-wide scope)
        var periodRepo = Substitute.For<IPayrollPeriodRepository>();
        var runRepo = Substitute.For<IPayrollRunRepository>();
        var periodId = Guid.NewGuid();
        var period = new PayrollPeriod
        {
            Id = periodId,
            TenantId = _tenantId,
            Year = 2026,
            Month = 6,
            Status = PayrollPeriodStatus.Open,
        };
        periodRepo.GetByIdAsync(periodId, Arg.Any<CancellationToken>()).Returns(period);
        var runReady = new PayrollRun
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            Status = PayrollRunStatus.ReadyForApproval,
        };
        var runFinal = new PayrollRun
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PayrollPeriodId = periodId,
            Status = PayrollRunStatus.Finalized,
        };
        runRepo.GetByIdAsync(runReady.Id, Arg.Any<CancellationToken>()).Returns(runReady);
        runRepo.GetByIdAsync(runFinal.Id, Arg.Any<CancellationToken>()).Returns(runFinal);

        AssertForbidden(
            await new CreatePayrollPeriodCommandHandler(
                periodRepo,
                _uow,
                _enc,
                Substitute.For<ILogger<CreatePayrollPeriodCommandHandler>>(),
                caller,
                _branchAResolver
            ).Handle(new(new(2026, 6)), CancellationToken.None)
        );
        AssertForbidden(
            await new GenerateDraftPayrollRunCommandHandler(
                periodRepo,
                runRepo,
                _staffRepo,
                Substitute.For<ICompensationRecordRepository>(),
                Substitute.For<ICompensationComponentRepository>(),
                Substitute.For<IAttendanceRecordRepository>(),
                Substitute.For<IGrossEarningsCalculator>(),
                Substitute.For<IEgyptianStatutoryCalculator>(),
                Substitute.For<IStaffPersonalRecordRepository>(),
                _enc,
                _uow,
                Substitute.For<ILogger<GenerateDraftPayrollRunCommandHandler>>(),
                caller,
                _branchAResolver
            ).Handle(new(new(_enc.Encrypt(periodId))), CancellationToken.None)
        );
        AssertForbidden(
            await new RecalculateDraftPayrollRunCommandHandler(
                periodRepo,
                runRepo,
                _staffRepo,
                Substitute.For<ICompensationRecordRepository>(),
                Substitute.For<ICompensationComponentRepository>(),
                Substitute.For<IAttendanceRecordRepository>(),
                Substitute.For<IGrossEarningsCalculator>(),
                Substitute.For<IEgyptianStatutoryCalculator>(),
                Substitute.For<IStaffPersonalRecordRepository>(),
                _enc,
                _uow,
                Substitute.For<ILogger<RecalculateDraftPayrollRunCommandHandler>>(),
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(runReady.Id), new()), CancellationToken.None)
        );
        AssertForbidden(
            await new FinalizePayrollRunCommandHandler(
                runRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(runReady.Id), new()), CancellationToken.None)
        );
        AssertForbidden(
            await new RecordPayrollPaymentReferenceCommandHandler(
                runRepo,
                _uow,
                caller,
                _enc,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(runFinal.Id), new("PAY-1", "BankTransfer")),
                CancellationToken.None
            )
        );

        // 2. PublicHoliday (Branch B refused; null BranchId requires tenant-wide scope)
        var holRepo = Substitute.For<IPublicHolidayRepository>();
        var holB = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = _branchB,
            Date = new DateOnly(2026, 7, 23),
            NameEn = "H",
            NameAr = "ع",
        };
        var holGlobal = new PublicHoliday
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            BranchId = null,
            Date = new DateOnly(2026, 1, 7),
            NameEn = "G",
            NameAr = "ع",
        };
        holRepo.GetByIdAsync(holB.Id, Arg.Any<CancellationToken>()).Returns(holB);
        holRepo.GetByIdAsync(holGlobal.Id, Arg.Any<CancellationToken>()).Returns(holGlobal);

        AssertForbidden(
            await new CreatePublicHolidayCommandHandler(
                holRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(new("H", "ع", new DateOnly(2026, 7, 23), _enc.Encrypt(_branchB))),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new CreatePublicHolidayCommandHandler(
                holRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(new("G", "ع", new DateOnly(2026, 1, 7), null)), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdatePublicHolidayCommandHandler(
                holRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(
                    _enc.Encrypt(holB.Id),
                    new("H", "ع", new DateOnly(2026, 7, 23), _enc.Encrypt(_branchA), true)
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeletePublicHolidayCommandHandler(
                holRepo,
                _uow,
                _enc,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(holGlobal.Id)), CancellationToken.None)
        );

        // 3. Recruitment (Candidate, Document, Interview, Convert source+target)
        var candRepo = Substitute.For<ICandidateRepository>();
        var docBId = Guid.NewGuid();
        var intBId = Guid.NewGuid();
        var candB = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IntendedBranchId = _branchB,
            Status = CandidateStatus.Accepted,
            Documents =
            [
                new CandidateDocument
                {
                    Id = docBId,
                    TenantId = _tenantId,
                    FileName = "cv.pdf",
                    DocumentMediaId = "m",
                },
            ],
            Interviews =
            [
                new CandidateInterview
                {
                    Id = intBId,
                    TenantId = _tenantId,
                    ScheduledStartUtc = DateTime.UtcNow,
                    ScheduledEndUtc = DateTime.UtcNow.AddHours(1),
                    Status = InterviewStatus.Scheduled,
                },
            ],
        };
        var candA = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            IntendedBranchId = _branchA,
            Status = CandidateStatus.Accepted,
        };
        candRepo.GetByIdAsync(candB.Id, Arg.Any<CancellationToken>()).Returns(candB);
        candRepo.GetDetailedByIdAsync(candB.Id, Arg.Any<CancellationToken>()).Returns(candB);
        candRepo.GetByIdAsync(candA.Id, Arg.Any<CancellationToken>()).Returns(candA);
        candRepo.GetDetailedByIdAsync(candA.Id, Arg.Any<CancellationToken>()).Returns(candA);
        var encCandB = _enc.Encrypt(candB.Id);

        AssertForbidden(
            await new CreateCandidateCommandHandler(
                candRepo,
                _enc,
                _uow,
                _branchReader,
                _deptReader,
                _jobDefRepo,
                _jobGradeRepo,
                _l,
                caller,
                _branchAResolver
            ).Handle(new("N", IntendedBranchId: _enc.Encrypt(_branchB)), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateCandidateCommandHandler(
                candRepo,
                _enc,
                _uow,
                _branchReader,
                _deptReader,
                _jobDefRepo,
                _jobGradeRepo,
                _l,
                caller,
                _branchAResolver
            ).Handle(
                new(encCandB, "N", IntendedBranchId: _enc.Encrypt(_branchA)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new ChangeCandidateStatusCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                scopeResolver: _branchAResolver
            ).Handle(new(encCandB, CandidateStatus.Accepted), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteCandidateCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(new(encCandB), CancellationToken.None)
        );
        AssertForbidden(
            await new UploadCandidateDocumentCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                scopeResolver: _branchAResolver
            ).Handle(new(encCandB, Stream.Null, "cv.pdf", 10), CancellationToken.None)
        );
        AssertForbidden(
            await new CreateCandidateDocumentDownloadSessionCommandHandler(
                candRepo,
                _enc,
                Substitute.For<IDownloadService>(),
                _l,
                caller,
                _branchAResolver
            ).Handle(new(encCandB, _enc.Encrypt(docBId)), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteCandidateDocumentCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(new(encCandB, _enc.Encrypt(docBId)), CancellationToken.None)
        );
        AssertForbidden(
            await new ScheduleCandidateInterviewCommandHandler(
                candRepo,
                _staffRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(
                new(encCandB, InterviewType.HR, DateTime.UtcNow, DateTime.UtcNow.AddHours(1)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new RescheduleCandidateInterviewCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(
                new(encCandB, _enc.Encrypt(intBId), DateTime.UtcNow, DateTime.UtcNow.AddHours(1)),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new CancelCandidateInterviewCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(new(encCandB, _enc.Encrypt(intBId)), CancellationToken.None)
        );
        AssertForbidden(
            await new EvaluateCandidateInterviewCommandHandler(
                candRepo,
                _enc,
                _uow,
                _l,
                caller,
                _branchAResolver
            ).Handle(
                new(encCandB, _enc.Encrypt(intBId), 4, InterviewRecommendation.Hire),
                CancellationToken.None
            )
        );
        var convertHandler = new ConvertCandidateToEmployeeCommandHandler(
            candRepo,
            Substitute.For<IStaffMemberCreationService>(),
            _enc,
            _uow,
            _l,
            caller,
            _branchAResolver
        );
        AssertForbidden(await convertHandler.Handle(new(encCandB), CancellationToken.None));
        AssertForbidden(
            await convertHandler.Handle(
                new(_enc.Encrypt(candA.Id), HomeBranchId: _enc.Encrypt(_branchB)),
                CancellationToken.None
            )
        );

        // 4. Tenant-wide HR Catalogs require HasTenantWideScopeAsync
        var jobDef = new JobDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "JD",
            Title = "J",
        };
        _jobDefRepo.GetByIdAsync(jobDef.Id, Arg.Any<CancellationToken>()).Returns(jobDef);
        AssertForbidden(
            await new CreateJobDefinitionCommandHandler(
                _jobDefRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new("JD", "J"), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateJobDefinitionCommandHandler(
                _jobDefRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(jobDef.Id), "JD", "J2"), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteJobDefinitionCommandHandler(
                _jobDefRepo,
                _staffRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(jobDef.Id)), CancellationToken.None)
        );

        var jobGrade = new JobGrade
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "JG",
            Label = "G",
        };
        _jobGradeRepo.GetByIdAsync(jobGrade.Id, Arg.Any<CancellationToken>()).Returns(jobGrade);
        AssertForbidden(
            await new CreateJobGradeCommandHandler(
                _jobGradeRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new("JG", "G"), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateJobGradeCommandHandler(
                _jobGradeRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(jobGrade.Id), "JG", "G2"), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteJobGradeCommandHandler(
                _jobGradeRepo,
                _staffRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(jobGrade.Id)), CancellationToken.None)
        );

        var workRepo = Substitute.For<IWorkScheduleRepository>();
        var ws = new WorkSchedule
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "WS",
            Name = "W",
        };
        workRepo.GetByIdAsync(ws.Id, Arg.Any<CancellationToken>()).Returns(ws);
        workRepo.GetByIdWithDaysAsync(ws.Id, Arg.Any<CancellationToken>()).Returns(ws);
        AssertForbidden(
            await new CreateWorkScheduleCommandHandler(
                workRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new("WS", "W", null, 15, 15, []), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateWorkScheduleCommandHandler(
                workRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(ws.Id), "W2", null, true, 15, 15, []), CancellationToken.None)
        );
        AssertForbidden(
            await new DeleteWorkScheduleCommandHandler(
                workRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(ws.Id)), CancellationToken.None)
        );

        var shiftRepo = Substitute.For<IShiftTemplateRepository>();
        var st = new ShiftTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "ST",
            Name = "S",
        };
        shiftRepo.GetByIdAsync(st.Id, Arg.Any<CancellationToken>()).Returns(st);
        AssertForbidden(
            await new CreateShiftTemplateCommandHandler(
                shiftRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new("ST", "S", null, "08:00", "16:00", 0), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateShiftTemplateCommandHandler(
                shiftRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(
                new(_enc.Encrypt(st.Id), "S2", null, "08:00", "16:00", 0, 15, 15),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new DeleteShiftTemplateCommandHandler(
                shiftRepo,
                _enc,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(_enc.Encrypt(st.Id)), CancellationToken.None)
        );

        var leaveTypeRepo = Substitute.For<ILeaveTypeRepository>();
        var lt = new LeaveType
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            Code = "LT",
            NameEn = "L",
            NameAr = "ل",
            Category = LeaveCategory.Annual,
        };
        leaveTypeRepo.GetByIdAsync(lt.Id, Arg.Any<CancellationToken>()).Returns(lt);
        AssertForbidden(
            await new CreateLeaveTypeCommandHandler(
                leaveTypeRepo,
                _uow,
                _ids,
                caller,
                _branchAResolver
            ).Handle(new(new("L", "ل", "LT", LeaveCategory.Annual)), CancellationToken.None)
        );
        AssertForbidden(
            await new UpdateLeaveTypeCommandHandler(
                leaveTypeRepo,
                _uow,
                _enc,
                _ids,
                caller,
                _branchAResolver
            ).Handle(
                new(
                    _enc.Encrypt(lt.Id),
                    new(
                        "L2",
                        "ل",
                        "LT",
                        LeaveCategory.Annual,
                        true,
                        null,
                        null,
                        false,
                        true,
                        true,
                        null
                    )
                ),
                CancellationToken.None
            )
        );
        AssertForbidden(
            await new SeedDefaultLeaveTypesCommandHandler(
                leaveTypeRepo,
                _uow,
                caller,
                _branchAResolver
            ).Handle(new(), CancellationToken.None)
        );
    }
}
