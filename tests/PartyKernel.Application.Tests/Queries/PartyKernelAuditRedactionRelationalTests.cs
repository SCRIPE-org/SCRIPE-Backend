using System.Text.Json;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Application.Tests.Queries;

public sealed class PartyKernelAuditRedactionRelationalTests
{
    [Fact]
    public async Task ContactPoint_value_is_redacted_in_create_update_and_delete_audit_payloads()
    {
        const string originalValue = "pii.contact@example.test";
        const string updatedValue = "+1-202-555-0142";
        var audit = Substitute.For<IAuditService>();
        using var serviceProvider = new ServiceCollection()
            .AddSingleton(audit)
            .BuildServiceProvider();
        var interceptor = new AuditableEntityInterceptor(
            serviceProvider.GetRequiredService<IServiceScopeFactory>());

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
            PartyId = Guid.NewGuid(),
            Value = originalValue,
        };
        context.ContactPoints.Add(contactPoint);
        await context.SaveChangesAsync();

        var createArguments = Assert.Single(audit.ReceivedCalls()).GetArguments();
        AssertPayloadRedacted((string)createArguments[4]!, originalValue);

        audit.ClearReceivedCalls();
        contactPoint.Value = updatedValue;
        await context.SaveChangesAsync();

        var updateArguments = Assert.Single(audit.ReceivedCalls()).GetArguments();
        AssertPayloadRedacted((string)updateArguments[3]!, originalValue);
        AssertPayloadRedacted((string)updateArguments[4]!, updatedValue);

        audit.ClearReceivedCalls();
        context.ContactPoints.Remove(contactPoint);
        await context.SaveChangesAsync();

        var deleteArguments = audit.ReceivedCalls().Select(call => call.GetArguments()).ToArray();
        Assert.Contains(deleteArguments, arguments =>
            arguments[3] is string payload && payload.Contains("\"Value\":\"[REDACTED]\"", StringComparison.Ordinal));
        foreach (var arguments in deleteArguments)
        {
            Assert.DoesNotContain(updatedValue, arguments[3]?.ToString() ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain(updatedValue, arguments[4]?.ToString() ?? string.Empty, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void PartyKernel_person_organization_and_contact_values_are_marked_for_audit_redaction()
    {
        AssertRedacted<Party>(nameof(Party.DisplayName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.FullName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.GivenName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.MiddleNames));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.FamilyName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.FirstName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.LastName));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.DateOfBirth));
        AssertRedacted<PartyPerson>(nameof(PartyPerson.IsMinor));
        AssertRedacted<PartyOrganization>(nameof(PartyOrganization.LegalName));
        AssertRedacted<PartyOrganization>(nameof(PartyOrganization.TaxId));
        AssertRedacted<ContactPoint>(nameof(ContactPoint.Value));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true),
            $"{typeof(T).Name}.{propertyName} must not be copied into the audit log in plaintext.");
    }

    private static void AssertPayloadRedacted(string payload, string rawValue)
    {
        Assert.DoesNotContain(rawValue, payload, StringComparison.Ordinal);
        using var json = JsonDocument.Parse(payload);
        Assert.Equal("[REDACTED]", json.RootElement.GetProperty("Value").GetString());
    }

    private sealed class AuditProbeDbContext(DbContextOptions<AuditProbeDbContext> options) : DbContext(options)
    {
        public DbSet<ContactPoint> ContactPoints => Set<ContactPoint>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContactPoint>().Ignore(entity => entity.PartyNavigation);
        }
    }
}
