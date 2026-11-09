using FluentValidation.TestHelper;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Application.Validators;
using Xunit;

namespace Venue.Application.Tests.Validators;

public sealed class CancelGuestReservationCommandValidatorTests
{
    private readonly CancelGuestReservationCommandValidator _validator = new();

    private static GuestSessionData CreateSession() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow.AddHours(1));

    [Fact]
    public void Validate_WithValidKeyAndReason_ShouldPass()
    {
        var command = new CancelGuestReservationCommand(
            CreateSession(),
            "Valid reason",
            "valid-key-123"
        );

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithNullOrWhitespaceKey_ShouldHaveValidationError(string? invalidKey)
    {
        var command = new CancelGuestReservationCommand(
            CreateSession(),
            "Valid reason",
            invalidKey
        );

        var result = _validator.TestValidate(command);

        result
            .ShouldHaveValidationErrorFor(x => x.IdempotencyKey)
            .WithErrorMessage("A non-empty Idempotency-Key header is required.");
    }

    [Fact]
    public void Validate_WithKeyExceedingMaxKeyLength_ShouldHaveValidationError()
    {
        var longKey = new string('x', 129);
        var command = new CancelGuestReservationCommand(CreateSession(), "Valid reason", longKey);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.IdempotencyKey);
    }

    [Fact]
    public void Validate_WithReasonExceedingMaxLength_ShouldHaveValidationError()
    {
        var longReason = new string('a', 501);
        var command = new CancelGuestReservationCommand(CreateSession(), longReason, "valid-key");

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }
}
