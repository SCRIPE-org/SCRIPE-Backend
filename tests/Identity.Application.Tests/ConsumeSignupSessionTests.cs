using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.Extensions;
using OperationalUser = Identity.Domain.Entities.User;

namespace Identity.Application.Tests;

public sealed class ConsumeSignupSessionTests
{
    private readonly DefaultHttpContext _http = new();
    private readonly IHttpContextAccessor _accessor = Substitute.For<IHttpContextAccessor>();
    private readonly ISignupSessionRepository _sessions =
        Substitute.For<ISignupSessionRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly ISessionIssuerService _issuer = Substitute.For<ISessionIssuerService>();
    private readonly IIdentityUnitOfWork _unit = Substitute.For<IIdentityUnitOfWork>();
    private readonly CurrentUserService _actor;
    private readonly SignupTenantScope _scope;
    private readonly ConsumeSignupSessionCommandHandler _handler;
    private readonly SignupSession _session;
    private readonly SignupSession _consumed;
    private readonly OperationalUser _owner;
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly ConsumeSignupSessionCommand _request = new("unused", null, null)
    {
        IdempotencyKey = null,
    };

    public ConsumeSignupSessionTests()
    {
        _accessor.HttpContext.Returns(_http);
        var encryption = Substitute.For<IIdEncryptionService>();
        var cache = Substitute.For<IUserPermissionCache>();
        _actor = new CurrentUserService(
            _accessor,
            NullLogger<CurrentUserService>.Instance,
            encryption,
            cache
        );
        _scope = new SignupTenantScope(_accessor, _actor);
        _session = SignupSession.Create(
            sessionRef: _request.SignupRef,
            tenantId: _tenant,
            email: "owner@example.invalid",
            status: SignupSessionStatus.Active,
            expiresAt: DateTime.UtcNow.AddMinutes(10)
        );
        _consumed = SignupSession.Create(
            id: _session.Id,
            sessionRef: _session.Ref,
            tenantId: _tenant,
            email: _session.Email,
            status: SignupSessionStatus.Consumed,
            expiresAt: _session.ExpiresAt
        );
        _consumed.UsedAt = DateTime.UtcNow;
        _owner = new OperationalUser
        {
            Id = Guid.NewGuid(),
            Email = _session.Email,
            TenantId = _tenant,
            Tenant = new Tenant { Id = _tenant },
            IsProtected = true,
            IsAccountActivated = true,
        };

        _sessions.GetByRefAsync(_request.SignupRef, Arg.Any<CancellationToken>()).Returns(_session);
        _users.GetProtectedUserAsync(_tenant, Arg.Any<CancellationToken>()).Returns(_owner);
        _users.GetWithRolesAsync(_owner.Id, Arg.Any<CancellationToken>()).Returns(_owner);
        _sessions
            .AtomicConsumeAsync(_request.SignupRef, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Assert.Equal(_tenant, _actor.TenantId);
                return _consumed;
            });
        _unit
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<SignupCompleteResult>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                Assert.Equal(_tenant, _actor.TenantId);
                return call.ArgAt<Func<CancellationToken, Task<Result<SignupCompleteResult>>>>(0)(
                    call.ArgAt<CancellationToken>(1)
                );
            });
        _issuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new SessionIssueResult(
                        new TokenResponse(
                            "unused",
                            "unused",
                            DateTime.UtcNow.AddMinutes(1),
                            RequireMfaEnrollment: true
                        ),
                        null,
                        null,
                        false
                    )
                )
            );

        _handler = new ConsumeSignupSessionCommandHandler(
            _sessions,
            _users,
            _unit,
            encryption,
            NullLogger<ConsumeSignupSessionCommandHandler>.Instance,
            _scope,
            _issuer
        );
    }

    [Fact]
    public async Task UsesVerifiedTenantOnlyDuringTheUnkeyedTransaction()
    {
        _http.Request.Headers["X-Tenant-Context"] = Guid.NewGuid().ToString();
        Assert.Null(_actor.TenantId);
        var result = await _handler.Handle(_request, default);
        Assert.True(result.IsSuccess);
        Assert.True(result.Value.RequireMfaEnrollment);
        Assert.Null(_actor.TenantId);
        Assert.False(_http.Items.ContainsKey("GuestTenantId"));
        await _issuer
            .Received(1)
            .IssueUserSessionAsync(
                Arg.Is<UserSessionIssueRequest>(x => x.User == _owner && !x.CommitUnitOfWork),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void ExistingContextBindsBothTenantFiltersPerQueryAndRestoresPriorScope()
    {
        using var context = new PostgreSqlIdentityDbContext(
            new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>().UseNpgsql().Options,
            new DatabaseOptions { Provider = "PostgreSql" },
            _actor
        );
        var sessions = context.SignupSessions.AsNoTracking();
        var users = context.Users.AsNoTracking();
        Assert.DoesNotContain(_tenant.ToString(), sessions.ToQueryString());
        Assert.DoesNotContain(_tenant.ToString(), users.ToQueryString());
        using (var lease = _scope.TryEnter(_session))
        {
            Assert.NotNull(lease);
            Assert.Contains(_tenant.ToString(), sessions.ToQueryString());
            Assert.Contains(_tenant.ToString(), users.ToQueryString());
            using (var nested = _scope.TryEnter(_session))
                Assert.NotNull(nested);
            Assert.Equal(_tenant, _actor.TenantId);
        }
        Assert.DoesNotContain(_tenant.ToString(), sessions.ToQueryString());
        Assert.DoesNotContain(_tenant.ToString(), users.ToQueryString());
    }

    [Fact]
    public async Task RejectsConflictingAnonymousAndAuthenticatedContexts()
    {
        var other = Guid.NewGuid();
        _http.Items["GuestTenantId"] = other;
        Assert.True((await _handler.Handle(_request, default)).IsFailure);
        Assert.Equal(other, _http.Items["GuestTenantId"]);
        _http.Items.Remove("GuestTenantId");
        _http.User = new ClaimsPrincipal(new ClaimsIdentity("Bearer"));
        Assert.True((await _handler.Handle(_request, default)).IsFailure);
        _accessor.HttpContext.Returns((HttpContext?)null);
        Assert.True((await _handler.Handle(_request, default)).IsFailure);
        await _sessions.DidNotReceiveWithAnyArgs().AtomicConsumeAsync(default!, default);
    }

    [Theory]
    [InlineData("unbound")]
    [InlineData("expired")]
    [InlineData("used")]
    [InlineData("deleted")]
    [InlineData("pending")]
    [InlineData("owner-inactive")]
    [InlineData("owner-unverified")]
    [InlineData("owner-substituted")]
    [InlineData("owner-locked")]
    [InlineData("owner-mfa")]
    [InlineData("other-tenant")]
    [InlineData("suspended")]
    public async Task RejectsInvalidStateBeforeConsumption(string reason)
    {
        switch (reason)
        {
            case "unbound":
                _session.TenantId = null;
                break;
            case "expired":
                _session.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
                break;
            case "used":
                _session.UsedAt = DateTime.UtcNow;
                break;
            case "deleted":
                _session.IsDeleted = true;
                break;
            case "pending":
                _session.Status = SignupSessionStatus.Pending;
                break;
            case "owner-inactive":
                _owner.IsActive = false;
                break;
            case "owner-unverified":
                _owner.IsAccountActivated = false;
                break;
            case "owner-substituted":
                _owner.Email = "other@example.invalid";
                break;
            case "owner-locked":
                _owner.LockoutEnd = DateTime.UtcNow.AddMinutes(1);
                break;
            case "owner-mfa":
                _owner.IsTwoFactorEnabled = true;
                break;
            case "other-tenant":
                _owner.TenantId = Guid.NewGuid();
                break;
            case "suspended":
                _owner.Tenant!.IsSuspended = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(reason));
        }
        var result = await _handler.Handle(_request, default);
        Assert.True(result.IsFailure);
        Assert.Null(_actor.TenantId);
        await _sessions.DidNotReceiveWithAnyArgs().AtomicConsumeAsync(default!, default);
        await _issuer.DidNotReceiveWithAnyArgs().IssueUserSessionAsync(default!, default);
    }

    [Fact]
    public async Task LostRaceReturnsConflictAndNeverIssues()
    {
        _sessions
            .Configure()
            .AtomicConsumeAsync(_session.Ref, default)
            .Returns((SignupSession?)null);
        var result = await _handler.Handle(_request, default);
        Assert.Equal("already_consumed", result.Error.Code);
        Assert.Null(_actor.TenantId);
        await _issuer.DidNotReceiveWithAnyArgs().IssueUserSessionAsync(default!, default);
    }

    [Fact]
    public async Task MismatchedConsumeResultFailsInsideTransaction()
    {
        _consumed.TenantId = Guid.NewGuid();
        var result = await _handler.Handle(_request, default);
        Assert.True(result.IsFailure);
        Assert.Null(_actor.TenantId);
        await _issuer.DidNotReceiveWithAnyArgs().IssueUserSessionAsync(default!, default);
    }

    [Fact]
    public async Task IssuanceFailureReachesTransactionAndRestoresScope()
    {
        _issuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<SessionIssueResult>(Error.Problem("not_issued", "Unavailable"))
            );
        var result = await _handler.Handle(_request, default);
        Assert.Equal("not_issued", result.Error.Code);
        Assert.Null(_actor.TenantId);
        await _unit
            .Received(1)
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<SignupCompleteResult>>>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData(true, false, "unused", "unused")]
    [InlineData(false, true, "unused", "unused")]
    [InlineData(false, false, " ", "unused")]
    [InlineData(false, false, "unused", "")]
    public async Task IncompleteIssueResultCannotCommit(
        bool pending,
        bool requiresChallenge,
        string access,
        string refresh
    )
    {
        var response = new TokenResponse(
            access,
            refresh,
            DateTime.UtcNow.AddMinutes(1),
            requiresChallenge
        );
        _issuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new SessionIssueResult(response, null, null, pending)));
        var result = await _handler.Handle(_request, default);
        Assert.Equal("incomplete_session", result.Error.Code);
        Assert.Null(_actor.TenantId);
    }

    [Fact]
    public async Task CancellationRestoresScope()
    {
        _issuer
            .IssueUserSessionAsync(Arg.Any<UserSessionIssueRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromCanceled<Result<SessionIssueResult>>(new CancellationToken(true)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _handler.Handle(_request, default)
        );
        Assert.Null(_actor.TenantId);
    }
}
