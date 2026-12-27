using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Events;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Application.Common;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.Leads;

/// <summary>
/// Regression tests verifying pre-commit quota reservation, rollback release, durable Outbox/Inbox
/// recovery, unlimited-plan parity, and committed transition-order serialization across all CRM
/// lead quota boundaries (<c>CreateLead</c>, <c>ConvertLead</c>, <c>MoveLeadStage</c>,
/// <c>UpdateLead</c>, and <c>QualifyLead</c>).
/// </summary>
public sealed class CrmLeadQuotaLifecycleAndOutboxTests
{
    private static readonly JsonSerializerOptions OutboxJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class TestCrmDbContext(
        DbContextOptions<TestCrmDbContext> options,
        ICurrentUser? currentUser = null
    ) : CRMDbContext(options, new DatabaseOptions(), currentUser);

    private sealed class StatefulStandingQuotaService : IQuotaCounterService
    {
        private readonly object _gate = new();
        private readonly Dictionary<Guid, Guid> _activeLeases = new();
        private readonly int _maxLimit;

        public StatefulStandingQuotaService(int maxLimit, int initialUsed = 0)
        {
            _maxLimit = maxLimit;
            Used = initialUsed;
            ModifiedAtUtc = DateTime.UtcNow;
        }

        public int Used { get; private set; }
        public int Reserved { get; private set; }
        public DateTime ModifiedAtUtc { get; private set; }
        public bool FailNextSync { get; set; }

