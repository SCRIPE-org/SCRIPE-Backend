using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Academy.Application.Queries;
using Academy.Domain.Entities;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using NSubstitute;

namespace Academy.Application.Tests.Athletes;

/// <summary>
/// Verifies allowlisted server-side sorting, tie-breaking, and unknown-key fallback for
/// <see cref="GetAthletesQueryHandler"/>.
/// </summary>
public sealed class AcademyAthletesSortingTests
{
    [Fact]
    public async Task GetAthletes_SupportsAscDescTieBreakAndInvalidFallback()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(true);

        var idLow = new Guid("00000000-0000-0000-0000-000000000001");
        var idHigh = new Guid("00000000-0000-0000-0000-000000000002");
        var idThird = new Guid("00000000-0000-0000-0000-000000000003");

        var athletes = new List<AcademyAthlete>
        {
            new()
            {
                Id = idHigh,
                TenantId = tenantId,
                PrimaryBranchId = branchId,
                MembershipNumber = "ATH-002",
                FirstNameEn = "Ziad",
                LastNameEn = "Hassan",
                FirstNameAr = "زياد",
                LastNameAr = "حسن",
                DateOfBirth = new DateOnly(2012, 3, 1),
                IntakeDate = new DateOnly(2025, 1, 15),
                Status = "Active",
            },
            new()
            {
                Id = idLow,
                TenantId = tenantId,
                PrimaryBranchId = branchId,
                MembershipNumber = "ATH-001",
                FirstNameEn = "Ziad",
                LastNameEn = "Hassan",
                FirstNameAr = "زياد",
                LastNameAr = "حسن",
                DateOfBirth = new DateOnly(2002, 7, 10),
                IntakeDate = new DateOnly(2024, 9, 1),
                Status = "Paused",
            },
            new()
            {
                Id = idThird,
                TenantId = tenantId,
                PrimaryBranchId = branchId,
                MembershipNumber = "ATH-003",
                FirstNameEn = "Adam",
                LastNameEn = "Nabil",
                FirstNameAr = "آدم",
                LastNameAr = "نبيل",
                DateOfBirth = new DateOnly(2014, 11, 20),
                IntakeDate = new DateOnly(2026, 2, 1),
                Status = "Active",
            },
        };

        var athleteRepo = Substitute.For<IAcademyRepository<AcademyAthlete>>();
        athleteRepo
            .FindAsync(
                Arg.Any<Expression<Func<AcademyAthlete, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(athletes);

        var handler = new GetAthletesQueryHandler(
            athleteRepo,
            AcademyTestDoubles.DefaultSportsContract(),
            currentUser,
            Substitute.For<IAcademyRepository<AcademyEnrollment>>(),
            Substitute.For<IAcademyRepository<ProgramOffering>>(),
            Substitute.For<IAcademyRepository<AcademyProgram>>(),
            AcademyTestDoubles.AllowAllBranches(),
            AcademyTestDoubles.UnrestrictedScopeGuard(),
            Substitute.For<IAcademyRepository<GroupMembership>>()
        );

        var ascFirstName = await handler.Handle(
            new GetAthletesQuery(SortBy: "firstNameEn", SortDirection: "asc"),
            CancellationToken.None
        );
        ascFirstName.IsSuccess.Should().BeTrue();
        ascFirstName.Value.Select(x => x.Id).Should().ContainInOrder(idThird, idLow, idHigh);

        var descFirstName = await handler.Handle(
            new GetAthletesQuery(SortBy: "firstNameEn", SortDirection: "DESC"),
            CancellationToken.None
        );
        descFirstName.IsSuccess.Should().BeTrue();
        descFirstName.Value.Select(x => x.Id).Should().ContainInOrder(idLow, idHigh, idThird);

        var ascDob = await handler.Handle(
            new GetAthletesQuery(SortBy: "dateOfBirth", SortDirection: "asc"),
            CancellationToken.None
        );
        ascDob.IsSuccess.Should().BeTrue();
        ascDob
            .Value.Select(x => x.MembershipNumber)
            .Should()
            .ContainInOrder("ATH-001", "ATH-002", "ATH-003");

        var fallback = await handler.Handle(
            new GetAthletesQuery(SortBy: "notARealColumn", SortDirection: "desc"),
            CancellationToken.None
        );
        fallback.IsSuccess.Should().BeTrue();
        fallback
            .Value.Select(x => x.MembershipNumber)
            .Should()
            .ContainInOrder("ATH-001", "ATH-002", "ATH-003");
    }
}
