using Core.Infrastructure;
using Xunit;

namespace Core.Application.Tests.Caching;

/// <summary>
/// Regression tests verifying <see cref="DependencyInjection.ValidateRedisConnectionString"/>
/// fails fast with actionable guidance when Redis mode receives missing, unexpanded template,
/// or endpoint-less connection strings.
/// </summary>
public sealed class RedisConfigurationValidationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRedisConnectionString_RejectsMissingValue(string? value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            DependencyInjection.ValidateRedisConnectionString(value)
        );
        Assert.Contains("Cache:RedisConnectionString", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "${{Redis.REDISHOST}}:${{Redis.REDISPORT}},user=${{Redis.REDISUSER}},password=secret"
    )]
    [InlineData("${REDIS_URL}")]
    public void ValidateRedisConnectionString_RejectsUnexpandedTemplatePlaceholders(string value)
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            DependencyInjection.ValidateRedisConnectionString(value)
        );
        Assert.Contains("template placeholders", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ASPNETCORE_ENVIRONMENT=Development", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ValidateRedisConnectionString_RejectsEndpointLessConfig()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            DependencyInjection.ValidateRedisConnectionString("password=secret,ssl=true")
        );
        Assert.Contains("no valid Redis endpoints", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("localhost:6379")]
    [InlineData("redis.internal:6379,password=secret,ssl=true")]
    public void ValidateRedisConnectionString_AcceptsValidEndpoints(string value)
    {
        var exception = Record.Exception(() =>
            DependencyInjection.ValidateRedisConnectionString(value)
        );
        Assert.Null(exception);
    }
}
