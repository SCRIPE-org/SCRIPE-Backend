using Core.Application.Idempotency;
using FluentValidation.TestHelper;
using Venue.Application.Commands;
using Venue.Application.Validators;

namespace Venue.Application.Tests.Validators;

/// <summary>
/// Validates FluentValidation coverage for all GuestExperience commands including BE-035 key length guards.
/// </summary>
public sealed class GuestExperienceCommandValidatorTests
{
    private static readonly string OverLimitKey = new('k', IdempotencyConstants.MaxKeyLength + 1);
    private static readonly string MaxLengthKey = new('k', IdempotencyConstants.MaxKeyLength);

    /// <summary>Verifies <see cref="ExchangeGuestSessionCommandValidator"/> accepts a valid token and key.</summary>
    [Fact]
    public void ExchangeGuestSession_WithValidTokenAndKey_ShouldPass()
    {
        var validator = new ExchangeGuestSessionCommandValidator();
        var command = new ExchangeGuestSessionCommand("guest-fragment-token")
        {
            IdempotencyKey = MaxLengthKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>Verifies <see cref="ExchangeGuestSessionCommandValidator"/> rejects empty tokens and oversized idempotency keys.</summary>
    [Fact]
    public void ExchangeGuestSession_WithMissingTokenOrOversizedKey_ShouldFail()
    {
        var validator = new ExchangeGuestSessionCommandValidator();
        var command = new ExchangeGuestSessionCommand("   ") { IdempotencyKey = OverLimitKey };

        var result = validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Token);
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    /// <summary>Verifies <see cref="GenerateGuestAccessCommandValidator"/> accepts valid reservation ids and keys.</summary>
    [Fact]
    public void GenerateGuestAccess_WithValidCommand_ShouldPass()
    {
        var validator = new GenerateGuestAccessCommandValidator();
        var command = new GenerateGuestAccessCommand("enc-resv-1")
        {
            IdempotencyKey = MaxLengthKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>Verifies <see cref="GenerateGuestAccessCommandValidator"/> rejects empty ids and oversized idempotency keys.</summary>
    [Fact]
    public void GenerateGuestAccess_WithEmptyIdOrOversizedKey_ShouldFail()
    {
        var validator = new GenerateGuestAccessCommandValidator();
        var command = new GenerateGuestAccessCommand("") { IdempotencyKey = OverLimitKey };

        var result = validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EncryptedReservationId);
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    /// <summary>Verifies <see cref="RevokeGuestAccessCommandValidator"/> accepts optional reasons and bounded keys.</summary>
    [Fact]
    public void RevokeGuestAccess_WithValidCommand_ShouldPass()
    {
        var validator = new RevokeGuestAccessCommandValidator();
        var command = new RevokeGuestAccessCommand("enc-resv-1", "Customer requested reset")
        {
            IdempotencyKey = MaxLengthKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>Verifies <see cref="RevokeGuestAccessCommandValidator"/> rejects empty ids, long reasons, and oversized keys.</summary>
    [Fact]
    public void RevokeGuestAccess_WithInvalidFields_ShouldFail()
    {
        var validator = new RevokeGuestAccessCommandValidator();
        var command = new RevokeGuestAccessCommand("", new string('r', 501))
        {
            IdempotencyKey = OverLimitKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EncryptedReservationId);
        result.ShouldHaveValidationErrorFor(x => x.Reason);
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    /// <summary>Verifies <see cref="SendGuestLinkCommandValidator"/> accepts valid email targets and bounded keys.</summary>
    [Fact]
    public void SendGuestLink_WithValidEmailAndKey_ShouldPass()
    {
        var validator = new SendGuestLinkCommandValidator();
        var command = new SendGuestLinkCommand("enc-resv-1", "guest@example.com")
        {
            IdempotencyKey = MaxLengthKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>Verifies <see cref="SendGuestLinkCommandValidator"/> rejects empty ids, invalid emails, and oversized keys.</summary>
    [Fact]
    public void SendGuestLink_WithInvalidFields_ShouldFail()
    {
        var validator = new SendGuestLinkCommandValidator();
        var command = new SendGuestLinkCommand("", "not-an-email")
        {
            IdempotencyKey = OverLimitKey,
        };

        var result = validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.EncryptedReservationId);
        result.ShouldHaveValidationErrorFor(x => x.RecipientEmail);
        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }
}
