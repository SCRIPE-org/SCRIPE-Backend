using AwesomeAssertions;
using Compliance.Domain.Enums;
using Compliance.Infrastructure.Persistence;
using Compliance.Infrastructure.Providers;
using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Compliance.Application.Tests.Retention;

/// <summary>
/// Retention enforcement must never claim work it did not do — finding F-1.
///
/// WHAT WENT WRONG, AND WHY NOTHING CAUGHT IT
/// ------------------------------------------
/// <c>ComplianceUserDataAnonymizer.EnforceRetentionPolicyAsync</c> branched on the literals
/// <c>"ConsentHistory"</c> and <c>"DSRHistory"</c>. Neither is a member of
/// <see cref="RetentionCategory"/>, and <c>RetentionEnforcementJob</c> passes
/// <c>policy.Category.ToString()</c> — so <b>both branches were unreachable</b>. The bodies were
/// correct; only the guards could never match.
///
/// It went unnoticed because the method returned a bare <c>int</c>, and a zero was
/// indistinguishable from "nothing was old enough". The nightly job therefore recorded a
/// <i>successful</i> execution, every night, having anonymized nothing.
///
/// So these tests assert on the shape that removed the ambiguity: every category is either
/// <b>handled</b> or <b>explicitly declined with a reason</b>. A future rename that breaks the
/// mapping again fails here instead of going quiet.
/// </summary>
public sealed class RetentionEnforcementHonestyTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static ComplianceUserDataAnonymizer Sut()
    {
        var options = new DbContextOptionsBuilder<SqlServerComplianceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(TenantId);

        // The real EF configuration, not a mocked repository — same reasoning as
        // CustomFieldsTestDbContextFactory's own doc comment.
        var context = new SqlServerComplianceDbContext(options, new DatabaseOptions(), currentUser);

        return new ComplianceUserDataAnonymizer(
            context,
            NullLogger<ComplianceUserDataAnonymizer>.Instance
        );
    }

    // ── The two categories whose branches were dead ─────────────────────────────────────────────
    //
    // Asserted through the PURE GUARD rather than by calling the method, and that is not a shortcut:
    // the defect was entirely in the guard, and the anonymization bodies use ExecuteUpdateAsync,
    // which EF's in-memory provider cannot execute at all. Driving the guard tests the thing that
    // broke; driving the body would only test the provider.

    [Fact]
    public void ConsentRecords_ShouldBeOwned()
    {
        // THE REGRESSION. The branch existed and could never run, because it tested for
        // "ConsentHistory" while the enum member is ConsentRecords.
        ComplianceUserDataAnonymizer
            .OwnsCategory(nameof(RetentionCategory.ConsentRecords), out var parsed, out var reason)
            .Should()
            .BeTrue(
                "the ConsentRecords branch must be reachable from the string the job actually passes"
            );

        parsed.Should().Be(RetentionCategory.ConsentRecords);
        reason.Should().BeNull();
    }

    [Fact]
    public void DsrRecords_ShouldBeOwned()
    {
        // The second dead branch. It tested for "DSRHistory", which was not an enum member at all --
        // so the member had to be added for the branch to become reachable.
        ComplianceUserDataAnonymizer
            .OwnsCategory(nameof(RetentionCategory.DsrRecords), out var parsed, out _)
            .Should()
            .BeTrue();

        parsed.Should().Be(RetentionCategory.DsrRecords);
    }

    [Theory]
    [InlineData("ConsentHistory")]
    [InlineData("DSRHistory")]
    public void TheOldDeadStrings_ShouldNowBeDeclinedLoudly_NotSilentlyIgnored(string dead)
    {
        // If someone reintroduces the old literals, they must fail visibly rather than return the
        // silent zero that hid this for as long as it did.
        ComplianceUserDataAnonymizer.OwnsCategory(dead, out _, out var reason).Should().BeFalse();
        reason
            .Should()
            .NotBeNullOrWhiteSpace(
                "a declined category must say why, or an operator learns nothing from a failed execution"
            );
        reason.Should().Contain(dead);
    }

    // ── Every category is accounted for, one way or the other ───────────────────────────────────

    [Fact]
    public void EveryCategory_ShouldEitherBeOwnedOrDeclinedWithAReason()
    {
        // The structural pin. Driven off the enum itself, so a category added later is covered here
        // without anyone remembering to extend a list -- which is exactly the discipline that was
        // missing when the two literals drifted.
        foreach (var category in Enum.GetValues<RetentionCategory>())
        {
            var owned = ComplianceUserDataAnonymizer.OwnsCategory(
                category.ToString(),
                out var parsed,
                out var reason
            );

            if (owned)
            {
                parsed.Should().Be(category);
                reason.Should().BeNull();
            }
            else
            {
                reason
                    .Should()
                    .NotBeNullOrWhiteSpace($"category {category} was declined without a reason");
            }
        }
    }

    [Fact]
    public async Task ADeclinedCategory_ShouldReportZeroAndNotTouchTheDatabase()
    {
        // The decline path DOES run end to end -- it returns before any query -- so this exercises the
        // real method and pins that a decline never reports work.
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "ConsentHistory", 30, "Anonymize");

        outcome.Handled.Should().BeFalse();
        outcome.RecordsProcessed.Should().Be(0);
        outcome.NotHandledReason.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task ACategoryComplianceDoesNotOwn_ShouldBeDeclined_NotAnsweredWithZero()
    {
        // UserProfile is Identity's. Compliance must say "not mine" rather than return a zero the
        // job would read as "handled, nothing to do".
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(
                TenantId,
                nameof(RetentionCategory.UserProfile),
                30,
                "Anonymize"
            );

        outcome.Handled.Should().BeFalse();
        outcome.NotHandledReason.Should().Contain("UserProfile");
    }

    [Fact]
    public async Task AStringThatIsNotACategoryAtAll_ShouldBeDeclined()
    {
        var outcome = await Sut()
            .EnforceRetentionPolicyAsync(TenantId, "NotACategory", 30, "Anonymize");

        outcome.Handled.Should().BeFalse();
        outcome.NotHandledReason.Should().Contain("NotACategory");
    }

    [Fact]
    public void RetentionCategory_ShouldStillContainTheMembersTheAnonymizerDependsOn()
    {
        // Cheap, and it pins the rename that would silently re-break the mapping: the anonymizer
        // compares parsed enum members now, so a rename breaks the build — but the JOB stringifies,
        // and a renamed member changes the string a stored policy row resolves to.
        Enum.GetNames<RetentionCategory>().Should().Contain("ConsentRecords");
        Enum.GetNames<RetentionCategory>().Should().Contain("DsrRecords");
    }

    [Fact]
    public void DsrRecords_ShouldBeAppendedAtTheEnd_NotRenumberingExistingMembers()
    {
        // RetentionPolicy.Category is persisted as an int. Inserting the new member anywhere but the
        // end would silently repoint every stored policy row at a different category.
        ((int)RetentionCategory.UserProfile)
            .Should()
            .Be(0);
        ((int)RetentionCategory.AuditLogs).Should().Be(1);
        ((int)RetentionCategory.LoginHistory).Should().Be(2);
        ((int)RetentionCategory.ConsentRecords).Should().Be(5);
        ((int)RetentionCategory.AnalyticsData).Should().Be(7);
        ((int)RetentionCategory.DsrRecords).Should().Be(8);
    }

    [Fact]
    public async Task AFailedEnforcement_ShouldPropagate_NotBeSwallowedAsSuccess()
    {
        // EF's in-memory provider cannot execute ExecuteUpdateAsync, which makes it a convenient
        // stand-in for any database failure inside an owned branch.
        //
        // The assertion is the RETHROW. The original code caught every exception, logged it, and then
        // returned a count -- and RetentionEnforcementJob only marks an execution unsuccessful when an
        // anonymizer THROWS. So a failed enforcement produced a green execution row claiming the
        // retention obligation had been met. Same class of untruth as the fabricated count in
        // Identity, arrived at by a different route.
        //
        // It also serves as positive evidence that an owned category actually reaches its body: before
        // the guard was fixed, nothing here could have thrown, because the branch was unreachable.
        var act = async () =>
            await Sut()
                .EnforceRetentionPolicyAsync(
                    TenantId,
                    nameof(RetentionCategory.ConsentRecords),
                    30,
                    "Anonymize"
                );

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
