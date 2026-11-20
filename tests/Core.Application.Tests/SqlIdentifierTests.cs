using AstraFlow.Assertions;
using Core.Infrastructure.Database;

namespace Core.Application.Tests;

/// <summary>
/// Verifies the allow-list guard applied to schema names interpolated into DDL.
/// </summary>
public sealed class SqlIdentifierTests
{
    [Theory]
    [InlineData("identity")]
    [InlineData("VENUE")]
    [InlineData("_crm_2")]
    [InlineData("public")]
    public void AcceptsPlainIdentifiers(string value) =>
        SqlIdentifier.Require(value).Should().Be(value);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    [InlineData("1abc")]
    [InlineData("a-b")]
    [InlineData("a b")]
    [InlineData("x\"; DROP SCHEMA identity; --")]
    [InlineData("x'] ; DROP TABLE t; --")]
    [InlineData("a.b")]
    public void RejectsInjectionAndMalformedValues(string? value)
    {
        var act = () => SqlIdentifier.Require(value);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RejectsOverlongIdentifiers() =>
        FluentActions
            .Invoking(() => SqlIdentifier.Require(new string('a', 64)))
            .Should()
            .Throw<ArgumentException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void OptionalPassesThroughEmpty(string? value) =>
        SqlIdentifier.RequireOptional(value).Should().BeNull();

    [Fact]
    public void OptionalStillRejectsUnsafeValues() =>
        FluentActions
            .Invoking(() => SqlIdentifier.RequireOptional("a;b"))
            .Should()
            .Throw<ArgumentException>();
}
