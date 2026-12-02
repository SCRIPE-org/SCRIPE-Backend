using System.Reflection;
using System.Text.Json;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Infrastructure.Persistence;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Academy.Application.Tests.Security;

public sealed class AcademyAuditRedactionMetadataTests
{
    private static readonly JsonSerializerOptions AuditOutboxJsonOptions = new(
        JsonSerializerDefaults.Web
    );

    [Theory]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.PhoneNumber))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.QrCodeToken))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.NationalId))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.GuardianName))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.GuardianPhone))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.EmergencyContactName))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.EmergencyContactPhone))]
    [InlineData(typeof(AcademyAthlete), nameof(AcademyAthlete.MedicalNotes))]
    [InlineData(typeof(ExternalLocation), nameof(ExternalLocation.Address))]
    [InlineData(typeof(ExternalLocation), nameof(ExternalLocation.ContactName))]
    [InlineData(typeof(ExternalLocation), nameof(ExternalLocation.ContactPhone))]
    [InlineData(typeof(AcademyTrial), nameof(AcademyTrial.RubricBreakdownJson))]
    [InlineData(typeof(AcademyTrial), nameof(AcademyTrial.TechnicalNotes))]
    [InlineData(typeof(AcademyTrial), nameof(AcademyTrial.AdminDecisionNotes))]
    [InlineData(typeof(AcademyEnrollment), nameof(AcademyEnrollment.Notes))]
    [InlineData(typeof(TrainingSession), nameof(TrainingSession.ObjectivesEn))]
    [InlineData(typeof(TrainingSession), nameof(TrainingSession.ObjectivesAr))]
    [InlineData(typeof(TrainingSession), nameof(TrainingSession.PartnerReservationReference))]
    [InlineData(typeof(TrainingSession), nameof(TrainingSession.CancellationReason))]
    public void SensitiveDomainProperties_CarryAuditRedactedAttribute(
        Type entityType,
        string propertyName
    )
    {
        var prop = entityType.GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance
        );
        prop.Should().NotBeNull($"{entityType.Name}.{propertyName} must exist");
        prop!
            .IsDefined(typeof(AuditRedactedAttribute), inherit: true)
            .Should()
            .BeTrue(
                $"{entityType.Name}.{propertyName} must carry [AuditRedacted] so AuditableEntityInterceptor masks outbox audit logs"
            );
    }

    [Fact]
    public void AcademyDtos_DeclareRequiredSensitiveAndRedactAttributes_AndOmitQrCodeTokenFromAthleteDto()
    {
        typeof(AthleteDto)
            .GetProperty("QrCodeToken")
            .Should()
            .BeNull("AthleteDto must never expose raw QrCodeToken on list or detail endpoints");

        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(AthleteDto),
            nameof(AthleteDto.PhoneNumber)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(AthleteDto),
            nameof(AthleteDto.NationalId)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(AthleteDto),
            nameof(AthleteDto.GuardianPhone)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(AthleteDto),
            nameof(AthleteDto.EmergencyContactPhone)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(AthleteDto),
            nameof(AthleteDto.MedicalNotes)
        );

        AssertHasAttribute<AstraRedactAttribute>(
            typeof(AthleteQrDto),
            nameof(AthleteQrDto.CardToken)
        );
        AssertHasAttribute<AstraRedactAttribute>(
            typeof(AthleteQrDto),
            nameof(AthleteQrDto.QrCodeDataUri)
        );
        AssertHasAttribute<AstraRedactAttribute>(
            typeof(AthleteCardDto),
            nameof(AthleteCardDto.CardToken)
        );
        AssertHasAttribute<AstraRedactAttribute>(
            typeof(AthleteCardDto),
            nameof(AthleteCardDto.QrCodeDataUri)
        );

        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(GuardianSummaryDto),
            nameof(GuardianSummaryDto.GuardianPhone)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(GroupRosterItemDto),
            nameof(GroupRosterItemDto.EmergencyPhone)
        );
        AssertHasAttribute<AstraSensitiveAttribute>(
            typeof(GroupRosterItemDto),
            nameof(GroupRosterItemDto.EmergencyContactPhone)
        );
    }

    [Fact]
    public void AcademyDbContext_EnforcesUniqueQrCodeTokenIndex_AndOwnsOutboxTableMigrations()
    {
        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase($"meta-academy-{Guid.NewGuid():N}")
            .Options;

        using var db = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" }
        );

        var athleteEntity = db.Model.FindEntityType(typeof(AcademyAthlete));
        athleteEntity.Should().NotBeNull();

        var qrIndex = athleteEntity!
            .GetIndexes()
            .SingleOrDefault(idx =>
                idx.Properties.Count == 1
                && idx.Properties[0].Name == nameof(AcademyAthlete.QrCodeToken)
            );
        qrIndex.Should().NotBeNull();
        qrIndex!.IsUnique.Should().BeTrue("QrCodeToken index must be unique across athletes");

        var designTimeModel =
            db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model;
        var outboxEntity = designTimeModel.FindEntityType(typeof(OutboxMessage));
        outboxEntity.Should().NotBeNull();
        outboxEntity!.IsTableExcludedFromMigrations().Should().BeFalse();
    }

    [Fact]
    public async Task AuditableEntityInterceptor_RedactsSensitiveFieldsInOutboxPayloads_OnCreateAndUpdate()
    {
        using var sp = new ServiceCollection().BuildServiceProvider();
        var interceptor = new AuditableEntityInterceptor(
            sp.GetRequiredService<IServiceScopeFactory>()
        );

        var options = new DbContextOptionsBuilder<PostgreSqlAcademyDbContext>()
            .UseInMemoryDatabase($"audit-redaction-{Guid.NewGuid():N}")
            .AddInterceptors(interceptor)
            .Options;

        await using var db = new PostgreSqlAcademyDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", Schema = "academy" }
        );

        var tenantId = Guid.NewGuid();
        var athlete = new AcademyAthlete
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = Guid.NewGuid(),
            AthleteProfileId = Guid.NewGuid(),
            MembershipNumber = "ATH-00077",
            PhoneNumber = "SECRET-PHONE-001",
            QrCodeToken = "SECRET-QR-TOKEN-001",
            FirstNameEn = "Zaid",
            LastNameEn = "Al-Harthi",
            FirstNameAr = "زيد",
            LastNameAr = "الحارثي",
            DateOfBirth = new DateOnly(2013, 8, 12),
            Gender = "Male",
            IsMinor = true,
            NationalId = "SECRET-NID-001",
            GuardianName = "SECRET-GUARDIAN-NAME-001",
            GuardianPhone = "SECRET-GUARDIAN-PHONE-001",
            EmergencyContactName = "SECRET-EMG-NAME-001",
            EmergencyContactPhone = "SECRET-EMG-PHONE-001",
            MedicalNotes = "SECRET-MEDICAL-001",
            IntakeDate = new DateOnly(2026, 9, 1),
        };

        var location = new ExternalLocation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Public Pitch",
            NameAr = "ملعب عام",
            Address = "SECRET-ADDRESS-001",
            ContactName = "SECRET-CONTACT-NAME-001",
            ContactPhone = "SECRET-CONTACT-PHONE-001",
        };

        var trial = new AcademyTrial
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteId = athlete.Id,
            OfferingId = Guid.NewGuid(),
            ScheduledDate = new DateOnly(2026, 9, 10),
            RubricBreakdownJson = "SECRET-RUBRIC-001",
            TechnicalNotes = "SECRET-TECH-NOTE-001",
            AdminDecisionNotes = "SECRET-DECISION-NOTE-001",
        };

        var enrollment = new AcademyEnrollment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AthleteId = athlete.Id,
            OfferingId = trial.OfferingId,
            EnrollmentDate = new DateOnly(2026, 9, 15),
            Status = EnrollmentStatus.PendingFinance,
            Notes = "SECRET-ENROLL-NOTE-001",
        };

        db.Athletes.Add(athlete);
        db.ExternalLocations.Add(location);
        db.Trials.Add(trial);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var createOutbox = await db.Set<OutboxMessage>().AsNoTracking().ToListAsync();
        createOutbox.Should().HaveCount(4);

        var secrets = new[]
        {
            "SECRET-PHONE-001",
            "SECRET-QR-TOKEN-001",
            "SECRET-NID-001",
            "SECRET-GUARDIAN-NAME-001",
            "SECRET-GUARDIAN-PHONE-001",
            "SECRET-EMG-NAME-001",
            "SECRET-EMG-PHONE-001",
            "SECRET-MEDICAL-001",
            "SECRET-ADDRESS-001",
            "SECRET-CONTACT-NAME-001",
            "SECRET-CONTACT-PHONE-001",
            "SECRET-RUBRIC-001",
            "SECRET-TECH-NOTE-001",
            "SECRET-DECISION-NOTE-001",
            "SECRET-ENROLL-NOTE-001",
        };

        foreach (var message in createOutbox)
        {
            var evt = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
                message.Content,
                AuditOutboxJsonOptions
            );
            evt.Should().NotBeNull();
            evt!.AuditLog.NewValues.Should().NotBeNull();
            evt.AuditLog.NewValues!.Should().Contain("[REDACTED]");

            foreach (var secret in secrets)
            {
                message.Content.Should().NotContain(secret);
                evt.AuditLog.NewValues.Should().NotContain(secret);
            }
        }

        db.Set<OutboxMessage>().RemoveRange(await db.Set<OutboxMessage>().ToListAsync());
        await db.SaveChangesAsync();

        athlete.NationalId = "SECRET-NID-UPDATED-002";
        athlete.GuardianPhone = "SECRET-GUARDIAN-UPDATED-002";
        await db.SaveChangesAsync();

        var updateMessage = Assert.Single(
            await db.Set<OutboxMessage>().AsNoTracking().ToListAsync()
        );
        var updateEvt = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            updateMessage.Content,
            AuditOutboxJsonOptions
        );
        updateEvt.Should().NotBeNull();
        updateEvt!.AuditLog.OldValues.Should().Contain("\"NationalId\":\"[REDACTED]\"");
        updateEvt.AuditLog.OldValues.Should().Contain("\"GuardianPhone\":\"[REDACTED]\"");
        updateEvt.AuditLog.NewValues.Should().Contain("\"NationalId\":\"[REDACTED]\"");
        updateEvt.AuditLog.NewValues.Should().Contain("\"GuardianPhone\":\"[REDACTED]\"");
        updateMessage.Content.Should().NotContain("SECRET-NID-001");
        updateMessage.Content.Should().NotContain("SECRET-NID-UPDATED-002");
        updateMessage.Content.Should().NotContain("SECRET-GUARDIAN-PHONE-001");
        updateMessage.Content.Should().NotContain("SECRET-GUARDIAN-UPDATED-002");
    }

    private static void AssertHasAttribute<TAttribute>(Type type, string propertyName)
        where TAttribute : Attribute
    {
        var prop = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        prop.Should().NotBeNull($"{type.Name}.{propertyName} must exist");
        prop!
            .IsDefined(typeof(TAttribute), inherit: true)
            .Should()
            .BeTrue($"{type.Name}.{propertyName} must carry [{typeof(TAttribute).Name}]");
    }
}
