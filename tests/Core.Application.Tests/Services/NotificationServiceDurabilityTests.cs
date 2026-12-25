using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DTOs;
using Core.Application.Features.Notification.Queries;
using Core.Application.Security;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Hubs;
using Core.Infrastructure.Persistence.Repositories;
using Core.Infrastructure.Services;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.Services;

/// <summary>
/// Verifies durable notification idempotency (<c>RP-14</c>), bilingual storage/push/query projection,
/// email-only <see cref="NotificationDispatchRecord"/> persistence, failed-send retry recovery, and
/// domain-agnostic <see cref="IContextualFieldRestrictionEvaluator"/> (<c>RP-10</c>) contracts.
/// </summary>
public sealed class NotificationServiceDurabilityTests
{
    [Fact]
    public async Task SendAsync_DeduplicatesByIdempotencyKey_AndPersistsFirstClassBilingualColumns()
    {
        var dbName = $"notif-dedup-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var clientProxy = Substitute.For<INotificationHubClient>();
        var emailQueue = Substitute.For<IEmailQueue>();
        var idEncryption = CreateRealIdEncryption();

        await using var provider = BuildProvider(
            dbName,
            tenantId,
            clientProxy,
            emailQueue,
            idEncryption
        );
        await SeedAdminAsync(provider, tenantId, userId, "user1@example.test");

        using (var sendScope = provider.CreateScope())
        {
            var svc = sendScope.ServiceProvider.GetRequiredService<INotificationService>();
            await svc.SendAsync(
                title: "Session updated",
                body: "Session shifted by 30 minutes",
                type: NotificationType.Info,
                target: NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                actionUrl: "/academy/sessions/1",
                metadataJson: null,
                ct: CancellationToken.None,
                idempotencyKey: "session-updated:v1",
                titleEn: "Session updated",
                titleAr: "تم تحديث الجلسة",
                bodyEn: "Session shifted by 30 minutes",
                bodyAr: "تم تقديم الجلسة 30 دقيقة"
            );

            // Second call with same idempotencyKey must be an idempotent no-op.
            await svc.SendAsync(
                title: "Session updated",
                body: "Session shifted by 30 minutes",
                type: NotificationType.Info,
                target: NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                actionUrl: "/academy/sessions/1",
                metadataJson: null,
                ct: CancellationToken.None,
                idempotencyKey: "session-updated:v1",
                titleEn: "Session updated",
                titleAr: "تم تحديث الجلسة",
                bodyEn: "Session shifted by 30 minutes",
                bodyAr: "تم تقديم الجلسة 30 دقيقة"
            );
        }

        using var verifyScope = provider.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        var rows = await db.UserNotifications.IgnoreQueryFilters().ToListAsync();
        rows.Count.Should().Be(1);
        rows[0].TitleEn.Should().Be("Session updated");
        rows[0].TitleAr.Should().Be("تم تحديث الجلسة");
        rows[0].BodyEn.Should().Be("Session shifted by 30 minutes");
        rows[0].BodyAr.Should().Be("تم تقديم الجلسة 30 دقيقة");
        rows[0].MetadataJson.Should().BeNull();

        var dispatches = await db.NotificationDispatchRecords.ToListAsync();
        dispatches.Count.Should().Be(1);
        dispatches[0].Status.Should().Be(NotificationDispatchStatus.Dispatched);
        dispatches[0].InAppDispatched.Should().BeTrue();
        dispatches[0].UserNotificationId.Should().Be(rows[0].Id);

        await clientProxy
            .Received(1)
            .ReceiveNotification(
                Arg.Is<NotificationPushDto>(dto =>
                    dto.TitleEn == "Session updated"
                    && dto.TitleAr == "تم تحديث الجلسة"
                    && dto.BodyEn == "Session shifted by 30 minutes"
                    && dto.BodyAr == "تم تقديم الجلسة 30 دقيقة"
                )
            );

        var queryHandler = new GetNotificationsQueryHandler(
            new NotificationRepository(db),
            idEncryption
        );
        var listResult = await queryHandler.Handle(
            new GetNotificationsQuery(userId, Page: 1, PageSize: 20),
            CancellationToken.None
        );
        listResult.IsSuccess.Should().BeTrue();
        listResult.Value.Items.Count.Should().Be(1);
        listResult.Value.Items[0].TitleAr.Should().Be("تم تحديث الجلسة");
        listResult.Value.Items[0].BodyAr.Should().Be("تم تقديم الجلسة 30 دقيقة");
    }

