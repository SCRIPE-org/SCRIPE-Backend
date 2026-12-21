using AstraFlow.Mapper;
using AstraFlow.Testing;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Services;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Application.Queries;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Hrms.Application.Tests;

/// <summary>
/// Encrypted-id boundary regression coverage for Hrms (recovery Batch 2).
/// Same defect class as Media/Identity/OrganizationCore/PartyKernel: every id-taking
/// handler calls the THROWING <see cref="IIdEncryptionService.Decrypt"/> on the entity's
/// OWN id (request.Id), so malformed/tampered/stale input produces an uncontrolled HTTP
/// 500 instead of the typed NotFound the handler already intends. Uses the REAL
/// <see cref="IdEncryptionService"/>.
///
/// NOTE: this covers ONLY the request.Id decode boundary -- these tests always supply an
/// invalid request.Id, which short-circuits the handler before it ever reaches the
/// StaffMemberId reassignment check, so the placeholder "staff-encrypted-id"/
/// "org-unit-encrypted-id" literals below are never actually decrypted here. StaffMemberId
/// reassignment validation (F-18) is now fixed and covered separately per-entity in
/// Commands/Create*CommandHandlerTests.cs and Commands/Update*CommandHandlerTests.cs
/// (decrypt + IStaffReader existence/tenant check). OrganizationUnitId (StaffAssignment
/// only) remains unvalidated -- no OrganizationUnit reader exists anywhere in the codebase
/// yet; see CreateStaffAssignmentCommandHandler's NOTE for the full rationale.
/// Contract: reports/system-recovery/SCRIPE_Encrypted_Id_Safe_Decode_Contract.md case A/C.
/// </summary>
public sealed class HrmsMalformedIdTests
{
    private readonly IIdEncryptionService _realIdEncryption = new IdEncryptionService(
        Options.Create(new IdEncryptionOptions())
    );

    public static TheoryData<string> BadIds() =>
        new() { "not-a-valid-encrypted-payload!!", "undefined", "", "AAAA" };

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer["entity.invalidId", Arg.Any<object>()].Returns("Invalid id");
        return localizer;
    }

    // ---- StaffMember ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetStaffMemberById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetStaffMemberByIdQueryHandler(
            Substitute.For<IStaffMemberRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetStaffMemberByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetStaffMemberByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateStaffMember_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateStaffMemberCommandHandler(
            Substitute.For<IStaffMemberRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IAdminReader>(),
            Substitute.For<ICustomerAccountReader>(),
            Substitute.For<IBranchReader>(),
            Substitute.For<IDepartmentReader>(),
            Substitute.For<IJobDefinitionRepository>(),
            Substitute.For<IJobGradeRepository>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateStaffMemberCommand(
            badId,
            null,
            "First",
            "Last",
            null,
            JobTitle: null,
            IsActive: true
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteStaffMember_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteStaffMemberCommandHandler(
            Substitute.For<IStaffMemberRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteStaffMemberCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteStaffMemberCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Certification ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetCertificationById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetCertificationByIdQueryHandler(
            Substitute.For<ICertificationRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetCertificationByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetCertificationByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateCertification_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateCertificationCommandHandler(
            Substitute.For<ICertificationRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateCertificationCommand(
            badId,
            "staff-encrypted-id",
            "Name",
            null,
            DateTime.UtcNow,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteCertification_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteCertificationCommandHandler(
            Substitute.For<ICertificationRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteCertificationCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteCertificationCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- EmploymentRecord ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetEmploymentRecordById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetEmploymentRecordByIdQueryHandler(
            Substitute.For<IEmploymentRecordRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetEmploymentRecordByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetEmploymentRecordByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateEmploymentRecord_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateEmploymentRecordCommandHandler(
            Substitute.For<IEmploymentRecordRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateEmploymentRecordCommand(
            badId,
            "staff-encrypted-id",
            "FullTime",
            DateTime.UtcNow,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteEmploymentRecord_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteEmploymentRecordCommandHandler(
            Substitute.For<IEmploymentRecordRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteEmploymentRecordCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteEmploymentRecordCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- Qualification ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetQualificationById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetQualificationByIdQueryHandler(
            Substitute.For<IQualificationRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetQualificationByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetQualificationByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateQualification_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateQualificationCommandHandler(
            Substitute.For<IQualificationRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateQualificationCommand(
            badId,
            "staff-encrypted-id",
            "Title",
            null,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteQualification_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteQualificationCommandHandler(
            Substitute.For<IQualificationRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteQualificationCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteQualificationCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- StaffAssignment ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetStaffAssignmentById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetStaffAssignmentByIdQueryHandler(
            Substitute.For<IStaffAssignmentRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetStaffAssignmentByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetStaffAssignmentByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateStaffAssignment_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateStaffAssignmentCommandHandler(
            Substitute.For<IStaffAssignmentRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IEntityExistenceRegistry>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateStaffAssignmentCommand(
            badId,
            "staff-encrypted-id",
            "org-unit-encrypted-id",
            "Primary",
            DateTime.UtcNow,
            null
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteStaffAssignment_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteStaffAssignmentCommandHandler(
            Substitute.For<IStaffAssignmentRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteStaffAssignmentCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteStaffAssignmentCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- StaffAvailability ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetStaffAvailabilityById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetStaffAvailabilityByIdQueryHandler(
            Substitute.For<IStaffAvailabilityRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetStaffAvailabilityByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetStaffAvailabilityByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateStaffAvailability_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateStaffAvailabilityCommandHandler(
            Substitute.For<IStaffAvailabilityRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateStaffAvailabilityCommand(
            badId,
            "staff-encrypted-id",
            1,
            "09:00",
            "17:00",
            true
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteStaffAvailability_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteStaffAvailabilityCommandHandler(
            Substitute.For<IStaffAvailabilityRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteStaffAvailabilityCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteStaffAvailabilityCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ---- StaffCompetency ----

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task GetStaffCompetencyById_ReturnsInvalidId_NotThrow(string badId)
    {
        var handler = new GetStaffCompetencyByIdQueryHandler(
            Substitute.For<IStaffCompetencyRepository>(),
            _realIdEncryption,
            new SecureIdMapper(new TestSecureIdCodec()),
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new GetStaffCompetencyByIdQuery(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new GetStaffCompetencyByIdQuery(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task UpdateStaffCompetency_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new UpdateStaffCompetencyCommandHandler(
            Substitute.For<IStaffCompetencyRepository>(),
            _realIdEncryption,
            unitOfWork,
            Substitute.For<IStaffReader>(),
            Localizer(),
            Substitute.For<ICurrentUser>()
        );
        var command = new UpdateStaffCompetencyCommand(
            badId,
            "staff-encrypted-id",
            "Coaching",
            "Advanced"
        );

        var act = async () => await handler.Handle(command, CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(command, CancellationToken.None);
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [MemberData(nameof(BadIds))]
    public async Task DeleteStaffCompetency_ReturnsInvalidId_AndDoesNotMutate(string badId)
    {
        var unitOfWork = Substitute.For<IHrmsUnitOfWork>();
        var handler = new DeleteStaffCompetencyCommandHandler(
            Substitute.For<IStaffCompetencyRepository>(),
            _realIdEncryption,
            unitOfWork,
            Localizer()
        );

        var act = async () =>
            await handler.Handle(new DeleteStaffCompetencyCommand(badId), CancellationToken.None);
        await act.Should().NotThrowAsync();
        var result = await handler.Handle(
            new DeleteStaffCompetencyCommand(badId),
            CancellationToken.None
        );
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
