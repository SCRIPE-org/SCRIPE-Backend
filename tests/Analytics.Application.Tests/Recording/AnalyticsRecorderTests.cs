using Analytics.Application.Abstractions;
using Analytics.Domain.Entities;
using Analytics.Domain.Interfaces;
using Analytics.Infrastructure.Recording;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Analytics.Application.Tests.Recording;

public sealed class AnalyticsRecorderTests
{
    private readonly IAnalyticsEventRepository _events =
        Substitute.For<IAnalyticsEventRepository>();
    private readonly IAnalyticsDailyMetricRepository _metrics =
        Substitute.For<IAnalyticsDailyMetricRepository>();
    private readonly IAnalyticsUnitOfWork _unitOfWork = Substitute.For<IAnalyticsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ILogger<AnalyticsRecorder> _logger = Substitute.For<
        ILogger<AnalyticsRecorder>
    >();
    private readonly AnalyticsRecorder _recorder;

    public AnalyticsRecorderTests()
    {
        _recorder = new AnalyticsRecorder(
            _events,
            _metrics,
            _unitOfWork,
            _entityTypes,
            _currentUser,
            _l,
            _logger
        );
    }

    /// <summary>
    /// Builds a PostgreSQL unique violation for one of the explicitly expected Analytics indexes.
    /// </summary>
    private static DbUpdateException UniqueViolation(string constraintName) =>
        new(
            "Provider rejected the duplicate Analytics key.",
            new PostgresException(
                "duplicate key value violates unique constraint",
                "ERROR",
                "ERROR",
                PostgresErrorCodes.UniqueViolation,
                constraintName: constraintName
            )
        );

    private static RecordAnalyticsEvent ValidEvent(
        string name = "booking.created",
        string? subjectKey = null,
        decimal? value = null,
        string? idempotencyKey = null,
        DateTime? occurredAt = null
    ) =>
        new()
        {
            EventName = name,
            SourceModule = "Facility",
            SubjectEntityTypeKey = subjectKey,
            SubjectEntityId = subjectKey is null ? null : Guid.NewGuid(),
            Value = value,
            IdempotencyKey = idempotencyKey,
            OccurredAt = occurredAt,
        };

