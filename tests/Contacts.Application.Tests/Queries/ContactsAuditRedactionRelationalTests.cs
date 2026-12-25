using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Domain.Events;
using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Contacts.Domain.Entities;

namespace Contacts.Application.Tests.Queries;

public sealed class PartyKernelAuditRedactionRelationalTests
{
    [Fact]
    public async Task ContactPoint_value_is_redacted_in_create_update_and_delete_audit_payloads()
    {
        const string originalValue = "pii.contact@example.test";
        const string updatedValue = "+1-202-555-0142";
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();
        var interceptor = new AuditableEntityInterceptor(
            serviceProvider.GetRequiredService<IServiceScopeFactory>()
        );

        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AuditProbeDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        await using var context = new AuditProbeDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var contactPoint = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            Value = originalValue,
        };
        context.ContactPoints.Add(contactPoint);
        await context.SaveChangesAsync();

        var createMessage = Assert.Single(await context.OutboxMessages.ToListAsync());
        var createEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            createMessage.Content,
            JsonOptions
        );
        Assert.NotNull(createEvent);
        AssertPayloadRedacted(createEvent.AuditLog.NewValues!, originalValue);

        context.OutboxMessages.RemoveRange(await context.OutboxMessages.ToListAsync());
        await context.SaveChangesAsync();

        contactPoint.Value = updatedValue;
        await context.SaveChangesAsync();

        var updateMessage = Assert.Single(await context.OutboxMessages.ToListAsync());
        var updateEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            updateMessage.Content,
            JsonOptions
        );
        Assert.NotNull(updateEvent);
        AssertPayloadRedacted(updateEvent.AuditLog.OldValues!, originalValue);
        AssertPayloadRedacted(updateEvent.AuditLog.NewValues!, updatedValue);

        context.OutboxMessages.RemoveRange(await context.OutboxMessages.ToListAsync());
        await context.SaveChangesAsync();

        context.ContactPoints.Remove(contactPoint);
        await context.SaveChangesAsync();

        var deleteMessage = Assert.Single(await context.OutboxMessages.ToListAsync());
        var deleteEvent = JsonSerializer.Deserialize<EntityChangeAuditCommittedEvent>(
            deleteMessage.Content,
            JsonOptions
        );
        Assert.NotNull(deleteEvent);
        AssertPayloadRedacted(deleteEvent.AuditLog.OldValues!, updatedValue);
        Assert.Contains(
            "\"Value\":\"[REDACTED]\"",
            deleteEvent.AuditLog.OldValues!,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(
            updatedValue,
            deleteEvent.AuditLog.OldValues!,
            StringComparison.Ordinal
        );
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Fact]
    public void PartyKernel_person_organization_and_contact_values_are_marked_for_audit_redaction()
    {
        AssertRedacted<Contact>(nameof(Contact.DisplayName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.FullName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.GivenName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.MiddleNames));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.FamilyName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.FirstName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.LastName));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.DateOfBirth));
        AssertRedacted<PersonProfile>(nameof(PersonProfile.IsMinor));
        AssertRedacted<OrganizationProfile>(nameof(OrganizationProfile.LegalName));
        AssertRedacted<OrganizationProfile>(nameof(OrganizationProfile.TaxId));
        AssertRedacted<ContactPoint>(nameof(ContactPoint.Value));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true),
            $"{typeof(T).Name}.{propertyName} must not be copied into the audit log in plaintext."
        );
    }

    private static void AssertPayloadRedacted(string payload, string rawValue)
    {
        Assert.DoesNotContain(rawValue, payload, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(payload);
        Assert.Equal("[REDACTED]", json.RootElement.GetProperty("Value").GetString());
    }

    private sealed class AuditProbeDbContext(DbContextOptions<AuditProbeDbContext> options)
        : DbContext(options)
    {
        public DbSet<ContactPoint> ContactPoints => Set<ContactPoint>();
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContactPoint>().Ignore(entity => entity.ContactNavigation);
            modelBuilder.Entity<OutboxMessage>();
        }
    }
}
