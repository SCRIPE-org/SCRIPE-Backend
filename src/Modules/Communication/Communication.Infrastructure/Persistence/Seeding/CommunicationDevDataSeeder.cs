using Communication.Domain.Entities;
using Communication.Domain.Enums;
using Core.Application.Abstractions;
using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Communication.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Communication module.
/// Seeds tenant channel configurations (SMS/Email) and sample sent communication logs.
/// </summary>
public class CommunicationDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Communication";
    public int Order => 110;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CommunicationDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CommunicationDbContext>();
        var adminInfoResolver = scope.ServiceProvider.GetService<IAdminInfoResolver>();
        var platformSuperAdminId = adminInfoResolver is not null
            ? await adminInfoResolver.GetPlatformSuperAdminIdAsync(ct)
            : null;

        var channelConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Twilio",
                ConfigJson = "{\"accountSid\":\"dev_twilio_ahly_mock_sid\",\"fromNumber\":\"+201000000000\"}",
                Phone = "+201000000001",
                Msg = "Your booking for Pitch 1 at Al-Ahly Olympic Campus has been confirmed. See you on the pitch!",
                CorrelationId = "RES-AHLY-1001",
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                Channel = MessageChannel.Email,
                Provider = "Resend",
                ConfigJson = "{\"apiKey\":\"re_dev_city_mock_key\",\"fromEmail\":\"bookings@city-football.dev\"}",
                Phone = "+447911123456",
                Msg = "City Football Club: Pitch A slot confirmed for tomorrow at 10:00 UTC.",
                CorrelationId = "RES-CITY-2001",
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Twilio",
                ConfigJson = "{\"accountSid\":\"dev_twilio_falcon_mock_sid\",\"fromNumber\":\"+971500000000\"}",
                Phone = "+971501234567",
                Msg = "Desert Falcons: Panoramic Padel Court 1 booked. Match time: tomorrow 18:00 GST.",
                CorrelationId = "RES-FALCON-3001",
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Channel = MessageChannel.Email,
                Provider = "Smtp",
                ConfigJson = "{\"host\":\"smtp.mailtrap.io\",\"port\":2525}",
                Phone = "+15125550199",
                Msg = "Apex Aquatics: Lane 1 morning reservation confirmed. Locker access code: 4821.",
                CorrelationId = "RES-APEX-4001",
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Dev",
                ConfigJson = "{\"mode\":\"simulated\"}",
                Phone = "+201022233344",
                Msg = "Community Youth Sports: Grassroots pass reserved. Entry is free for youth under 16.",
                CorrelationId = "RES-COMM-5001",
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Twilio",
                ConfigJson = "{\"accountSid\":\"dev_twilio_acfc_mock_sid\",\"fromNumber\":\"+201100000000\"}",
                Phone = "+201100000001",
                Msg = "Arab Contractors FC: Stadium Pitch 1 slot confirmed at Othman Ahmed Othman Stadium!",
                CorrelationId = "RES-ACFC-1001",
            },
        };

        foreach (var cfg in channelConfigs)
        {
            // 1. Channel Configuration
            var existingConfig = await context
                .ChannelConfigurations.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    c => c.TenantId == cfg.TenantId && c.Channel == cfg.Channel,
                    ct
                );
            if (existingConfig == null)
            {
                var channel = new ChannelConfiguration
                {
                    Id = Guid.NewGuid(),
                    TenantId = cfg.TenantId,
                    Channel = cfg.Channel,
                    Provider = cfg.Provider,
                    ConfigurationJson = cfg.ConfigJson,
                    IsActive = true,
                    LastTestedAt = DateTime.UtcNow.AddDays(-1),
                    TestStatus = "Healthy",
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                };
                await context.ChannelConfigurations.AddAsync(channel, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Sent SMS Log
            var existingLog = await context
                .SentSmsLogs.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    l => l.TenantId == cfg.TenantId && l.CorrelationId == cfg.CorrelationId,
                    ct
                );
            if (existingLog == null)
            {
                var smsLog = new SentSmsLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = cfg.TenantId,
                    PhoneNumber = cfg.Phone,
                    Message = cfg.Msg,
                    DeliveryStatus = Communication.Domain.Enums.DeliveryStatus.Delivered,
                    SentAt = DateTime.UtcNow.AddDays(-2),
                    DeliveredAt = DateTime.UtcNow.AddDays(-2).AddSeconds(4),
                    CorrelationId = cfg.CorrelationId,
                    CreatedAt = DateTime.UtcNow.AddDays(-2),
                };
                await context.SentSmsLogs.AddAsync(smsLog, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 3. Message Templates & Published Versions ──
        var templates = new[]
        {
            new
            {
                Key = "venue_booking_confirmed",
                Channel = MessageChannel.Email,
                Subject = "Booking Confirmed: {{facilityName}} ({{reservationNumber}})",
                Body = "<h2>Booking Confirmed</h2><p>Dear {{userName}},</p><p>Your reservation for <strong>{{facilityName}}</strong> on {{bookingTime}} is confirmed under reference <strong>{{reservationNumber}}</strong>.</p><p>Best regards,<br/>The Operations Team</p>",
                Language = "en",
                Category = "Transactional",
                Tags = "venue,booking,confirmation",
                PlaceholderSchema = "[{\"key\":\"userName\",\"type\":\"text\",\"required\":true,\"sample\":\"Omar Farouk\"},{\"key\":\"facilityName\",\"type\":\"text\",\"required\":true,\"sample\":\"Stadium Pitch 1\"},{\"key\":\"bookingTime\",\"type\":\"text\",\"required\":true,\"sample\":\"Friday 18:00 UTC\"},{\"key\":\"reservationNumber\",\"type\":\"text\",\"required\":true,\"sample\":\"RES-AHLY-1002\"}]",
                VariablesJson = "[\"userName\",\"facilityName\",\"bookingTime\",\"reservationNumber\"]",
                UsageCount = 142,
            },
            new
            {
                Key = "venue_booking_confirmed",
                Channel = MessageChannel.Email,
                Subject = "تأكيد الحجز: {{facilityName}} ({{reservationNumber}})",
                Body = "<h2 dir='rtl'>تم تأكيد الحجز</h2><p dir='rtl'>عزيزي {{userName}}،</p><p dir='rtl'>تم تأكيد حجزك في <strong>{{facilityName}}</strong> بتاريخ {{bookingTime}} برقم حجز <strong>{{reservationNumber}}</strong>.</p><p dir='rtl'>مع تحياتنا،<br/>فريق العمليات</p>",
                Language = "ar",
                Category = "Transactional",
                Tags = "venue,booking,confirmation,arabic",
                PlaceholderSchema = "[{\"key\":\"userName\",\"type\":\"text\",\"required\":true,\"sample\":\"عمر فاروق\"},{\"key\":\"facilityName\",\"type\":\"text\",\"required\":true,\"sample\":\"الملعب الأولمبي\"},{\"key\":\"bookingTime\",\"type\":\"text\",\"required\":true,\"sample\":\"الجمعة 18:00\"},{\"key\":\"reservationNumber\",\"type\":\"text\",\"required\":true,\"sample\":\"RES-AHLY-1002\"}]",
                VariablesJson = "[\"userName\",\"facilityName\",\"bookingTime\",\"reservationNumber\"]",
                UsageCount = 98,
            },
            new
            {
                Key = "finance_invoice_receipt",
                Channel = MessageChannel.Email,
                Subject = "Official Payment Receipt: {{invoiceNumber}}",
                Body = "<h2>Payment Received</h2><p>Dear {{userName}},</p><p>We have successfully processed your payment of <strong>{{amount}} {{currency}}</strong> for invoice <strong>{{invoiceNumber}}</strong>.</p><p>Thank you for choosing SCRIPE.</p>",
                Language = "en",
                Category = "Finance",
                Tags = "finance,payment,receipt",
                PlaceholderSchema = "[{\"key\":\"userName\",\"type\":\"text\",\"required\":true,\"sample\":\"Farouk Abdel-Rahman\"},{\"key\":\"invoiceNumber\",\"type\":\"text\",\"required\":true,\"sample\":\"INV-AHLY-2026-001\"},{\"key\":\"amount\",\"type\":\"number\",\"required\":true,\"sample\":\"4500\"},{\"key\":\"currency\",\"type\":\"text\",\"required\":true,\"sample\":\"EGP\"}]",
                VariablesJson = "[\"userName\",\"invoiceNumber\",\"amount\",\"currency\"]",
                UsageCount = 67,
            },
        };

        foreach (var t in templates)
        {
            var existing = await context
                .MessageTemplates.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.Key == t.Key && x.Language == t.Language, ct);
            if (existing == null)
            {
                var template = new Core.Domain.Entities.MessageTemplate
                {
                    Id = Guid.NewGuid(),
                    Key = t.Key,
                    Channel = t.Channel,
                    Subject = t.Subject,
                    Body = t.Body,
                    Language = t.Language,
                    Category = t.Category,
                    Tags = t.Tags,
                    PlaceholderSchema = t.PlaceholderSchema,
                    Version = 1,
                    IsActive = true,
                    UsageCount = t.UsageCount,
                    LastUsedAt = DateTime.UtcNow.AddHours(-2),
                    CreatedAt = DateTime.UtcNow.AddDays(-30),
                };
                await context.MessageTemplates.AddAsync(template, ct);
                await context.SaveChangesAsync(ct);

                // Create published version 1
                var version = new MessageTemplateVersion
                {
                    Id = Guid.NewGuid(),
                    TemplateId = template.Id,
                    VersionNumber = 1,
                    Subject = t.Subject,
                    BodyHtml = t.Body,
                    BodyText = t.Subject,
                    Variables = t.VariablesJson,
                    PublishedAt = DateTime.UtcNow.AddDays(-30),
                    PublishedBy = platformSuperAdminId,
                    IsImmutable = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-30),
                };
                await context.MessageTemplateVersions.AddAsync(version, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 4. Sent Email Logs & Delivery Attempts ──
        var emails = new[]
        {
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                To = "omar.farouk@ahlyclub.eg",
                Subject = "Al-Ahly SC — Booking Confirmation RES-AHLY-1002",
                Body = "<h2>Booking Confirmed</h2><p>Dear Omar Farouk,</p><p>Your slot on Pitch 1 (11v11 FIFA Grade Natural Turf) is confirmed for Friday 19:00 UTC.</p>",
                Status = EmailDeliveryStatus.Sent,
                SentAt = (DateTime?)DateTime.UtcNow.AddHours(-18),
                ScheduledAt = DateTime.UtcNow.AddHours(-18),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                To = "farouk.rahman@consulting-eg.com",
                Subject = "Al-Ahly SC — Payment Receipt REC-AHLY-2026-001",
                Body = "<h2>Payment Received</h2><p>Dear Farouk,</p><p>We acknowledge receipt of 4,500 EGP for Youth Academy Q4 Registration.</p>",
                Status = EmailDeliveryStatus.Sent,
                SentAt = (DateTime?)DateTime.UtcNow.AddDays(-3),
                ScheduledAt = DateTime.UtcNow.AddDays(-3),
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                To = "sarah.mansour@falconclub.ae",
                Subject = "Desert Falcons — Medical Clearance Acknowledged",
                Body = "<h2>Clearance Complete</h2><p>Dear Dr. Sarah Mansour,</p><p>All tournament players have been cleared for competition play.</p>",
                Status = EmailDeliveryStatus.Sent,
                SentAt = (DateTime?)DateTime.UtcNow.AddHours(-6),
                ScheduledAt = DateTime.UtcNow.AddHours(-6),
            },
        };

        foreach (var em in emails)
        {
            var existing = await context
                .SentEmailLogs.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x => x.TenantId == em.TenantId && x.Subject == em.Subject && x.To == em.To,
                    ct
                );
            if (existing == null)
            {
                var emailLog = new Core.Domain.Entities.SentEmailLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = em.TenantId,
                    To = em.To,
                    Subject = em.Subject,
                    Body = em.Body,
                    Status = em.Status,
                    SentAt = em.SentAt,
                    ScheduledAt = em.ScheduledAt,
                    CreatedAt = em.ScheduledAt,
                };
                await context.SentEmailLogs.AddAsync(emailLog, ct);
                await context.SaveChangesAsync(ct);

                // Add DeliveryAttempt
                var attempt = new DeliveryAttempt
                {
                    Id = Guid.NewGuid(),
                    SentEmailLogId = emailLog.Id,
                    AttemptNumber = 1,
                    AttemptedAt = em.SentAt ?? DateTime.UtcNow,
                    ResultCode = "250",
                    ResultMessage = "2.0.0 OK Message delivered to remote SMTP queue",
                    IsSuccessful = true,
                    CreatedAt = em.SentAt ?? DateTime.UtcNow,
                };
                await context.DeliveryAttempts.AddAsync(attempt, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Communication dev data seeding complete ✅");
    }
}
