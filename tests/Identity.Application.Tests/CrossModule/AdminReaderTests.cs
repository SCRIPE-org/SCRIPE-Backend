using AwesomeAssertions;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.CrossModule;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.CrossModule;

public sealed class AdminReaderTests
{
    private readonly IAdminRepository _repository = Substitute.For<IAdminRepository>();
    private readonly AdminReader _reader;

    public AdminReaderTests()
    {
        _reader = new AdminReader(_repository);
    }

    [Fact]
    public async Task GetByIdAsync_MatchingTenant_ReturnsSummary()
    {
        var tenantId = Guid.NewGuid();
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Username = "admin1",
            Email = "admin1@example.com",
        };
        _repository.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var result = await _reader.GetByIdAsync(tenantId, admin.Id, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.AdminId.Should().Be(admin.Id);
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.Username.Should().Be("admin1");
        result.Value.Email.Should().Be("admin1@example.com");
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentAdmin_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        _repository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns((Admin?)null);

        var result = await _reader.GetByIdAsync(tenantId, adminId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_AdminBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var foreignAdmin = new Admin
        {
            Id = adminId,
            TenantId = foreignTenantId,
            Username = "foreign-admin",
            Email = "foreign@example.com",
        };
        _repository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(foreignAdmin);
        _repository.GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>()).Returns((Admin?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            adminId,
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
                "a foreign admin and a non-existent one must be enumeration-safe: identical to the caller"
            );
    }

    [Fact]
    public async Task GetByIdAsync_SystemAdminWithNoTenant_ReturnsNotFound()
    {
        // A system admin (TenantId null) can never match a caller-supplied concrete
        // tenantId, so it is never resolvable through this tenant-scoped reader.
        var callerTenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var systemAdmin = new Admin
        {
            Id = adminId,
            TenantId = null,
            Username = "system-admin",
            Email = "system@example.com",
            IsSuperAdmin = true,
        };
        _repository.GetByIdAsync(adminId, Arg.Any<CancellationToken>()).Returns(systemAdmin);

        var result = await _reader.GetByIdAsync(callerTenantId, adminId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
