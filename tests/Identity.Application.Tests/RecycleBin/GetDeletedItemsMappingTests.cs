using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Queries.RecycleBin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using TestCommon.Authorization;
using TestCommon.Builders;

namespace Identity.Application.Tests.RecycleBin;

/// <summary>
/// Regression tests for <see cref="GetDeletedItemsQueryHandler"/> verifying deleted user
/// email mapping and full multi-tenant <see cref="IDataScopeService"/> enumeration.
/// </summary>
public sealed class GetDeletedItemsMappingTests
{
    private static IConfiguration BuildConfig(int retentionDays = 30) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["RecycleBin:RetentionDays"] = retentionDays.ToString(),
                }
            )
            .Build();

    private static IIdEncryptionService CreateIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        return enc;
    }

    [Fact]
    public async Task Handle_DeletedUserWithEmail_ReturnsUserEmailInsteadOfUsername()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "Al-Ahly SC",
            Code = "AHLY",
        };

        var user = new global::Identity.Domain.Entities.User
        {
            Id = userId,
            TenantId = tenantId,
            Tenant = tenant,
            Username = "user_handle_only",
            Email = "omar.director@alahly.example",
            FirstName = "Omar",
            LastName = "Director",
            DeletedAt = DateTime.UtcNow.AddDays(-2),
        };

        var userWithoutEmail = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Tenant = tenant,
            Username = "fallback.user@alahly.example",
            Email = "   ",
            FirstName = "Fallback",
            LastName = "User",
            DeletedAt = DateTime.UtcNow.AddDays(-1),
        };

        var repo = Substitute.For<IRecycleBinRepository>();
        repo.GetDeletedUsersAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { user, userWithoutEmail });
        repo.GetDeletedCustomerAccountsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAccount>());
        repo.GetDeletedRolesAsync(tenantId, Arg.Any<CancellationToken>()).Returns(new List<Role>());
        repo.GetDeletedUserGroupsAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new List<UserGroup>());

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(Guid.NewGuid())
            .WithPermissions("recycle_bin.view");

        var handler = new GetDeletedItemsQueryHandler(
            repo,
            CreateIdEncryption(),
            caller,
            BuildConfig()
        );

        var result = await handler.Handle(new GetDeletedItemsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var userDtos = result.Value.Users;
        userDtos.Should().HaveCount(2);

        var primaryDto = userDtos.Single(d => d.Id == $"enc_{userId:N}");
        primaryDto.EntityType.Should().Be("User");
        primaryDto.Email.Should().Be("omar.director@alahly.example");
        primaryDto.Email.Should().NotBe("user_handle_only");

        var fallbackDto = userDtos.Single(d => d.Name == "Fallback User");
        fallbackDto.Email.Should().Be("fallback.user@alahly.example");
    }

    [Fact]
    public async Task Handle_MultiTenantDelegatedUser_AggregatesAcrossAllAccessibleTenants()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantUnassigned = Guid.NewGuid();

        var userA = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Username = "user.a",
            Email = "admin.a@club-a.example",
            FirstName = "A",
            LastName = "One",
            DeletedAt = DateTime.UtcNow.AddDays(-3),
        };
        var userB = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            Username = "user.b",
            Email = "admin.b@club-b.example",
            FirstName = "B",
            LastName = "Two",
            DeletedAt = DateTime.UtcNow.AddDays(-2),
        };
        var customerAccountB = new CustomerAccountBuilder()
            .WithEmail("member.b@club-b.example")
            .InTenant(tenantB)
            .Build();
        customerAccountB.DeletedAt = DateTime.UtcNow.AddDays(-1);

        var repo = Substitute.For<IRecycleBinRepository>();
        repo.GetDeletedUsersAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { userA });
        repo.GetDeletedUsersAsync(tenantB, Arg.Any<CancellationToken>())
            .Returns(new List<global::Identity.Domain.Entities.User> { userB });
        repo.GetDeletedUsersAsync(tenantUnassigned, Arg.Any<CancellationToken>())
            .Returns(
                new List<global::Identity.Domain.Entities.User>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantUnassigned,
                        Username = "hidden",
                        Email = "hidden@unassigned.example",
                        DeletedAt = DateTime.UtcNow,
                    },
                }
            );
        repo.GetDeletedCustomerAccountsAsync(tenantA, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAccount>());
        repo.GetDeletedCustomerAccountsAsync(tenantB, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAccount> { customerAccountB });
        repo.GetDeletedRolesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<Role>());
        repo.GetDeletedUserGroupsAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<UserGroup>());

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("recycle_bin.view", Arg.Any<CancellationToken>())
            .Returns([tenantA, tenantB]);

        var delegatedCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(null)
            .WithId(Guid.NewGuid())
            .WithPermissions("recycle_bin.view");

        var handler = new GetDeletedItemsQueryHandler(
            repo,
            CreateIdEncryption(),
            delegatedCaller,
            BuildConfig(),
            dataScope
        );

        var result = await handler.Handle(new GetDeletedItemsQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Tenants.Should().BeEmpty();
        result
            .Value.Users.Select(a => a.Email)
            .Should()
            .BeEquivalentTo(["admin.a@club-a.example", "admin.b@club-b.example"]);
        result
            .Value.CustomerAccounts.Select(u => u.Email)
            .Should()
            .Contain("member.b@club-b.example");

        await repo.DidNotReceive()
            .GetDeletedUsersAsync(tenantUnassigned, Arg.Any<CancellationToken>());
        await repo.DidNotReceive().GetDeletedUsersAsync(null, Arg.Any<CancellationToken>());
        await repo.DidNotReceive().GetDeletedTenantsAsync(Arg.Any<CancellationToken>());
    }
}
