using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Idempotency;
using Xunit;

namespace Core.Application.Tests.Idempotency;

public sealed class IdempotencyPolicyAttributeTests
{
    [Theory]
    [InlineData("HTTP DELETE safe to retry")]
    [InlineData("Deletes are naturally idempotent")]
    [InlineData("Entity deletion by logical ID")]
    public void NaturallyIdempotentAttribute_Constructor_ValidReason_SetsReasonProperty(
        string reason
    )
    {
        var attribute = new NaturallyIdempotentAttribute(reason);

        attribute.Reason.Should().Be(reason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void NaturallyIdempotentAttribute_Constructor_NullOrWhitespaceReason_ThrowsArgumentException(
        string? reason
    )
    {
        var act = () => new NaturallyIdempotentAttribute(reason!);

        var exception = act.Should().Throw<ArgumentException>().Which;
        exception.ParamName.Should().Be("reason");
        exception
            .Message.Should()
            .Contain("A non-empty architectural justification reason is mandatory.");
    }

    [Fact]
    public void NaturallyIdempotentAttribute_AttributeUsage_HasCorrectMetadataConstraints()
    {
        var usage =
            typeof(NaturallyIdempotentAttribute).GetCustomAttribute<AttributeUsageAttribute>();

        usage.Should().NotBeNull();
        usage!.ValidOn.Should().Be(AttributeTargets.Class | AttributeTargets.Struct);
        usage.Inherited.Should().BeFalse();
        usage.AllowMultiple.Should().BeFalse();
    }

    [Theory]
    [InlineData("Append-only high-frequency telemetry")]
    [InlineData("Fire-and-forget audit tracking")]
    [InlineData("User login session telemetry")]
    public void IdempotencyExemptAttribute_Constructor_ValidReason_SetsReasonProperty(string reason)
    {
        var attribute = new IdempotencyExemptAttribute(reason);

        attribute.Reason.Should().Be(reason);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void IdempotencyExemptAttribute_Constructor_NullOrWhitespaceReason_ThrowsArgumentException(
        string? reason
    )
    {
        var act = () => new IdempotencyExemptAttribute(reason!);

        var exception = act.Should().Throw<ArgumentException>().Which;
        exception.ParamName.Should().Be("reason");
        exception
            .Message.Should()
            .Contain("A non-empty architectural justification reason is mandatory.");
    }

    [Fact]
    public void IdempotencyExemptAttribute_AttributeUsage_HasCorrectMetadataConstraints()
    {
        var usage =
            typeof(IdempotencyExemptAttribute).GetCustomAttribute<AttributeUsageAttribute>();

        usage.Should().NotBeNull();
        usage!.ValidOn.Should().Be(AttributeTargets.Class | AttributeTargets.Struct);
        usage.Inherited.Should().BeFalse();
        usage.AllowMultiple.Should().BeFalse();
    }
}
