using AstraFlow.Assertions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Security;

public sealed class AdminPermissionFieldPolicyTests : IDisposable
{
    private const string Inventory = "compliance_data_inventory";
    private const string View = Inventory + ".view";
    private readonly User _user = new() { Id = Guid.NewGuid(), IsActive = true };
    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUserSecurityService _security = Substitute.For<IUserSecurityService>();
    private readonly ServiceProvider _provider;
    private readonly AdminPermissionCache _cache;

    public AdminPermissionFieldPolicyTests()
    {
        _provider = new ServiceCollection()
            .AddScoped(_ => _users)
            .AddScoped(_ => _security)
            .BuildServiceProvider();
        _cache = new AdminPermissionCache(
            _memory,
            _provider,
            NullLogger<AdminPermissionCache>.Instance
        );
        _security
            .ExtractTokenData(_user)
            .Returns(
                new TokenGenerationModel(
                    [],
                    [View],
                    null,
                    null,
                    new() { [Inventory] = ["auditNote"] },
                    new(),
                    false
                )
            );
        _cache.PrimeCache(_user.Id, [], [View]);
        _cache.PrimeRecordScopesAndGrants(_user.Id, null, null);
    }

    private void EvictPolicy() => _memory.Remove($"admin:{_user.Id}:restricted_fields");

    [Fact]
    public async Task EmptyPolicyIsAuthoritative()
    {
        (await _cache.GetRestrictedFieldsAsync(_user.Id)).Should().BeEmpty();
        (await _cache.GetPermissionsAsync(_user.Id)).Should().Contain(View);
        await _users.DidNotReceive().GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PartialEvictionReloadsOnceForConcurrentReaders()
    {
        EvictPolicy();
        var ready = new TaskCompletionSource<User?>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        _users.GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(ready.Task);
        var first = _cache.GetRestrictedFieldsAsync(_user.Id);
        var second = _cache.GetRestrictedFieldsAsync(_user.Id);
        ready.SetResult(_user);
        foreach (var policy in await Task.WhenAll(first, second))
        {
            policy[Inventory].Should().Contain("auditNote");
        }
        await _users.Received(1).GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>());
        (await _cache.GetPermissionsAsync(_user.Id)).Should().Contain(View);
    }

    [Fact]
    public async Task ColdFailureDeniesGrantsAndDoesNotInventAnEmptyPolicy()
    {
        var other = Guid.NewGuid();
        _users
            .GetWithRolesAsync(other, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<User?>(new TimeoutException()));

        (await _cache.GetPermissionsAsync(other)).Should().BeEmpty();
        Func<Task> read = () => _cache.GetRestrictedFieldsAsync(other);
        await read.Should().ThrowAsync<ServiceUnavailableException>();

        (await _cache.GetRestrictedFieldsAsync(_user.Id)).Should().BeEmpty();
        (await _cache.GetPermissionsAsync(_user.Id)).Should().Contain(View);
        await _users.DidNotReceive().GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedRefillIsUnavailableAndNextReadRetries()
    {
        EvictPolicy();
        _users
            .GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<User?>(new TimeoutException()),
                Task.FromResult<User?>(_user)
            );

        Func<Task> read = () => _cache.GetRestrictedFieldsAsync(_user.Id);
        await read.Should().ThrowAsync<ServiceUnavailableException>();

        var recovered = await _cache.GetRestrictedFieldsAsync(_user.Id);
        recovered[Inventory].Should().Contain("auditNote");
        await _users.Received(2).GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancellationDuringRefillPropagatesToTheCaller()
    {
        EvictPolicy();
        using var source = new CancellationTokenSource();
        _users
            .GetWithRolesAsync(_user.Id, source.Token)
            .Returns(_ =>
            {
                source.Cancel();
                return Task.FromCanceled<User?>(source.Token);
            });

        Func<Task> read = () => _cache.GetRestrictedFieldsAsync(_user.Id, source.Token);
        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingOrInactiveUserLosesPreviouslyCachedPermissions(bool missing)
    {
        EvictPolicy();
        _user.IsActive = false;
        _users
            .GetWithRolesAsync(_user.Id, Arg.Any<CancellationToken>())
            .Returns(missing ? null : _user);

        (await _cache.GetRestrictedFieldsAsync(_user.Id)).Should().BeEmpty();
        (await _cache.GetPermissionsAsync(_user.Id)).Should().BeEmpty();
        _security.DidNotReceive().ExtractTokenData(Arg.Any<User>());
    }

    public void Dispose()
    {
        _provider.Dispose();
        _memory.Dispose();
    }
}
