using Core.Domain.Entities;
using Core.Infrastructure.Architecture;
using Communication.Domain.Entities;
using Communication.Domain.Enums;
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
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CommunicationDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CommunicationDbContext>();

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
                CorrelationId = "RES-AHLY-1001"
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                Channel = MessageChannel.Email,
                Provider = "Resend",
                ConfigJson = "{\"apiKey\":\"re_dev_city_mock_key\",\"fromEmail\":\"bookings@city-football.dev\"}",
                Phone = "+447911123456",
                Msg = "City Football Club: Pitch A slot confirmed for tomorrow at 10:00 UTC.",
                CorrelationId = "RES-CITY-2001"
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Twilio",
                ConfigJson = "{\"accountSid\":\"dev_twilio_falcon_mock_sid\",\"fromNumber\":\"+971500000000\"}",
                Phone = "+971501234567",
                Msg = "Desert Falcons: Panoramic Padel Court 1 booked. Match time: tomorrow 18:00 GST.",
                CorrelationId = "RES-FALCON-3001"
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Channel = MessageChannel.Email,
                Provider = "Smtp",
                ConfigJson = "{\"host\":\"smtp.mailtrap.io\",\"port\":2525}",
                Phone = "+15125550199",
                Msg = "Apex Aquatics: Lane 1 morning reservation confirmed. Locker access code: 4821.",
                CorrelationId = "RES-APEX-4001"
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Channel = MessageChannel.SMS,
                Provider = "Dev",
                ConfigJson = "{\"mode\":\"simulated\"}",
                Phone = "+201022233344",
                Msg = "Community Youth Sports: Grassroots pass reserved. Entry is free for youth under 16.",
                CorrelationId = "RES-COMM-5001"
            }
        };

        foreach (var cfg in channelConfigs)
        {
            // 1. Channel Configuration
            var existingConfig = await context.ChannelConfigurations
                .FirstOrDefaultAsync(c => c.TenantId == cfg.TenantId && c.Channel == cfg.Channel, ct);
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
                };
                await context.ChannelConfigurations.AddAsync(channel, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Sent SMS Log
            var existingLog = await context.SentSmsLogs
                .FirstOrDefaultAsync(l => l.TenantId == cfg.TenantId && l.CorrelationId == cfg.CorrelationId, ct);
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
                    CreatedAt = DateTime.UtcNow.AddDays(-2)
                };
                await context.SentSmsLogs.AddAsync(smsLog, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Communication dev data seeding complete ✅");
    }
}
