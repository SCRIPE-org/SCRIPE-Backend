using Core.Application.Abstractions.Connections;
using NSubstitute;

namespace Core.Application.Tests.Connections;

public sealed partial class ConnectorAdapterPreCallGateTests
{
    private static ConnectorRefreshGrant RefreshAuthority =>
        new(
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            TenantA,
            ConnectionId,
            "stripe",
            "acct_123",
            ActorId,
            "payments.charge",
            "payments.charge",
            "1.0.0",
            FixedUtcNow.AddHours(1)
        );

    private static IConnectionBindingResolver Resolver(Func<ConnectorRefreshGrant?> grant)
    {
        var resolver = Substitute.For<IConnectionBindingResolver>();
        resolver
            .ResolveUseBindingAsync(
                default,
                default!,
                default,
                default!,
                default!,
                default,
                default
            )
            .ReturnsForAnyArgs(_ =>
                Task.FromResult(
                    new ConnectionBindingResolution(
                        ConnectionBindingResolutionStatus.Resolved,
                        CreateBinding() with
                        {
                            RefreshGrant = grant(),
                        }
                    )
                )
            );
        return resolver;
    }

    private static IConnectorCredentialVault ExpiredVault()
    {
        var vault = Substitute.For<IConnectorCredentialVault>();
        vault
            .AcquireUseOnlyHandleAsync(default!, default)
            .ReturnsForAnyArgs(
                new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    CreateHandle(FixedUtcNow.AddMinutes(-1))
                )
            );
        return vault;
    }

    [Fact]
    public async Task ExpiredUseHandleDoesNotGrantRefreshAcrossAuthorityBoundaries()
    {
        ConnectorRefreshGrant?[] invalid =
        [
            null,
            RefreshAuthority with
            {
                Revision = Guid.Empty,
            },
            RefreshAuthority with
            {
                ExpiresAtUtc = FixedUtcNow,
            },
            RefreshAuthority with
            {
                TenantId = TenantB,
            },
            RefreshAuthority with
            {
                ExternalAccountId = "acct_other",
            },
            RefreshAuthority with
            {
                ConnectionId = Guid.NewGuid(),
            },
            RefreshAuthority with
            {
                ProviderKey = "other",
            },
            RefreshAuthority with
            {
                ActorPrincipalId = Guid.NewGuid(),
            },
            RefreshAuthority with
            {
                Purpose = "payments.capture",
            },
            RefreshAuthority with
            {
                Capability = "payments.capture",
            },
            RefreshAuthority with
            {
                ContractVersion = "1.1.0",
            },
        ];
        foreach (var grant in invalid)
        {
            var vault = ExpiredVault();
            var gate = CreateGate(Resolver(() => grant), vault);
            var result = await gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
            Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, result.Outcome);
            Assert.Null(result.Value);
            await vault
                .DidNotReceiveWithAnyArgs()
                .RefreshUseOnlyHandleAsync(default!, default!, default);
        }
    }

    [Fact]
    public async Task ChangedGrantWhileQueuedDeniesWaiterAndDiscardsInFlightResult()
    {
        var grant = RefreshAuthority;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vault = ExpiredVault();
        vault
            .RefreshUseOnlyHandleAsync(default!, default!, default)
            .ReturnsForAnyArgs(async _ =>
            {
                entered.TrySetResult();
                await resume.Task.WaitAsync(TimeSpan.FromSeconds(10));
                return new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    CreateHandle(FixedUtcNow.AddHours(1))
                );
            });
        var gate = CreateGate(Resolver(() => grant), vault);
        var first = gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var queued = gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
        grant = grant with { Revision = Guid.NewGuid() };
        resume.TrySetResult();

        foreach (var result in await Task.WhenAll(first, queued))
        {
            Assert.Equal(ConnectorOperationOutcome.UnauthorizedBinding, result.Outcome);
            Assert.Null(result.Value);
        }
        await vault.ReceivedWithAnyArgs(1).RefreshUseOnlyHandleAsync(default!, default!, default);
        await vault.ReceivedWithAnyArgs(3).AcquireUseOnlyHandleAsync(default!, default);
    }

    [Fact]
    public async Task ExpiredRefreshResultCannotBeUsedEvenIfGrantIsStillValid()
    {
        var vault = ExpiredVault();
        vault
            .RefreshUseOnlyHandleAsync(default!, default!, default)
            .ReturnsForAnyArgs(
                new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    CreateHandle(FixedUtcNow)
                )
            );
        var gate = CreateGate(Resolver(() => RefreshAuthority), vault);
        var result = await gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
        Assert.Equal(ConnectorOperationOutcome.StaleCredential, result.Outcome);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task ValidUseOnlyHandleRequiresNoRefreshGrant()
    {
        var vault = Substitute.For<IConnectorCredentialVault>();
        vault
            .AcquireUseOnlyHandleAsync(default!, default)
            .ReturnsForAnyArgs(
                new ConnectorCredentialAcquireResult(
                    ConnectorCredentialAcquireStatus.Acquired,
                    CreateHandle(FixedUtcNow.AddMinutes(15))
                )
            );
        var gate = CreateGate(Resolver(() => null), vault);
        var result = await gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
        Assert.True(result.IsSuccess);
        await vault
            .DidNotReceiveWithAnyArgs()
            .RefreshUseOnlyHandleAsync(default!, default!, default);
    }

    [Fact]
    public async Task ReplacedMerchantWhileRefreshingDiscardsOtherwiseValidCompletion()
    {
        var account = "acct_123";
        var resolver = Substitute.For<IConnectionBindingResolver>();
        resolver
            .ResolveUseBindingAsync(
                default,
                default!,
                default,
                default!,
                default!,
                default,
                default
            )
            .ReturnsForAnyArgs(_ =>
                Task.FromResult(
                    new ConnectionBindingResolution(
                        ConnectionBindingResolutionStatus.Resolved,
                        CreateBinding(externalAccountId: account) with
                        {
                            RefreshGrant = RefreshAuthority,
                        }
                    )
                )
            );
        var vault = ExpiredVault();
        vault
            .RefreshUseOnlyHandleAsync(default!, default!, default)
            .ReturnsForAnyArgs(_ =>
            {
                account = "acct_replaced";
                return Task.FromResult(
                    new ConnectorCredentialAcquireResult(
                        ConnectorCredentialAcquireStatus.Acquired,
                        CreateHandle(FixedUtcNow.AddMinutes(15))
                    )
                );
            });
        var gate = CreateGate(resolver, vault);
        var result = await gate.AuthorizeAsync(CreateDefaultAdapter(), CreateContext());
        Assert.Equal(ConnectorOperationOutcome.AccountMismatch, result.Outcome);
        Assert.Null(result.Value);
    }
}