    [Fact]
    public async Task RecordAsync_ShouldAppendEvent_AndReturnId()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());

        var result = await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _events.Received(1).AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldStampEffectiveTenant()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.EffectiveTenantId.Returns(tenantId);
        AnalyticsEvent? captured = null;
        await _events.AddAsync(
            Arg.Do<AnalyticsEvent>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task RecordAsync_ShouldFail_WhenEventNameMissing()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());

        var result = await _recorder.RecordAsync(
            ValidEvent() with
            {
                EventName = "  ",
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _events
            .DidNotReceive()
            .AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldFail_WhenSourceModuleMissing()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());

        var result = await _recorder.RecordAsync(
            ValidEvent() with
            {
                SourceModule = "",
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public async Task RecordAsync_ShouldValidateSubjectKey_AgainstRegistry()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _entityTypes.IsRegistered("facility.booking").Returns(false);

        var result = await _recorder.RecordAsync(
            ValidEvent(subjectKey: "facility.booking"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _events
            .DidNotReceive()
            .AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldAllowRegisteredSubjectKey()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _entityTypes.IsRegistered("facility.booking").Returns(true);

        var result = await _recorder.RecordAsync(
            ValidEvent(subjectKey: "facility.booking"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RecordAsync_ShouldBeIdempotent_ReturningExistingId()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        var existing = new AnalyticsEvent { Id = Guid.NewGuid() };
        _events.GetByIdempotencyKeyAsync("k-123", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _recorder.RecordAsync(
            ValidEvent(idempotencyKey: "k-123"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(existing.Id);
        // No new append, no projection fold, no commit on idempotent hit.
        await _events
            .DidNotReceive()
            .AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordAsync_ShouldCreateNewDailyBucket_WhenNoneExists()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        var occurred = new DateTime(2026, 7, 14, 9, 30, 0, DateTimeKind.Utc);
        _metrics
            .GetBucketAsync("booking.created", occurred.Date, Arg.Any<CancellationToken>())
            .Returns((AnalyticsDailyMetric?)null);

        AnalyticsDailyMetric? bucket = null;
        await _metrics.AddAsync(
            Arg.Do<AnalyticsDailyMetric>(b => bucket = b),
            Arg.Any<CancellationToken>()
        );

        await _recorder.RecordAsync(
            ValidEvent(value: 250m, occurredAt: occurred),
            CancellationToken.None
        );

        bucket.Should().NotBeNull();
        bucket!.Count.Should().Be(1);
        bucket.BucketDateUtc.Should().Be(occurred.Date);
        bucket.ValueSum.Should().Be(250m);
        bucket.ValueMin.Should().Be(250m);
        bucket.ValueMax.Should().Be(250m);
    }

    [Fact]
    public async Task RecordAsync_ShouldFoldIntoExistingDailyBucket()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        var occurred = new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc);
        var bucket = new AnalyticsDailyMetric
        {
            Id = Guid.NewGuid(),
            EventName = "booking.created",
            BucketDateUtc = occurred.Date,
            Count = 2,
            ValueSum = 100m,
            ValueMin = 40m,
            ValueMax = 60m,
            LastEventAt = occurred.AddHours(-2),
        };
        _metrics
            .GetBucketAsync("booking.created", occurred.Date, Arg.Any<CancellationToken>())
            .Returns(bucket);

        await _recorder.RecordAsync(
            ValidEvent(value: 30m, occurredAt: occurred),
            CancellationToken.None
        );

        bucket.Count.Should().Be(3);
        bucket.ValueSum.Should().Be(130m);
        bucket.ValueMin.Should().Be(30m);
        bucket.ValueMax.Should().Be(60m);
        bucket.LastEventAt.Should().Be(occurred);
        _metrics.Received(1).Update(bucket);
    }

    // -- Tenant-context regression tests (pre-Slice-A bounded P1 correction) --------
    //
    // AnalyticsRecorder previously stamped `_currentUser.TenantId` (the user's raw
    // JWT tenant claim) instead of `_currentUser.EffectiveTenantId`, so a system
    // user acting under an `X-Tenant-Context` drill-down would mis-attribute the
    // analytics record to their own home tenant instead of the tenant they were
    // actually operating on. These tests use a hand-written ICurrentUser double
    // (not an NSubstitute mock) that leaves `EffectiveTenantId` un-overridden, so
    // the assertions exercise the real `ContextTenantId ?? TenantId` interface
    // default rather than a stubbed value — an NSubstitute substitute would return
    // a mocked default for every interface member, including default-interface
    // ones, and so could not prove the actual precedence logic.

    /// <summary>
    /// Deliberately does not implement <see cref="ICurrentUser.EffectiveTenantId"/>
    /// (or <see cref="ICurrentUser.UserIdOrDefault"/> / <see cref="ICurrentUser.Language"/>)
    /// so calls fall through to the interface's real default-interface-method bodies.
    /// </summary>
    private sealed class FakeCurrentUser : ICurrentUser
    {
        public Guid? Id { get; set; }
        public string? Username { get; set; }
        public bool IsAuthenticated { get; set; } = true;
        public bool IsOperationalUser { get; set; }
        public bool IsSuperUser { get; set; }
        public bool IsSystemProtectedUser { get; set; }
        public Guid? TenantId { get; set; }
        public Guid? ClaimTenantId { get; set; }
        public string? TenantHierarchyPath { get; set; }
        public bool IncludeChildTenants { get; set; }
        public Guid? ContextTenantId { get; set; }
        public IEnumerable<string> Roles { get; set; } = Array.Empty<string>();
        public IEnumerable<string> Permissions { get; set; } = Array.Empty<string>();
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; set; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; set; } =
            new Dictionary<string, string>();
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }

        // Deny by default, matching TestCommon.Authorization.FakeCurrentUser. AnalyticsRecorder
        // asks none of these -- it only reads EffectiveTenantId, which is the whole point of this
        // double -- so answering true bought nothing and would silently authorize any permission
        // check added to the recorder later. The harness's FakeCurrentUser cannot be used here
        // because it implements TenantId itself, which is exactly the default-interface-method
        // precedence these tests exist to exercise.
        public bool HasPermission(string permission) => false;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) => false;

        public bool CanAccessTenant(Guid? targetTenantId) => false;

        public bool HasRole(string role) => false;

        public string? GetClaim(string claimType) => null;
    }

    private static AnalyticsRecorder BuildRecorderWith(
        ICurrentUser currentUser,
        out IAnalyticsEventRepository events,
        out IAnalyticsDailyMetricRepository metrics
    )
    {
        events = Substitute.For<IAnalyticsEventRepository>();
        metrics = Substitute.For<IAnalyticsDailyMetricRepository>();
        var unitOfWork = Substitute.For<IAnalyticsUnitOfWork>();
        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        var localizer = Substitute.For<ILocalizer>();
        var logger = Substitute.For<ILogger<AnalyticsRecorder>>();
        return new AnalyticsRecorder(
            events,
            metrics,
            unitOfWork,
            entityTypes,
            currentUser,
            localizer,
            logger
        );
    }

    [Fact]
    public async Task RecordAsync_ContextTenantIdTakesPrecedenceOverHomeTenantId()
    {
        var homeTenantId = Guid.NewGuid();
        var contextTenantId = Guid.NewGuid();
        var currentUser = new FakeCurrentUser
        {
            TenantId = homeTenantId,
            ContextTenantId = contextTenantId,
        };
        var recorder = BuildRecorderWith(currentUser, out var events, out _);
        AnalyticsEvent? captured = null;
        await events.AddAsync(
            Arg.Do<AnalyticsEvent>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!
            .TenantId.Should()
            .Be(
                contextTenantId,
                "a system user acting under X-Tenant-Context must have the analytics event "
                    + "attributed to the tenant they are acting on, not their own home tenant"
            );
        captured.TenantId.Should().NotBe(homeTenantId);
    }

    [Fact]
    public async Task RecordAsync_UsesHomeTenantId_WhenNoContextOverrideExists()
    {
        var homeTenantId = Guid.NewGuid();
        var currentUser = new FakeCurrentUser { TenantId = homeTenantId, ContextTenantId = null };
        var recorder = BuildRecorderWith(currentUser, out var events, out _);
        AnalyticsEvent? captured = null;
        await events.AddAsync(
            Arg.Do<AnalyticsEvent>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        var result = await recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.TenantId.Should().Be(homeTenantId);
    }

    [Fact]
    public async Task RecordAsync_FailsClosed_WhenEffectiveTenantIdIsMissing()
    {
        var currentUser = new FakeCurrentUser { TenantId = null, ContextTenantId = null };
        var recorder = BuildRecorderWith(currentUser, out var events, out _);

        var result = await recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await events
            .DidNotReceive()
            .AddAsync(Arg.Any<AnalyticsEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void RecordAnalyticsEvent_HasNoTenantIdProperty_SoACallerCanNeverOverrideTheStampedTenant()
    {
        // The tenant stamp must come exclusively from ICurrentUser.EffectiveTenantId.
        // Asserting the contract has no TenantId member (structurally, via reflection)
        // proves no caller — command, DTO, event payload, or neutral cross-module
        // contract — can ever supply one, now or by future accidental addition.
        typeof(RecordAnalyticsEvent)
            .GetProperty("TenantId")
            .Should()
            .BeNull(
                "RecordAnalyticsEvent must never carry a caller-supplied TenantId; the "
                    + "recorder derives the tenant exclusively from ICurrentUser.EffectiveTenantId"
            );
    }

    [Fact]
    public async Task RecordAsync_NeverConsultsIdempotencyStore_WhenTenantContextIsMissing()
    {
        // Fail-closed happens before the idempotency lookup: an unauthenticated or
        // tenant-less caller must not be able to probe whether an idempotency key
        // exists for another tenant (a side channel this ordering closes off).
        var currentUser = new FakeCurrentUser { TenantId = null, ContextTenantId = null };
        var recorder = BuildRecorderWith(currentUser, out var events, out _);

        await recorder.RecordAsync(ValidEvent(idempotencyKey: "k-123"), CancellationToken.None);

        await events
            .DidNotReceive()
            .GetByIdempotencyKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // -- Concurrent-write race regression tests (idempotency-key race / daily-bucket
    // race, both proven by the Analytics forensic audit §2/§3 and fixed by adding a
    // real DB unique index on (TenantId, IdempotencyKey) plus a catch around
    // SaveChangesAsync in RecordAsync) -----------------------------------------------

    [Fact]
    public async Task RecordAsync_RecoversIdempotently_WhenConcurrentInsertWinsTheIdempotencyKeyRace()
    {
        // AnalyticsEventConfiguration's (TenantId, IdempotencyKey) index is now a real,
        // DB-enforced unique constraint (filtered WHERE IdempotencyKey IS NOT NULL).
        // Two truly concurrent RecordAsync calls for the same key can both pass the
        // sequential GetByIdempotencyKeyAsync pre-check above (both see "not found"),
        // then race on SaveChangesAsync -- the loser must recover by returning the
        // winner's id, exactly like the sequential idempotent-hit case, not propagate
        // the resulting DbUpdateException.
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        var winnerId = Guid.NewGuid();
        var winner = new AnalyticsEvent { Id = winnerId, IdempotencyKey = "k-race" };

        // Pre-check (before the insert attempt): nothing committed yet.
        // Post-failure recovery lookup: the concurrent winner is now visible.
        _events
            .GetByIdempotencyKeyAsync("k-race", Arg.Any<CancellationToken>())
            .Returns((AnalyticsEvent?)null, winner);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(UniqueViolation("IX_analytics_events_tenant_id_idempotency_key"));

        var result = await _recorder.RecordAsync(
            ValidEvent(idempotencyKey: "k-race"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(winnerId);
    }

    [Fact]
    public async Task RecordAsync_DegradesGracefully_WhenDailyBucketRaceCausesUniqueViolation()
    {
        // FoldIntoDailyProjectionAsync's (TenantId, EventName, BucketDateUtc) unique
        // index can be violated when a concurrent call creates today's bucket between
        // our read and this SaveChangesAsync. Per D-25 ("a missed analytics event has
        // no correctness or tenant-isolation consequence"), this must degrade
        // gracefully -- never fail or propagate into the caller's own operation.
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                UniqueViolation("IX_analytics_daily_metrics_tenant_id_event_name_bucket_date_utc")
            );

        var result = await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task RecordAsync_DegradesGracefully_WhenIdempotencyKeySet_ButCollisionWasNotTheIdempotencyRace()
    {
        // A unique-violation can also be the daily-bucket race (item 5) even when the
        // event happens to carry an idempotency key. If the post-failure recovery
        // lookup still finds nothing, that rules out the idempotency race -- fall back
        // to the same graceful degradation as the no-idempotency-key case, not an
        // exception.
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _events
            .GetByIdempotencyKeyAsync("k-other", Arg.Any<CancellationToken>())
            .Returns((AnalyticsEvent?)null);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                UniqueViolation("IX_analytics_daily_metrics_tenant_id_event_name_bucket_date_utc")
            );

        var result = await _recorder.RecordAsync(
            ValidEvent(idempotencyKey: "k-other"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(Guid.Empty);
    }

    [Fact]
    public async Task RecordAsync_DoesNotSwallowUnrelatedUniqueConstraintViolations()
    {
        // The provider confirmed a unique violation, but it is not one of the two
        // documented concurrency boundaries; it must propagate instead of disappearing.
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        var unrelatedFailure = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new PostgresException(
                "duplicate key",
                "ERROR",
                "ERROR",
                PostgresErrorCodes.UniqueViolation,
                constraintName: "IX_analytics_events_unrelated_unique"
            )
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(unrelatedFailure);

        var act = async () => await _recorder.RecordAsync(ValidEvent(), CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateException>();
    }
}
