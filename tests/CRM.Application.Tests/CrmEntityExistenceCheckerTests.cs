using Core.Application.Abstractions;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

public class CrmEntityExistenceCheckerTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy =
        Substitute.For<ICrmRecordVisibilityPolicy>();
    private readonly ICrmLeadRepository _leadRepository = Substitute.For<ICrmLeadRepository>();
    private readonly ICrmOpportunityRepository _opportunityRepository =
        Substitute.For<ICrmOpportunityRepository>();
    private readonly ICrmAccountContactRefRepository _accountRepository =
        Substitute.For<ICrmAccountContactRefRepository>();
    private readonly ICrmPersonContactRefRepository _contactRepository =
        Substitute.For<ICrmPersonContactRefRepository>();
    private readonly CrmEntityExistenceChecker _checker;

    public CrmEntityExistenceCheckerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.Id.Returns(Guid.NewGuid());
        _checker = new CrmEntityExistenceChecker(
            _currentUser,
            _visibilityPolicy,
            _leadRepository,
            _opportunityRepository,
            _accountRepository,
            _contactRepository
        );
    }

    [Fact]
    public void HandledKeys_ShouldContainExactlyFourCrmEntityTypes()
    {
        // Assert
        _checker
            .HandledKeys.Should()
            .BeEquivalentTo(new[] { "crm.lead", "crm.account", "crm.contact", "crm.opportunity" });
    }

    [Fact]
    public async Task ExistsAsync_ShouldReturnFalse_ForUnknownEntityTypeKey()
    {
        // Act
        var result = await _checker.ExistsAsync(
            "unknown.entity",
            Guid.NewGuid(),
            Guid.NewGuid(),
            CancellationToken.None
        );

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_ShouldReturnFalse_WhenTenantIdIsNullAndCurrentUserHasNoTenant()
    {
        // Arrange
        _currentUser.TenantId.Returns((Guid?)null);

        // Act
        var result = await _checker.ExistsAsync(
            "crm.lead",
            Guid.NewGuid(),
            null,
            CancellationToken.None
        );

        // Assert: Fail closed when tenant context is missing
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_ShouldReturnFalse_WhenTenantIdIsEmptyGuid()
    {
        // Act
        var result = await _checker.ExistsAsync(
            "crm.lead",
            Guid.NewGuid(),
            Guid.Empty,
            CancellationToken.None
        );

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsBatchAsync_ShouldReturnEmptySet_WhenInputIdsEmpty()
    {
        // Act
        var result = await _checker.ExistsBatchAsync(
            "crm.lead",
            [],
            Guid.NewGuid(),
            CancellationToken.None
        );

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task ExistsAsync_WhenLeadExistsAndIsVisible_ShouldReturnTrue()
    {
        // Arrange
        var tenantId = _currentUser.TenantId!.Value;
        var leadId = Guid.NewGuid();
        var lead = new CRM.Domain.Entities.CrmLead { Id = leadId, TenantId = tenantId };
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _visibilityPolicy
            .CanViewRecordAsync(
                lead,
                tenantId,
                _currentUser.Id!.Value,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CRM.Domain.Enums.CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        // Act
        var result = await _checker.ExistsAsync(
            "crm.lead",
            leadId,
            tenantId,
            CancellationToken.None
        );

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_WhenLeadDoesNotExist_ShouldReturnFalse()
    {
        // Arrange
        var tenantId = _currentUser.TenantId!.Value;
        var leadId = Guid.NewGuid();
        _leadRepository
            .GetByIdAsync(leadId, Arg.Any<CancellationToken>())
            .Returns((CRM.Domain.Entities.CrmLead?)null);

        // Act
        var result = await _checker.ExistsAsync(
            "crm.lead",
            leadId,
            tenantId,
            CancellationToken.None
        );

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_WhenLeadExistsButNotVisible_ShouldReturnFalse()
    {
        // Arrange
        var tenantId = _currentUser.TenantId!.Value;
        var leadId = Guid.NewGuid();
        var lead = new CRM.Domain.Entities.CrmLead { Id = leadId, TenantId = tenantId };
        _leadRepository.GetByIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(lead);
        _visibilityPolicy
            .CanViewRecordAsync(
                lead,
                tenantId,
                _currentUser.Id!.Value,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                CRM.Domain.Enums.CrmGrantEntityType.Lead,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        // Act
        var result = await _checker.ExistsAsync(
            "crm.lead",
            leadId,
            tenantId,
            CancellationToken.None
        );

        // Assert
        result.Should().BeFalse();
    }
}
