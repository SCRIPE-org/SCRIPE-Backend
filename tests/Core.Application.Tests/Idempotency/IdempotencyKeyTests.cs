using AstraFlow.Assertions;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Xunit;

namespace Core.Application.Tests.Idempotency;

public sealed class IdempotencyKeyTests
{
    [Fact]
    public void Create_RejectsEmptyTenantId()
    {
        var result = IdempotencyKey.Create(Guid.Empty, "Booking.CreateHold", "abc-123");

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsMissingOperationName(string? operationName)
    {
        var result = IdempotencyKey.Create(Guid.NewGuid(), operationName!, "abc-123");

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsMissingKey(string? key)
    {
        var result = IdempotencyKey.Create(Guid.NewGuid(), "Booking.CreateHold", key);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
    }

    [Fact]
    public void Create_RejectsKeyLongerThanMax()
    {
        var tooLong = new string('a', IdempotencyKey.MaxKeyLength + 1);

        var result = IdempotencyKey.Create(Guid.NewGuid(), "Booking.CreateHold", tooLong);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.MaxLength);
    }

    [Fact]
    public void Create_AcceptsKeyOfExactMaxLength()
    {
        var exactMax = new string('a', IdempotencyKey.MaxKeyLength);

        var result = IdempotencyKey.Create(Guid.NewGuid(), "Booking.CreateHold", exactMax);

        result.IsSuccess.Should().BeTrue();
        result.Value.Key.Should().Be(exactMax);
    }

    [Fact]
    public void Create_SucceedsForValidInput()
    {
        var tenantId = Guid.NewGuid();

        var result = IdempotencyKey.Create(tenantId, "Booking.CreateHold", "client-token-1");

        result.IsSuccess.Should().BeTrue();
        result.Value.TenantId.Should().Be(tenantId);
        result.Value.OperationName.Should().Be("Booking.CreateHold");
        result.Value.Key.Should().Be("client-token-1");
    }

    [Fact]
    public void ToStorageKey_DiffersAcrossTenantOperationAndKey()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var baseline = IdempotencyKey.Create(tenantA, "Booking.CreateHold", "token-1").Value;
        var differentTenant = IdempotencyKey.Create(tenantB, "Booking.CreateHold", "token-1").Value;
        var differentOperation = IdempotencyKey
            .Create(tenantA, "Booking.ConfirmReservation", "token-1")
            .Value;
        var differentKey = IdempotencyKey.Create(tenantA, "Booking.CreateHold", "token-2").Value;
        var identical = IdempotencyKey.Create(tenantA, "Booking.CreateHold", "token-1").Value;

        baseline.ToStorageKey().Should().Be(identical.ToStorageKey());
        baseline.ToStorageKey().Should().NotBe(differentTenant.ToStorageKey());
        baseline.ToStorageKey().Should().NotBe(differentOperation.ToStorageKey());
        baseline.ToStorageKey().Should().NotBe(differentKey.ToStorageKey());
    }

    [Fact]
    public void Fingerprint_ComputeFromFields_ProducesDeterministicLowercaseHex()
    {
        var h1 = IdempotencyFingerprint.ComputeFromFields(
            "CreateAccount",
            "contact-1",
            100.50m,
            true
        );
        var h2 = IdempotencyFingerprint.ComputeFromFields(
            "CreateAccount",
            "  contact-1  ",
            100.5000m,
            true
        );
        var h3 = IdempotencyFingerprint.ComputeFromFields(
            "CreateAccount",
            "contact-2",
            100.50m,
            true
        );

        h1.Should().HaveLength(64);
        IdempotencyFingerprint.HashesMatch(h1, h2).Should().BeTrue();
        IdempotencyFingerprint.HashesMatch(h1, h3).Should().BeFalse();
    }
}
