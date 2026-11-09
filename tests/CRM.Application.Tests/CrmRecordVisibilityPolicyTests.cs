using System.Linq.Expressions;
using CRM.Application.Authorization;
using CRM.Application.Tests.TestDoubles;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Services;
using Xunit;
using FluentAssertions = AwesomeAssertions;

namespace CRM.Application.Tests;

public class CrmRecordVisibilityPolicyTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _callerUserId = Guid.NewGuid();
    private readonly Guid _callerTeamId = Guid.NewGuid();
    private readonly CrmRecordVisibilityPolicy _policy;

    public CrmRecordVisibilityPolicyTests()
    {
        // For synchronous predicate and visibility logic, dbContext is not invoked
        _policy = new CrmRecordVisibilityPolicy(null!);
    }

    [Fact]
    public void IsVisible_ShouldReturnTrue_WhenCallerIsRecordOwner()
    {
        // Arrange
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = _callerUserId,
        };

        // Act
        var result = _policy.IsVisible(record, _tenantId, _callerUserId, [], CrmActiveGrants.Empty);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsVisible_ShouldReturnTrue_WhenCallerBelongsToAssignedTeam()
    {
        // Arrange
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = Guid.NewGuid(),
            OwnerTeamId = _callerTeamId,
        };

        // Act
        var result = _policy.IsVisible(
            record,
            _tenantId,
            _callerUserId,
            [_callerTeamId],
            CrmActiveGrants.Empty
        );

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsVisible_ShouldReturnTrue_WhenActiveManagerTeamGrantMatches()
    {
        // Arrange
        var targetTeamId = Guid.NewGuid();
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = Guid.NewGuid(),
            OwnerTeamId = targetTeamId,
        };

        var grants = new CrmActiveGrants(
            GrantedTeamIds: new HashSet<Guid> { targetTeamId },
            GrantedOwnerUserIds: new HashSet<Guid>(),
            GrantedRecordIds: new HashSet<Guid>()
        );

        // Act
        var result = _policy.IsVisible(record, _tenantId, _callerUserId, [], grants);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsVisible_ShouldReturnTrue_WhenActiveManagerOwnerUserGrantMatches()
    {
        // Arrange
        var targetOwnerId = Guid.NewGuid();
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = targetOwnerId,
            OwnerTeamId = Guid.NewGuid(),
        };

        var grants = new CrmActiveGrants(
            GrantedTeamIds: new HashSet<Guid>(),
            GrantedOwnerUserIds: new HashSet<Guid> { targetOwnerId },
            GrantedRecordIds: new HashSet<Guid>()
        );

        // Act
        var result = _policy.IsVisible(record, _tenantId, _callerUserId, [], grants);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsVisible_ShouldReturnTrue_WhenActiveManagerRecordGrantMatches()
    {
        // Arrange
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = Guid.NewGuid(),
            OwnerTeamId = Guid.NewGuid(),
        };

        var grants = new CrmActiveGrants(
            GrantedTeamIds: new HashSet<Guid>(),
            GrantedOwnerUserIds: new HashSet<Guid>(),
            GrantedRecordIds: new HashSet<Guid> { record.Id }
        );

        // Act
        var result = _policy.IsVisible(record, _tenantId, _callerUserId, [], grants);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsVisible_ShouldReturnFalse_WhenNoScopeOrGrantMatches()
    {
        // Arrange: Record owned by another user and team, no grant
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = false,
            OwnerUserId = Guid.NewGuid(),
            OwnerTeamId = Guid.NewGuid(),
        };

        // Act
        var result = _policy.IsVisible(
            record,
            _tenantId,
            _callerUserId,
            [_callerTeamId],
            CrmActiveGrants.Empty
        );

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsVisible_ShouldReturnFalse_WhenRecordBelongsToAnotherTenant()
    {
        // Arrange: Record belongs to foreign tenant even if owner matches
        var record = new TestCrmScopedRecord
        {
            TenantId = Guid.NewGuid(), // Foreign tenant
            IsDeleted = false,
            OwnerUserId = _callerUserId,
        };

        // Act
        var result = _policy.IsVisible(
            record,
            _tenantId,
            _callerUserId,
            [_callerTeamId],
            CrmActiveGrants.Empty
        );

        // Assert: Multi-tenancy fail-closed invariant
        result.Should().BeFalse();
    }

    [Fact]
    public void IsVisible_ShouldReturnFalse_WhenRecordIsSoftDeleted()
    {
        // Arrange: Soft-deleted record
        var record = new TestCrmScopedRecord
        {
            TenantId = _tenantId,
            IsDeleted = true,
            OwnerUserId = _callerUserId,
        };

        // Act
        var result = _policy.IsVisible(
            record,
            _tenantId,
            _callerUserId,
            [_callerTeamId],
            CrmActiveGrants.Empty
        );

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void BuildVisibilityPredicate_ShouldFilterQueryableConsistently()
    {
        // Arrange
        var targetRecordId = Guid.NewGuid();
        var records = new List<TestCrmScopedRecord>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                IsDeleted = false,
            }, // Visible: owner
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = Guid.NewGuid(),
                OwnerTeamId = _callerTeamId,
                IsDeleted = false,
            }, // Visible: team
            new()
            {
                Id = targetRecordId,
                TenantId = _tenantId,
                OwnerUserId = Guid.NewGuid(),
                IsDeleted = false,
            }, // Visible: grant
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = Guid.NewGuid(),
                IsDeleted = false,
            }, // Hidden: ungranted
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = Guid.NewGuid(),
                OwnerUserId = _callerUserId,
                IsDeleted = false,
            }, // Hidden: foreign tenant
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                IsDeleted = true,
            }, // Hidden: deleted
        };

        var grants = new CrmActiveGrants(
            GrantedTeamIds: new HashSet<Guid>(),
            GrantedOwnerUserIds: new HashSet<Guid>(),
            GrantedRecordIds: new HashSet<Guid> { targetRecordId }
        );

        // Act
        var predicate = _policy.BuildVisibilityPredicate<TestCrmScopedRecord>(
            _tenantId,
            _callerUserId,
            [_callerTeamId],
            grants
        );
        var visibleRecords = records.AsQueryable().Where(predicate).ToList();

        // Assert: Exactly 3 records visible
        visibleRecords.Should().HaveCount(3);
    }
}
