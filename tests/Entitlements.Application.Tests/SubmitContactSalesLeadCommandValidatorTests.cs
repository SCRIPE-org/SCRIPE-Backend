using System.Linq;
using Entitlements.Application.Commands.Leads.SubmitContactSalesLead;
using AwesomeAssertions;

namespace Entitlements.Application.Tests;

/// <summary>
/// Security tests for the public contact-sales lead validator.
///
/// These inputs are AllowAnonymous, persisted, and interpolated into HTML emails (the
/// subject embeds CompanyName + ContactName). The validator caps every field's length,
/// enforces a real email address, and rejects disposable/throwaway domains — preventing
/// oversized payloads and stuffing the email subject/body via the contact-sales form.
/// </summary>
public sealed class SubmitContactSalesLeadCommandValidatorTests
{
    private readonly SubmitContactSalesLeadCommandValidator _sut = new();

    private static SubmitContactSalesLeadCommand Valid() => new(
        CompanyName: "Acme Corp",
        ContactName: "Jane Doe",
        Email: "jane@acme.com",
        Phone: "+1 555 0100",
        EditionKey: "enterprise",
        Message: "We'd like a demo.",
        BusinessType: "saas",
        TeamSize: "50-100",
        PrimaryPriority: "compliance");

    private bool HasErrorFor(SubmitContactSalesLeadCommand cmd, string property) =>
        _sut.Validate(cmd).Errors.Any(e => e.PropertyName == property);

    [Fact]
    public void Valid_Lead_Passes()
    {
        _sut.Validate(Valid()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void CompanyName_Empty_Fails()
    {
        HasErrorFor(Valid() with { CompanyName = "" }, nameof(SubmitContactSalesLeadCommand.CompanyName))
            .Should().BeTrue();
    }

    [Fact]
    public void CompanyName_TooLong_Fails()
    {
        HasErrorFor(Valid() with { CompanyName = new string('A', 201) }, nameof(SubmitContactSalesLeadCommand.CompanyName))
            .Should().BeTrue();
    }

    [Fact]
    public void ContactName_TooLong_Fails()
    {
        HasErrorFor(Valid() with { ContactName = new string('B', 201) }, nameof(SubmitContactSalesLeadCommand.ContactName))
            .Should().BeTrue();
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public void Email_Invalid_Fails(string email)
    {
        HasErrorFor(Valid() with { Email = email }, nameof(SubmitContactSalesLeadCommand.Email))
            .Should().BeTrue();
    }

    [Theory]
    [InlineData("evil@mailinator.com")]
    [InlineData("temp@guerrillamail.com")]
    [InlineData("throwaway@10minutemail.com")]
    public void Email_Disposable_Fails(string email)
    {
        HasErrorFor(Valid() with { Email = email }, nameof(SubmitContactSalesLeadCommand.Email))
            .Should().BeTrue();
    }

    [Fact]
    public void Message_TooLong_Fails()
    {
        HasErrorFor(Valid() with { Message = new string('x', 4001) }, nameof(SubmitContactSalesLeadCommand.Message))
            .Should().BeTrue();
    }

    [Fact]
    public void Phone_TooLong_Fails()
    {
        HasErrorFor(Valid() with { Phone = new string('9', 41) }, nameof(SubmitContactSalesLeadCommand.Phone))
            .Should().BeTrue();
    }

    [Fact]
    public void Optional_PersistedFields_RespectEntityLengthLimits()
    {
        var command = Valid() with
        {
            EditionKey = new string('e', 101),
            BusinessType = new string('b', 101),
            TeamSize = new string('t', 51),
            PrimaryPriority = new string('p', 101),
        };

        var errors = _sut.Validate(command).Errors.Select(error => error.PropertyName).ToHashSet();

        errors.Should().Contain(nameof(SubmitContactSalesLeadCommand.EditionKey));
        errors.Should().Contain(nameof(SubmitContactSalesLeadCommand.BusinessType));
        errors.Should().Contain(nameof(SubmitContactSalesLeadCommand.TeamSize));
        errors.Should().Contain(nameof(SubmitContactSalesLeadCommand.PrimaryPriority));
    }

    [Fact]
    public void Optional_Fields_Null_Passes()
    {
        var cmd = Valid() with { Phone = null, EditionKey = null, Message = null, BusinessType = null, TeamSize = null, PrimaryPriority = null };
        _sut.Validate(cmd).IsValid.Should().BeTrue();
    }
}