        public Task<bool> TryReserveSlotAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_maxLimit != -1 && Used + Reserved >= _maxLimit)
                    return Task.FromResult(false);
                Reserved++;
                return Task.FromResult(true);
            }
        }

        public Task ConfirmReservationAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (Reserved > 0)
                    Reserved--;
                Used++;
                return Task.CompletedTask;
            }
        }

        public Task ReleaseReservationAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (Reserved > 0)
                    Reserved--;
                return Task.CompletedTask;
            }
        }

        public Task IncrementUsedAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                Used++;
                return Task.CompletedTask;
            }
        }

        public Task DecrementUsedAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (Used > 0)
                    Used--;
                return Task.CompletedTask;
            }
        }

        public Task<bool> ReconcileAsync(
            Guid tenantId,
            string resourceType,
            int used,
            int reserved,
            DateTime periodStartUtc,
            CancellationToken ct = default
        ) => Task.FromResult(true);

        public Task<QuotaPoolStatus?> GetPoolStatusAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        ) => Task.FromResult<QuotaPoolStatus?>(null);

        public Task<QuotaReservationLeaseResult> TryReserveSlotsAsync(
            Guid tenantId,
            string resourceType,
            int count,
            TimeSpan ttl,
            string correlationKey,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_maxLimit != -1 && Used + Reserved + count > _maxLimit)
                {
                    var rem = Math.Max(0, _maxLimit - Used - Reserved);
                    return Task.FromResult(
                        new QuotaReservationLeaseResult(
                            false,
                            null,
                            0,
                            rem,
                            _maxLimit,
                            "Quota exceeded."
                        )
                    );
                }

                var leaseId = Guid.NewGuid();
                Reserved += count;
                _activeLeases[leaseId] = tenantId;
                var remAfter =
                    _maxLimit == -1 ? int.MaxValue : Math.Max(0, _maxLimit - Used - Reserved);
                return Task.FromResult(
                    new QuotaReservationLeaseResult(true, leaseId, count, remAfter, _maxLimit, null)
                );
            }
        }

        public Task ReconcileReservationLeaseAsync(
            Guid leaseId,
            int actualConfirmedCount,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_activeLeases.Remove(leaseId))
                {
                    if (Reserved > 0)
                        Reserved--;
                    Used += actualConfirmedCount;
                }
                return Task.CompletedTask;
            }
        }

        public Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task<QuotaStatusSnapshot> GetQuotaStatusAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                var rem = _maxLimit == -1 ? int.MaxValue : Math.Max(0, _maxLimit - Used - Reserved);
                return Task.FromResult(
                    new QuotaStatusSnapshot(true, Used, Reserved, _maxLimit, rem)
                );
            }
        }

        public Task EnsureCounterAsync(
            Guid tenantId,
            string resourceType,
            int maxLimit,
            int currentUsed,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task<StandingQuotaStamp?> GetStandingQuotaVersionStampAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                return Task.FromResult<StandingQuotaStamp?>(
                    new StandingQuotaStamp(true, ModifiedAtUtc)
                );
            }
        }

        public Task<StandingQuotaSyncStatus?> TrySynchronizeStandingQuotaAsync(
            Guid tenantId,
            string resourceType,
            int? authoritativeUsedCount,
            Guid? leaseId = null,
            bool releaseLegacyReservation = false,
            StandingQuotaStamp? expectedStamp = null,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (FailNextSync)
                {
                    FailNextSync = false;
                    return Task.FromResult<StandingQuotaSyncStatus?>(
                        StandingQuotaSyncStatus.Failed
                    );
                }

                if (
                    expectedStamp is { Exists: true }
                    && expectedStamp.ModifiedAtUtc != ModifiedAtUtc
                )
                {
                    return Task.FromResult<StandingQuotaSyncStatus?>(
                        StandingQuotaSyncStatus.StaleConflict
                    );
                }

                if (leaseId.HasValue && _activeLeases.Remove(leaseId.Value))
                {
                    if (Reserved > 0)
                        Reserved--;
                }
                else if (releaseLegacyReservation && Reserved > 0)
                {
                    Reserved--;
                }

                if (authoritativeUsedCount.HasValue)
                {
                    Used = Math.Max(0, authoritativeUsedCount.Value);
                }

                ModifiedAtUtc = ModifiedAtUtc.AddMilliseconds(1);
                return Task.FromResult<StandingQuotaSyncStatus?>(StandingQuotaSyncStatus.Applied);
            }
        }
    }

    private static TestCrmDbContext CreateDbContext(string dbName, ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<TestCrmDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new TestCrmDbContext(options, currentUser);
    }

    private static ICurrentUser CreateCurrentUser(Guid tenantId, Guid userId)
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedUser.Returns(true);
        user.HasPermission(Arg.Any<string>()).Returns(true);
        return user;
    }

    private static ICrmRecordVisibilityPolicy CreateAllowAllVisibility()
    {
        var vis = Substitute.For<ICrmRecordVisibilityPolicy>();
        vis.CanViewRecordAsync(
                Arg.Any<CrmLead>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        vis.CanViewRecordAsync(
                Arg.Any<CrmOpportunity>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        vis.ResolveActiveGrantsAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CrmGrantEntityType?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(CrmActiveGrants.Empty);
        return vis;
    }

    private static IIdEncryptionService CreatePassthroughEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci => Guid.TryParse(ci.Arg<string>(), out var id) ? id : (Guid?)null);
        return enc;
    }

    private static IRestrictedFieldsResolver CreateNoRestrictedFields()
    {
        var res = Substitute.For<IRestrictedFieldsResolver>();
        res.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        return res;
    }

    private static async Task<(
        CrmPipeline LeadPipeline,
        CrmPipeline DealPipeline
    )> SeedPipelinesAsync(CRMDbContext db, Guid tenantId)
    {
        var leadPipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityType = "lead",
            Key = "lead.default",
            NameEn = "Default Lead Pipeline",
            IsDefault = true,
            IsActive = true,
            Stages =
            {
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "lead.new",
                    LabelEn = "New",
                    StatusCategory = "todo",
                    SortOrder = 1,
                },
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "lead.qualified",
                    LabelEn = "Qualified",
                    StatusCategory = "done",
                    SortOrder = 2,
                },
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "lead.converted",
                    LabelEn = "Converted",
                    StatusCategory = "done",
                    TriggerDealConversion = true,
                    SortOrder = 3,
                },
            },
        };

        var dealPipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityType = "opportunity",
            Key = "default",
            NameEn = "Default Deal Pipeline",
            IsDefault = true,
            IsActive = true,
            Stages =
            {
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    StageKey = "default.discovery",
                    LabelEn = "Discovery",
                    StatusCategory = "in_progress",
                    SortOrder = 1,
                },
            },
        };

        db.Pipelines.AddRange(leadPipeline, dealPipeline);
        await db.SaveChangesAsync();
        return (leadPipeline, dealPipeline);
    }

    [Fact]
    public async Task UpdateLead_RevertConverted_WhenQuotaFullRejects_AndWhenSaveFailsReleasesReservation()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        var dbName = $"crm-update-revert-{Guid.NewGuid():N}";
        await using var db = CreateDbContext(dbName, user);
        var (leadPipe, dealPipe) = await SeedPipelinesAsync(db, tenantId);

        var oppId = Guid.NewGuid();
        var convertedLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Converted Lead",
            Status = LeadStatus.Converted,
            StageKey = "lead.converted",
            PipelineId = leadPipe.Id,
            ConvertedOpportunityId = oppId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        var activeOtherLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Occupying Slot Lead",
            Status = LeadStatus.New,
            StageKey = "lead.new",
            PipelineId = leadPipe.Id,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "Initial Opp",
            LeadId = convertedLead.Id,
            PipelineId = dealPipe.Id,
            StageId = dealPipe.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        db.Leads.AddRange(convertedLead, activeOtherLead);
        db.Opportunities.Add(opp);
        await db.SaveChangesAsync();

        var fullQuota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 1);
        var handler = new UpdateLeadCommandHandler(
            new CrmLeadRepository(db),
            new CRMUnitOfWork(db),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            Substitute.For<ICrmIdempotencyStore>(),
            new CrmOpportunityRepository(db),
            new CrmPipelineRepository(db),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: fullQuota
            )
        );

        var blocked = await handler.Handle(
            new UpdateLeadCommand(
                LeadId: convertedLead.Id.ToString("N"),
                TargetStatus: LeadStatus.Qualified,
                ExpectedRowVersion: Convert.ToBase64String(convertedLead.RowVersion!),
                IdempotencyKey: "update-revert-full-01"
            ),
            CancellationToken.None
        );

        Assert.False(blocked.IsSuccess);
        Assert.Equal("CRM_QUOTA_EXCEEDED", blocked.Error.Code);
        Assert.Equal(LeadStatus.Converted, convertedLead.Status);
        Assert.False(opp.IsDeleted);
        Assert.Equal(1, fullQuota.Used);
        Assert.Equal(0, fullQuota.Reserved);

        // Save failure after reservation releases hold cleanly.
        var roomyQuota = new StatefulStandingQuotaService(maxLimit: 2, initialUsed: 1);
        var failingUow = Substitute.For<ICRMUnitOfWork>();
        failingUow
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("Simulated DB failure"));

        var failingHandler = new UpdateLeadCommandHandler(
            new CrmLeadRepository(db),
            failingUow,
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            Substitute.For<ICrmIdempotencyStore>(),
            new CrmOpportunityRepository(db),
            new CrmPipelineRepository(db),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: roomyQuota
            )
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            failingHandler.Handle(
                new UpdateLeadCommand(
                    LeadId: convertedLead.Id.ToString("N"),
                    TargetStatus: LeadStatus.Qualified,
                    ExpectedRowVersion: Convert.ToBase64String(convertedLead.RowVersion!),
                    IdempotencyKey: "update-revert-fail-02"
                ),
                CancellationToken.None
            )
        );
        await failingUow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(0, roomyQuota.Reserved);
        Assert.Equal(1, roomyQuota.Used);
    }

    [Fact]
    public async Task MoveLeadStage_RevertConvertedToTodo_FullRejects_FailureReleases_AndUnlimitedSucceeds()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        var dbName = $"crm-move-revert-{Guid.NewGuid():N}";
        await using var db = CreateDbContext(dbName, user);
        var (leadPipe, _) = await SeedPipelinesAsync(db, tenantId);

        var leadA = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Lead A",
            Status = LeadStatus.Converted,
            StageKey = "lead.converted",
            PipelineId = leadPipe.Id,
            ConvertedOpportunityId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        var leadB = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Lead B",
            Status = LeadStatus.New,
            StageKey = "lead.new",
            PipelineId = leadPipe.Id,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        db.Leads.AddRange(leadA, leadB);
        await db.SaveChangesAsync();

        var fullQuota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 1);
        var blockedHandler = new MoveLeadStageCommandHandler(
            new CrmLeadRepository(db),
            new CrmPipelineRepository(db),
            new CRMUnitOfWork(db),
            user,
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: fullQuota
            )
        );

        var blocked = await blockedHandler.Handle(
            new MoveLeadStageCommand(
                leadA.Id.ToString("N"),
                "lead.new",
                ExpectedRowVersion: Convert.ToBase64String(leadA.RowVersion!)
            ),
            CancellationToken.None
        );
        Assert.False(blocked.IsSuccess);
        Assert.Equal("CRM_QUOTA_EXCEEDED", blocked.Error.Code);
        Assert.Equal(LeadStatus.Converted, leadA.Status);
        Assert.Equal(0, fullQuota.Reserved);
        Assert.Equal(1, fullQuota.Used);

        // Save failure after reservation releases hold cleanly.
        var failingQuota = new StatefulStandingQuotaService(maxLimit: 2, initialUsed: 1);
        var failingUow = Substitute.For<ICRMUnitOfWork>();
        failingUow
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns<Task<int>>(_ => throw new InvalidOperationException("Simulated move failure"));
        var failingMoveHandler = new MoveLeadStageCommandHandler(
            new CrmLeadRepository(db),
            new CrmPipelineRepository(db),
            failingUow,
            user,
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: failingQuota
            )
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            failingMoveHandler.Handle(
                new MoveLeadStageCommand(
                    leadA.Id.ToString("N"),
                    "lead.new",
                    ExpectedRowVersion: Convert.ToBase64String(leadA.RowVersion!)
                ),
                CancellationToken.None
            )
        );
        await failingUow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(0, failingQuota.Reserved);
        Assert.Equal(1, failingQuota.Used);

        // Reload cleanly (previous call mutated in-memory tracked leadA before UOW threw)
        db.Entry(leadA).Reload();

        // Unlimited (-1) succeeds cleanly and converges Used = 2.
        var unlimitedQuota = new StatefulStandingQuotaService(maxLimit: -1, initialUsed: 1);
        var unlimitedHandler = new MoveLeadStageCommandHandler(
            new CrmLeadRepository(db),
            new CrmPipelineRepository(db),
            new CRMUnitOfWork(db),
            user,
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: unlimitedQuota
            )
        );

        var allowed = await unlimitedHandler.Handle(
            new MoveLeadStageCommand(
                leadA.Id.ToString("N"),
                "lead.new",
                ExpectedRowVersion: Convert.ToBase64String(leadA.RowVersion!)
            ),
            CancellationToken.None
        );
        Assert.True(allowed.IsSuccess);
        Assert.Equal(LeadStatus.New, leadA.Status);
        Assert.Equal(2, unlimitedQuota.Used);
        Assert.Equal(0, unlimitedQuota.Reserved);
    }

    [Fact]
    public async Task QualifyLead_RevertConverted_WhenQuotaFull_RejectsBeforeMutating()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        await using var db = CreateDbContext($"crm-qualify-revert-{Guid.NewGuid():N}", user);
        var (leadPipe, dealPipe) = await SeedPipelinesAsync(db, tenantId);

        var oppId = Guid.NewGuid();
        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Qualify Revert Blocked",
            Status = LeadStatus.Converted,
            StageKey = "lead.converted",
            PipelineId = leadPipe.Id,
            ConvertedOpportunityId = oppId,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        var opp = new CrmOpportunity
        {
            Id = oppId,
            TenantId = tenantId,
            Title = "Open Deal",
            LeadId = lead.Id,
            PipelineId = dealPipe.Id,
            StageId = dealPipe.Stages.First().Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        db.Leads.Add(lead);
        db.Opportunities.Add(opp);
        await db.SaveChangesAsync();

        var fullQuota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 1);
        var handler = new QualifyLeadCommandHandler(
            new CrmLeadRepository(db),
            new CRMUnitOfWork(db),
            Substitute.For<ICrmIdempotencyStore>(),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            new CrmOpportunityRepository(db),
            new CrmPipelineRepository(db),
            governanceDependencies: new CrmStageGovernanceDependencies(
                quotaCounterService: fullQuota
            )
        );

        var blocked = await handler.Handle(
            new QualifyLeadCommand(
                lead.Id.ToString("N"),
                QualificationDecision.Qualified,
                ExpectedRowVersion: Convert.ToBase64String(lead.RowVersion!),
                IdempotencyKey: "qualify-revert-full-01"
            ),
            CancellationToken.None
        );
        Assert.False(blocked.IsSuccess);
        Assert.Equal("CRM_QUOTA_EXCEEDED", blocked.Error.Code);
        Assert.Equal(LeadStatus.Converted, lead.Status);
        Assert.False(opp.IsDeleted);
        Assert.Equal(0, fullQuota.Reserved);
    }

    [Fact]
    public async Task QuotaSettlement_WhenPostCommitSyncFails_OutboxEventRecoversAndDeduplicates()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        await using var db = CreateDbContext($"crm-outbox-recover-{Guid.NewGuid():N}", user);
        var (leadPipe, _) = await SeedPipelinesAsync(db, tenantId);

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Recoverable Outbox Lead",
            Status = LeadStatus.Qualified,
            StageKey = "lead.qualified",
            PipelineId = leadPipe.Id,
            VerifiedContactId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();

        var quota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 1)
        {
            FailNextSync = true,
        };

        var convertHandler = new ConvertLeadToOpportunityCommandHandler(
            new CrmLeadRepository(db),
            new CrmOpportunityRepository(db),
            new CrmPipelineRepository(db),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            new CRMUnitOfWork(db),
            Substitute.For<ICrmIdempotencyStore>(),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(quotaCounterService: quota)
        );

        var converted = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                lead.Id.ToString("N"),
                "Converted Deal",
                1000m,
                IdempotencyKey: "outbox-recover-01"
            ),
            CancellationToken.None
        );
        Assert.True(converted.IsSuccess);
        Assert.Equal(LeadStatus.Converted, lead.Status);
        // Immediate post-commit sync failed -> counter temporarily stale at 1, OutboxMessage left unprocessed!
        Assert.Equal(1, quota.Used);

        var outboxMsg = await db.OutboxMessages.SingleAsync();
        Assert.Null(outboxMsg.ProcessedOn);
        var domainEvt = JsonSerializer.Deserialize<CrmLeadQuotaTransitionedEvent>(
            outboxMsg.Content,
            OutboxJson
        )!;

        // Outbox consumer recovers the missed settlement and marks both Outbox & Inbox settled.
        var outboxHandler = new CrmLeadQuotaTransitionedEventHandler(
            new CrmLeadRepository(db),
            quota
        );
        await outboxHandler.Handle(
            new DomainEventNotification<CrmLeadQuotaTransitionedEvent>(domainEvt),
            CancellationToken.None
        );

        Assert.Equal(0, quota.Used);
        Assert.NotNull(outboxMsg.ProcessedOn);

        // Re-delivering the same event must be a complete no-op via Inbox deduplication.
        await outboxHandler.Handle(
            new DomainEventNotification<CrmLeadQuotaTransitionedEvent>(domainEvt),
            CancellationToken.None
        );
        Assert.Equal(0, quota.Used);
    }

    [Fact]
    public async Task MoveLeadStage_OverlappingReverseAndReconvert_SettlesInCommittedOrderLeavingZeroUsed()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        var dbName = $"crm-overlap-order-{Guid.NewGuid():N}";
        await using var setupDb = CreateDbContext(dbName, user);
        var (leadPipe, _) = await SeedPipelinesAsync(setupDb, tenantId);

        var leadId = Guid.NewGuid();
        setupDb.Leads.Add(
            new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                Title = "Overlap Lead",
                Status = LeadStatus.Converted,
                StageKey = "lead.converted",
                PipelineId = leadPipe.Id,
                ConvertedOpportunityId = Guid.NewGuid(),
                VerifiedContactId = Guid.NewGuid(),
                RowVersion = Guid.NewGuid().ToByteArray(),
            }
        );
        await setupDb.SaveChangesAsync();

        var quota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 0);
        var rCommitted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseR = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await using var rDb = CreateDbContext(dbName, user);
        var rInnerUow = new CRMUnitOfWork(rDb);
        var rPausedUow = Substitute.For<ICRMUnitOfWork>();
        rPausedUow
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async ci =>
            {
                var written = await rInnerUow.SaveChangesAsync(ci.Arg<CancellationToken>());
                rCommitted.TrySetResult();
                await releaseR.Task;
                return written;
            });

        var rHandler = new MoveLeadStageCommandHandler(
            new CrmLeadRepository(rDb),
            new CrmPipelineRepository(rDb),
            rPausedUow,
            user,
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(quotaCounterService: quota)
        );

        // Request R commits Lead as New, then pauses BEFORE post-commit settlement while C runs.
        var rTask = rHandler.Handle(
            new MoveLeadStageCommand(leadId.ToString("N"), "lead.new"),
            CancellationToken.None
        );
        await rCommitted.Task;

        // Request C reads the committed New lead and transitions it back to Converted FIRST.
        await using var cDb = CreateDbContext(dbName, user);
        var cHandler = new MoveLeadStageCommandHandler(
            new CrmLeadRepository(cDb),
            new CrmPipelineRepository(cDb),
            new CRMUnitOfWork(cDb),
            user,
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(quotaCounterService: quota)
        );

        var cResult = await cHandler.Handle(
            new MoveLeadStageCommand(leadId.ToString("N"), "lead.converted"),
            CancellationToken.None
        );
        Assert.True(cResult.IsSuccess);

        // Release R so R finishes settlement AFTER C already converted back to Converted.
        releaseR.TrySetResult();
        var rResult = await rTask;
        Assert.True(rResult.IsSuccess);

        Assert.Equal(0, quota.Used);
        Assert.Equal(0, quota.Reserved);

        // Next CreateLead with Max=1 MUST succeed!
        await using var createDb = CreateDbContext(dbName, user);
        var createHandler = new CreateLeadCommandHandler(
            new CrmLeadRepository(createDb),
            new CRMUnitOfWork(createDb),
            Substitute.For<ICrmIdempotencyStore>(),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            quotaCounterService: quota,
            pipelineRepository: new CrmPipelineRepository(createDb)
        );
        var createResult = await createHandler.Handle(
            new CreateLeadCommand("Fresh Lead After Race", IdempotencyKey: "create-after-race-01"),
            CancellationToken.None
        );
        Assert.True(createResult.IsSuccess);
        Assert.Equal(1, quota.Used);
        Assert.Equal(0, quota.Reserved);
    }

    [Fact]
    public async Task ConvertLeadThenCreateLead_AtMaxOne_SucceedsImmediatelyAndReplayDoesNotDoubleRelease()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        var dbName = $"crm-dyoi8-{Guid.NewGuid():N}";
        await using var db = CreateDbContext(dbName, user);
        await SeedPipelinesAsync(db, tenantId);

        var receipts =
            new Dictionary<(Guid Tenant, string Op, string Hash), CrmIdempotencyReceipt>();
        var idempStore = Substitute.For<ICrmIdempotencyStore>();
        idempStore
            .GetReceiptAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                receipts.TryGetValue(
                    (ci.ArgAt<Guid>(0), ci.ArgAt<string>(1), ci.ArgAt<string>(2)),
                    out var r
                )
                    ? r
                    : null
            );
        idempStore
            .When(s => s.AddReceipt(Arg.Any<CrmIdempotencyReceipt>()))
            .Do(ci =>
            {
                var r = ci.Arg<CrmIdempotencyReceipt>();
                receipts[(r.TenantId ?? Guid.Empty, r.OperationKey, r.IdempotencyKeyHash)] = r;
            });

        var quota = new StatefulStandingQuotaService(maxLimit: 1, initialUsed: 0);
        var enc = CreatePassthroughEncryption();
        var vis = CreateAllowAllVisibility();
        var fls = CreateNoRestrictedFields();
        var leadRepo = new CrmLeadRepository(db);
        var pipeRepo = new CrmPipelineRepository(db);
        var uow = new CRMUnitOfWork(db);

        var createHandler = new CreateLeadCommandHandler(
            leadRepo,
            uow,
            idempStore,
            user,
            vis,
            enc,
            fls,
            quotaCounterService: quota,
            pipelineRepository: pipeRepo
        );

        var first = await createHandler.Handle(
            new CreateLeadCommand("Lead #1", IdempotencyKey: "dyoi8-create-0001"),
            CancellationToken.None
        );
        Assert.True(first.IsSuccess);
        Assert.Equal(1, quota.Used);

        // Set VerifiedContactId directly so conversion passes PD-1 gate.
        var lead1Entity = await db.Leads.SingleAsync();
        lead1Entity.VerifiedContactId = Guid.NewGuid();
        await db.SaveChangesAsync();

        var convertHandler = new ConvertLeadToOpportunityCommandHandler(
            leadRepo,
            new CrmOpportunityRepository(db),
            pipeRepo,
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            uow,
            idempStore,
            user,
            vis,
            enc,
            fls,
            governanceDependencies: new CrmStageGovernanceDependencies(quotaCounterService: quota)
        );

        var convertCmd = new ConvertLeadToOpportunityCommand(
            lead1Entity.Id.ToString("N"),
            "Lead #1 Deal",
            500m,
            IdempotencyKey: "dyoi8-convert-0001"
        );
        var converted = await convertHandler.Handle(convertCmd, CancellationToken.None);
        Assert.True(converted.IsSuccess);
        Assert.Equal(0, quota.Used);

        var second = await createHandler.Handle(
            new CreateLeadCommand("Lead #2", IdempotencyKey: "dyoi8-create-0002"),
            CancellationToken.None
        );
        Assert.True(second.IsSuccess);
        Assert.Equal(1, quota.Used);

        // Replaying the earlier conversion must NOT double-release Lead #2's slot!
        var replayedConvert = await convertHandler.Handle(convertCmd, CancellationToken.None);
        Assert.True(replayedConvert.IsSuccess);
        Assert.True(replayedConvert.Value.Lead.IsReplay);
        Assert.Equal(1, quota.Used);
    }

    [Fact]
    public async Task CreateLead_ConcurrentWithConversionSettlement_ConvergesWithoutDoubleCountingOrOverwrite()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateCurrentUser(tenantId, userId);
        var dbName = $"crm-create-convert-race-{Guid.NewGuid():N}";
        await using var setupDb = CreateDbContext(dbName, user);
        var (leadPipe, _) = await SeedPipelinesAsync(setupDb, tenantId);

        var lead1 = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Existing Active Lead",
            Status = LeadStatus.Qualified,
            StageKey = "lead.qualified",
            PipelineId = leadPipe.Id,
            VerifiedContactId = Guid.NewGuid(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };
        setupDb.Leads.Add(lead1);
        await setupDb.SaveChangesAsync();

        var quota = new StatefulStandingQuotaService(maxLimit: 2, initialUsed: 1);
        var createCommitted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        var releaseCreate = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        await using var createDb = CreateDbContext(dbName, user);
        var createInnerUow = new CRMUnitOfWork(createDb);
        var pausedCreateUow = Substitute.For<ICRMUnitOfWork>();
        pausedCreateUow
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(async ci =>
            {
                var written = await createInnerUow.SaveChangesAsync(ci.Arg<CancellationToken>());
                createCommitted.TrySetResult();
                await releaseCreate.Task;
                return written;
            });

        var createHandler = new CreateLeadCommandHandler(
            new CrmLeadRepository(createDb),
            pausedCreateUow,
            Substitute.For<ICrmIdempotencyStore>(),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            quotaCounterService: quota,
            pipelineRepository: new CrmPipelineRepository(createDb)
        );

        // CreateLead commits Lead #2 in DB (count=2 including Lead #1), then pauses BEFORE settlement.
        var createTask = createHandler.Handle(
            new CreateLeadCommand("Concurrent Lead #2", IdempotencyKey: "race-create-0001"),
            CancellationToken.None
        );
        await createCommitted.Task;

        // Meanwhile ConvertLead commits conversion of Lead #1 (count becomes 1) and settles FIRST.
        await using var convertDb = CreateDbContext(dbName, user);
        var convertHandler = new ConvertLeadToOpportunityCommandHandler(
            new CrmLeadRepository(convertDb),
            new CrmOpportunityRepository(convertDb),
            new CrmPipelineRepository(convertDb),
            Substitute.For<ICrmAccountContactRefRepository>(),
            Substitute.For<ICrmPersonContactRefRepository>(),
            Substitute.For<ICrmContactOperationCorrelationRepository>(),
            new CRMUnitOfWork(convertDb),
            Substitute.For<ICrmIdempotencyStore>(),
            user,
            CreateAllowAllVisibility(),
            CreatePassthroughEncryption(),
            CreateNoRestrictedFields(),
            governanceDependencies: new CrmStageGovernanceDependencies(quotaCounterService: quota)
        );
        var convResult = await convertHandler.Handle(
            new ConvertLeadToOpportunityCommand(
                lead1.Id.ToString("N"),
                "Converted Deal #1",
                1000m,
                IdempotencyKey: "race-convert-0001"
            ),
            CancellationToken.None
        );
        Assert.True(convResult.IsSuccess);

        // Release CreateLead so its post-commit settlement runs AFTER conversion already settled.
        releaseCreate.TrySetResult();
        var createResult = await createTask;
        Assert.True(createResult.IsSuccess);

        // Exactly Lead #2 remains active & un-converted: Used MUST be 1 and Reserved MUST be 0 (not 2 or 0).
        Assert.Equal(1, quota.Used);
        Assert.Equal(0, quota.Reserved);
    }
}
