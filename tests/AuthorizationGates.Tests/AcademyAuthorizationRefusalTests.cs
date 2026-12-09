using Academy.Application.Abstractions;
using Academy.Application.Commands;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal tests for Academy external commercial settlement confirmation.
/// </summary>
public sealed class AcademyAuthorizationRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid BranchA = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    [AuthorizationRefusal(
        typeof(ConfirmEnrollmentExternalSettlementCommandHandler),
        "Operational branch scope resolver refuses external settlement confirmation for unauthorized branch callers"
    )]
    public async Task ConfirmEnrollmentExternalSettlement_WhenBranchUnauthorized_ShouldRefuseForbidden()
    {
        var enrollmentId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithId(Guid.NewGuid())
            .WithPermissions("academy-enrollments.update");

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var unitOfWork = Substitute.For<IAcademyUnitOfWork>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var clock = Substitute.For<IDateTimeProvider>();

        enrollmentRepo
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(
                new AcademyEnrollment
                {
                    Id = enrollmentId,
                    TenantId = TenantA,
                    AthleteId = athleteId,
                    OfferingId = offeringId,
                    SettlementMode = CommercialSettlementMode.ExternalSettlement,
                    ExternalSettlementStatus = ExternalSettlementStatus.PendingExternalReference,
                }
            );
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = TenantA,
                    BranchId = BranchA,
                    NameEn = "Offering",
                    NameAr = "عرض",
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                TenantA,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new ConfirmEnrollmentExternalSettlementCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            caller,
            scopeResolver,
            clock
        );

        var result = await handler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(enrollmentId, "EXT-ACAD-001"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ConfirmEnrollmentExternalSettlementCommandHandler),
        "SystemProtectedAdmin authenticated via PAT must still obey operational branch scope"
    )]
    public async Task ConfirmEnrollmentExternalSettlement_WhenSystemAdminUsesPatAndBranchDenied_ShouldRefuseForbidden()
    {
        var enrollmentId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var athleteId = Guid.NewGuid();
        var switchedTenantId = Guid.NewGuid();

        var patCaller = Substitute.For<ICurrentUser>();
        patCaller.Id.Returns(Guid.NewGuid());
        patCaller.TenantId.Returns(TenantA);
        patCaller.EffectiveTenantId.Returns(switchedTenantId);
        patCaller.CanAccessTenant(switchedTenantId).Returns(true);
        patCaller.IsAuthenticated.Returns(true);
        patCaller.IsSystemProtectedAdmin.Returns(true);
        patCaller.IsPersonalAccessToken.Returns(true);
        patCaller.HasPermission("academy-enrollments.update").Returns(true);

        var enrollmentRepo = Substitute.For<IAcademyRepository<AcademyEnrollment>>();
        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        var offeringRepo = Substitute.For<IAcademyRepository<ProgramOffering>>();
        var unitOfWork = Substitute.For<IAcademyUnitOfWork>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var clock = Substitute.For<IDateTimeProvider>();

        enrollmentRepo
            .GetByIdAsync(enrollmentId, Arg.Any<CancellationToken>())
            .Returns(
                new AcademyEnrollment
                {
                    Id = enrollmentId,
                    TenantId = switchedTenantId,
                    AthleteId = athleteId,
                    OfferingId = offeringId,
                    SettlementMode = CommercialSettlementMode.ExternalSettlement,
                    ExternalSettlementStatus = ExternalSettlementStatus.PendingExternalReference,
                }
            );
        offeringRepo
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ProgramOffering
                {
                    Id = offeringId,
                    TenantId = switchedTenantId,
                    BranchId = BranchA,
                    NameEn = "Offering",
                    NameAr = "عرض",
                }
            );
        scopeResolver
            .CanAccessBranchAsync(
                switchedTenantId,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var handler = new ConfirmEnrollmentExternalSettlementCommandHandler(
            enrollmentRepo,
            athleteRepo,
            offeringRepo,
            unitOfWork,
            patCaller,
            scopeResolver,
            clock
        );

        var result = await handler.Handle(
            new ConfirmEnrollmentExternalSettlementCommand(enrollmentId, "EXT-PAT-001"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await scopeResolver
            .Received(1)
            .CanAccessBranchAsync(
                switchedTenantId,
                BranchA,
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            );
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