    [Fact]
    public async Task SendAsync_PersistsDispatchRecord_AndDeduplicates_WhenInAppDisabledEmailOnly()
    {
        var dbName = $"notif-email-only-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var clientProxy = Substitute.For<INotificationHubClient>();
        var emailQueue = Substitute.For<IEmailQueue>();
        var idEncryption = CreateRealIdEncryption();

        await using var provider = BuildProvider(
            dbName,
            tenantId,
            clientProxy,
            emailQueue,
            idEncryption
        );
        await SeedAdminAsync(provider, tenantId, userId, "emailonly@example.test");

        using (var prefScope = provider.CreateScope())
        {
            var db = prefScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            db.NotificationPreferences.AddRange(
                new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Channel = NotificationChannel.InApp,
                    Category = NotificationCategory.Activity,
                    Enabled = false,
                },
                new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Channel = NotificationChannel.Email,
                    Category = NotificationCategory.Activity,
                    Enabled = true,
                }
            );
            await db.SaveChangesAsync();
        }

        using (var sendScope = provider.CreateScope())
        {
            var svc = sendScope.ServiceProvider.GetRequiredService<INotificationService>();
            await svc.SendAsync(
                "Email Only Notice",
                "Check schedule",
                NotificationType.Info,
                NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                idempotencyKey: "email-only:1"
            );

            // Retry must suppress duplicate email even when no UserNotification row exists.
            await svc.SendAsync(
                "Email Only Notice",
                "Check schedule",
                NotificationType.Info,
                NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Activity,
                idempotencyKey: "email-only:1"
            );
        }

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        (await verifyDb.UserNotifications.IgnoreQueryFilters().CountAsync()).Should().Be(0);

        var dispatch = await verifyDb.NotificationDispatchRecords.SingleAsync();
        dispatch.InAppDispatched.Should().BeFalse();
        dispatch.EmailDispatched.Should().BeTrue();
        dispatch.Status.Should().Be(NotificationDispatchStatus.Dispatched);

        await emailQueue
            .Received(1)
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_RetriesFailedEmailSend_WithoutDuplicatingInAppNotification()
    {
        var dbName = $"notif-retry-{Guid.NewGuid():N}";
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var clientProxy = Substitute.For<INotificationHubClient>();
        var emailQueue = Substitute.For<IEmailQueue>();
        var idEncryption = CreateRealIdEncryption();

        var attempt = 0;
        emailQueue
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                attempt++;
                if (attempt == 1)
                {
                    return ValueTask.FromException(
                        new InvalidOperationException("SMTP gateway timeout")
                    );
                }

                return ValueTask.CompletedTask;
            });

        await using var provider = BuildProvider(
            dbName,
            tenantId,
            clientProxy,
            emailQueue,
            idEncryption
        );
        await SeedAdminAsync(provider, tenantId, userId, "retry@example.test");

        using (var firstScope = provider.CreateScope())
        {
            var svc = firstScope.ServiceProvider.GetRequiredService<INotificationService>();
            await svc.SendAsync(
                "Security alert",
                "MFA updated",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                idempotencyKey: "mfa-retry:1"
            );
        }

        using (var midScope = provider.CreateScope())
        {
            var db = midScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var failedRecord = await db.NotificationDispatchRecords.SingleAsync();
            failedRecord.Status.Should().Be(NotificationDispatchStatus.Failed);
            failedRecord.InAppDispatched.Should().BeTrue();
            failedRecord.EmailDispatched.Should().BeFalse();
            failedRecord.AttemptCount.Should().Be(1);
            failedRecord.LastError.Should().Contain("SMTP gateway timeout");
        }

        using (var retryScope = provider.CreateScope())
        {
            var svc = retryScope.ServiceProvider.GetRequiredService<INotificationService>();
            await svc.SendAsync(
                "Security alert",
                "MFA updated",
                NotificationType.Warning,
                NotificationTarget.User,
                userId: userId,
                tenantId: tenantId,
                category: NotificationCategory.Security,
                idempotencyKey: "mfa-retry:1"
            );
        }

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        // In-app notification created exactly once; email retried and marked dispatched cleanly.
        (await verifyDb.UserNotifications.IgnoreQueryFilters().CountAsync()).Should().Be(1);
        await clientProxy.Received(1).ReceiveNotification(Arg.Any<NotificationPushDto>());
        await emailQueue
            .Received(2)
            .QueueEmailAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());

        var finalRecord = await verifyDb.NotificationDispatchRecords.SingleAsync();
        finalRecord.Status.Should().Be(NotificationDispatchStatus.Dispatched);
        finalRecord.InAppDispatched.Should().BeTrue();
        finalRecord.EmailDispatched.Should().BeTrue();
        finalRecord.AttemptCount.Should().Be(2);
        finalRecord.LastError.Should().BeNull();
        finalRecord.DispatchedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task ContextualFieldRestrictionEvaluator_SupportsDomainAgnosticContextEvaluation()
    {
        IContextualFieldRestrictionEvaluator evaluator = new SampleAttributeFieldEvaluator();
        var matchingCtx = new FieldRestrictionContext(
            Resource: "crm.contacts",
            TenantId: Guid.NewGuid(),
            SubjectId: Guid.NewGuid(),
            ActorUserId: Guid.NewGuid(),
            SubjectType: "RestrictedProfile",
            Attributes: new Dictionary<string, string?> { ["restrictedTier"] = "true" }
        );
        var otherCtx = new FieldRestrictionContext(Resource: "crm.leads");

        evaluator.CanEvaluate(matchingCtx).Should().BeTrue();
        evaluator.CanEvaluate(otherCtx).Should().BeFalse();

        var fields = await evaluator.GetRestrictedFieldsAsync(matchingCtx);
        fields.Should().BeEquivalentTo(["personalPhone", "nationalId"]);
    }

    private sealed class SampleAttributeFieldEvaluator : IContextualFieldRestrictionEvaluator
    {
        public bool CanEvaluate(FieldRestrictionContext context) =>
            context.Attributes is not null
            && context.Attributes.TryGetValue("restrictedTier", out var flag)
            && string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);

        public Task<IReadOnlySet<string>> GetRestrictedFieldsAsync(
            FieldRestrictionContext context,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlySet<string>>(
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "personalPhone",
                    "nationalId",
                }
            );
    }

    private static ServiceProvider BuildProvider(
        string dbName,
        Guid tenantId,
        INotificationHubClient clientProxy,
        IEmailQueue emailQueue,
        IIdEncryptionService idEncryption
    )
    {
        var clients = Substitute.For<IHubClients<INotificationHubClient>>();
        clients.Group(Arg.Any<string>()).Returns(clientProxy);
        var hub = Substitute.For<IHubContext<NotificationHub, INotificationHubClient>>();
        hub.Clients.Returns(clients);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var services = new ServiceCollection();
        services.AddSingleton(new DatabaseOptions());
        services.AddSingleton(currentUser);
        services.AddDbContext<SqlServerIdentityDbContext>(opts => opts.UseInMemoryDatabase(dbName));
        services.AddScoped<IdentityDbContext>(sp =>
            sp.GetRequiredService<SqlServerIdentityDbContext>()
        );
        services.AddScoped<INotificationDbContext>(sp =>
            sp.GetRequiredService<SqlServerIdentityDbContext>()
        );
        services.AddSingleton(hub);
        services.AddSingleton(idEncryption);
        services.AddSingleton(emailQueue);
        services.AddLogging();
        services.AddSingleton<ILogger<NotificationService>>(
            NullLogger<NotificationService>.Instance
        );
        services.AddScoped<INotificationService, NotificationService>();

        return services.BuildServiceProvider();
    }

    private static async Task SeedAdminAsync(
        ServiceProvider provider,
        Guid tenantId,
        Guid userId,
        string email
    )
    {
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        db.Tenants.Add(
            new Tenant
            {
                Id = tenantId,
                Name = "Test Tenant",
                Code = $"t-{tenantId:N}"[..16],
            }
        );
        db.Users.Add(
            new global::Identity.Domain.Entities.User
            {
                Id = userId,
                TenantId = tenantId,
                Username = $"admin-{userId:N}"[..16],
                Email = email,
                PasswordHash = "hash",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();
    }

    private static IIdEncryptionService CreateRealIdEncryption() =>
        new IdEncryptionService(
            Microsoft.Extensions.Options.Options.Create(
                new IdEncryptionOptions
                {
                    Key = "test-strong-encryption-key-material-32bytes!",
                    RejectPlaceholderKeysInProduction = false,
                }
            )
        );
}
