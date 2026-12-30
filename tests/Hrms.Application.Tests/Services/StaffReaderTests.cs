using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.Services;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.Services;

public sealed class StaffReaderTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly IUserReader _userReader = Substitute.For<IUserReader>();
    private readonly StaffReader _reader;

    public StaffReaderTests()
    {
        _reader = new StaffReader(_repository, _userReader);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummaryWithComposedFullName()
    {
        var tenantId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Sara",
            LastName = "Nasser",
            Email = "sara@example.com",
            IsActive = true,
        };
        _repository.GetByIdAsync(staff.Id, Arg.Any<CancellationToken>()).Returns(staff);

        var result = await _reader.GetByIdAsync(tenantId, staff.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.StaffId.Should().Be(staff.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.FullName.Should().Be("Sara Nasser");
        result.Value.Email.Should().Be("sara@example.com");
        result.Value.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetByIdAsync_UnverifiedOperationalLink_ReturnsStaffWithoutLinkedUser()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            IdentityUserId = userId,
            FirstName = "Staff",
            LastName = "Member",
        };
        _repository.GetByIdAsync(staff.Id, Arg.Any<CancellationToken>()).Returns(staff);
        _userReader
            .GetUnambiguousOperationalUserIdsAsync(
                tenantId,
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(userId)),
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlySet<Guid>)new HashSet<Guid>());

        var result = await _reader.GetByIdAsync(tenantId, staff.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value.StaffId.Should().Be(staff.Id);
        result.Value.IdentityUserId.Should().BeNull();
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentStaff_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        _repository.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns((StaffMember?)null);

        var result = await _reader.GetByIdAsync(tenantId, staffId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_StaffBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var foreignStaff = new StaffMember
        {
            Id = staffId,
            TenantId = foreignTenantId,
            FirstName = "Foreign",
            LastName = "Staff",
        };
        _repository.GetByIdAsync(staffId, Arg.Any<CancellationToken>()).Returns(foreignStaff);
        _repository
            .GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>())
            .Returns((StaffMember?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            staffId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult
            .Error.Should()
            .Be(
                absentResult.Error,
                "a foreign staff member and a non-existent one must be enumeration-safe: identical to the caller"
            );
    }
}
