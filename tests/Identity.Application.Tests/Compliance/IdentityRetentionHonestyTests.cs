using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Identity.Infrastructure.Compliance;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Compliance;

/// <summary>
/// Retention enforcement must never claim work it did not do — finding F-2.
///
/// THE DEFECT THIS FILE EXISTS FOR
/// -------------------------------
/// <c>IdentityUserDataAnonymizer</c> handled the <c>LoginHistory</c> category like this:
///
/// <code>
/// logger.LogInformation("[Identity] Deleted LoginHistory older than {Days} days ...");
/// recordsProcessed = 100; // Simulated
/// </code>
///
/// Nothing was deleted. That <c>100</c> was returned to <c>RetentionEnforcementJob</c>, written onto
/// a persisted <c>RetentionExecution</c> row as <c>RecordsProcessed</c> and <c>RecordsDeleted</c>, and
/// served to administrators through <c>GetRetentionExecutionsQueryHandler</c>.
///
/// <b>That is categorically worse than a missing feature.</b> A gap leaves a question unanswered; a
/// placeholder count manufactures evidence that a retention obligation was met. If that execution
/// history is shown to an auditor, or relied on in a DSR response, the product asserts something
/// untrue about personal data. The <c>// Simulated</c> comment was honest to a developer reading the
/// file and invisible to everyone else.
///
/// Identity has no login-history table at all — login events are <c>AuditLog</c> rows, which belong to
/// the <c>AuditLogs</c> category. So the correct behaviour is to DECLINE the category and say why.
/// </summary>
public sealed class IdentityRetentionHonestyTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    private static IdentityUserDataAnonymizer Sut()
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantId);

        var context = new SqlServerIdentityDbContext(options, new DatabaseOptions(), currentUser);

        return new IdentityUserDataAnonymizer(
            context,
            NullLogger<IdentityUserDataAnonymizer>.Instance
        );
    }

    [Fact]
    public async Task LoginHistory_ShouldNeverReportAFabricatedCount()
    {
        // THE REGRESSION, asserted on the exact number that was invented. 100 was chosen by whoever
        // wrote the placeholder; asserting "not 100" pins the specific lie, and asserting zero pins
        // the general rule.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "LoginHistory", 30, "Delete");

        outcome.RecordsProcessed.Should().Be(0);
        outcome
            .RecordsProcessed.Should()
            .NotBe(
                100,
                "100 was the hardcoded placeholder that was persisted as RecordsDeleted and shown to admins"
            );
    }

    [Fact]
    public async Task LoginHistory_ShouldBeDeclined_SoTheJobCanReportTheGap()
    {
        // Declining is what turns an invisible no-op into a visible one: the job marks an execution
        // unsuccessful when NO module handles a category, so the misconfigured policy surfaces.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "LoginHistory", 30, "Delete");

        outcome.Handled.Should().BeFalse();
        outcome.NotHandledReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task LoginHistory_ShouldPointAtWhereTheDataActuallyLives()
    {
        // A reason that only says "not supported" sends an operator looking for a bug. Naming
        // AuditLog tells them the data exists and which category owns it.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "LoginHistory", 30, "Delete");

        outcome.NotHandledReason.Should().Contain("AuditLog");
    }

    [Theory]
    [InlineData("Delete")]
    [InlineData("Anonymize")]
    public async Task LoginHistory_ShouldBeDeclinedRegardlessOfExpiryAction(string expiryAction)
    {
        // The old code only fabricated on "Delete", so an Anonymize policy silently did nothing while
        // a Delete policy silently lied. Both must now behave identically.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "LoginHistory", 30, expiryAction);

        outcome.Handled.Should().BeFalse();
        outcome.RecordsProcessed.Should().Be(0);
    }

    [Fact]
    public async Task UserProfile_ShouldBeHandled_BecauseIdentityGenuinelyEnforcesIt()
    {
        // The one category Identity really implements. Handled with zero rows is the correct answer
        // for an empty database -- and it must be distinguishable from the declines above.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "UserProfile", 30, "Anonymize");

        outcome.Handled.Should().BeTrue();
        outcome.RecordsProcessed.Should().Be(0);
        outcome.NotHandledReason.Should().BeNull();
    }

    [Theory]
    [InlineData("AuditLogs")]
    [InlineData("Invoices")]
    [InlineData("Subscriptions")]
    [InlineData("ConsentRecords")]
    [InlineData("SessionData")]
    [InlineData("AnalyticsData")]
    [InlineData("DsrRecords")]
    [InlineData("NotACategoryAtAll")]
    public async Task EveryOtherCategory_ShouldBeDeclinedWithAReason(string category)
    {
        // Identity holds data for exactly one category. Everything else -- including strings that are
        // not categories at all -- must decline rather than fall through to a zero the job reads as
        // "handled".
        var outcome = await Sut().EnforceRetentionPolicyAsync(TenantId, category, 30, "Anonymize");

        outcome.Handled.Should().BeFalse();
        outcome.RecordsProcessed.Should().Be(0);
        outcome.NotHandledReason.Should().NotBeNullOrWhiteSpace();
    }
}
