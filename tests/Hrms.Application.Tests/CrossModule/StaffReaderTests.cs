using AwesomeAssertions;
using Core.Application.Localization;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using Hrms.Infrastructure.CrossModule;
using NSubstitute;
using Xunit;

namespace Hrms.Application.Tests.CrossModule;

public sealed class StaffReaderTests
{
    private readonly IStaffMemberRepository _repository = Substitute.For<IStaffMemberRepository>();
    private readonly StaffReader _reader;

    public StaffReaderTests()
    {
        _reader = new StaffReader(_repository);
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
