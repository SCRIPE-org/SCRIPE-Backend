using System.Linq;
using AstraFlow.Assertions;
using Identity.Application.Commands.Signup;

namespace Identity.Application.Tests;

/// <summary>
/// Regression coverage for RegisterTenantSelfServiceCommandValidator.
///
/// Primary focus: EditionId must be required. Self-service signup only calls Entitlements'
/// AssignEditionSelfServiceCommand (which publishes SubscriptionChangedEvent) when EditionId
/// is present on the request — see RegisterSelfServiceSagaCommandHandler. Without it, the
/// tenant's Super Admin role is created with 0 permissions and is never populated, since
/// SubscriptionChangedEventHandler.SyncSuperAdminRolePermissionsAsync never runs. That leaves
/// a fully provisioned tenant + admin + JWT that 403s on every action, with no in-product
/// recovery path. This must be rejected at validation time, before any tenant is created.
/// </summary>
public sealed class RegisterTenantSelfServiceCommandValidatorTests
{
    private readonly RegisterTenantSelfServiceCommandValidator _sut = new();

    private static RegisterTenantSelfServiceCommand Valid() =>
        new(
            EditionId: "enc_edition_123",
            BillingCycle: "Monthly",
            Currency: "USD",
            FullName: "Jane Doe",
            Email: "jane@acme.com",
            Password: "SuperSecret123",
            AcceptTerms: true,
            MarketingOptIn: false,
            EmailVerificationToken: "tok_abc123",
            WorkspaceName: "Acme Inc",
            Subdomain: "acme",
            Username: "jane",
            Region: "US",
            DefaultLocale: "en",
            Timezone: "UTC",
            DeviceInfo: "test-agent",
            IpAddress: "127.0.0.1",
            CheckoutMode: "free"
        );

    private bool HasErrorFor(RegisterTenantSelfServiceCommand cmd, string property) =>
        _sut.Validate(cmd).Errors.Any(e => e.PropertyName == property);

    [Fact]
    public void Valid_Command_Passes()
    {
        _sut.Validate(Valid()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void EditionId_Null_Fails()
    {
        HasErrorFor(
                Valid() with
                {
                    EditionId = null,
                },
                nameof(RegisterTenantSelfServiceCommand.EditionId)
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void EditionId_Empty_Fails()
    {
        HasErrorFor(
                Valid() with
                {
                    EditionId = "",
                },
                nameof(RegisterTenantSelfServiceCommand.EditionId)
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void EditionId_Whitespace_Fails()
    {
        HasErrorFor(
                Valid() with
                {
                    EditionId = "   ",
                },
                nameof(RegisterTenantSelfServiceCommand.EditionId)
            )
            .Should()
            .BeTrue();
    }

    [Fact]
    public void Missing_EditionId_Does_Not_Silently_Pass_As_Valid()
    {
        // Direct API callers that omit EditionId entirely (e.g. a raw HTTP POST skipping the
        // plan picker) must never reach the handler — this is the regression this test guards.
        var result = _sut.Validate(Valid() with { EditionId = null });
        result.IsValid.Should().BeFalse();
    }
}
