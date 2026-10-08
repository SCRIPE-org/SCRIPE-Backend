using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Resilience;

/// <summary>
/// Configuration options for resilience policies (retry, circuit breaker, timeout).
/// Applied automatically to named HttpClients via <see cref="ResilienceExtensions"/>.
/// </summary>
public class ResilienceOptions
{
    public const string SectionName = "Resilience";

    /// <summary>
    /// Retry policy configuration
    /// </summary>
    public RetryOptions Retry { get; set; } = new();

    /// <summary>
    /// Circuit breaker configuration
    /// </summary>
    public CircuitBreakerOptions CircuitBreaker { get; set; } = new();

    /// <summary>
    /// Timeout configuration
    /// </summary>
    public TimeoutOptions Timeout { get; set; } = new();
}

/// <summary>
/// Represents the RetryOptions type.
/// </summary>
public class RetryOptions
{
    /// <summary>
    /// Maximum number of retries before giving up
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Backoff type: "Exponential" or "Linear"
    /// </summary>
    public string BackoffType { get; set; } = "Exponential";

    /// <summary>
    /// Base delay between retries in milliseconds
    /// </summary>
    public int BaseDelayMs { get; set; } = 500;

    /// <summary>
    /// Maximum delay cap in milliseconds
    /// </summary>
    public int MaxDelayMs { get; set; } = 30_000;

    /// <summary>
    /// Add random jitter to prevent thundering herd
    /// </summary>
    public bool UseJitter { get; set; } = true;
}

/// <summary>
/// Represents the CircuitBreakerOptions type.
/// </summary>
public class CircuitBreakerOptions
{
    /// <summary>
    /// Number of consecutive failures before opening the circuit
    /// </summary>
    public int FailureThreshold { get; set; } = 5;

    /// <summary>
    /// Duration in seconds the circuit stays open before allowing a test request
    /// </summary>
    public int BreakDurationSec { get; set; } = 30;

    /// <summary>
    /// Sampling duration for failure rate calculation in seconds
    /// </summary>
    public int SamplingDurationSec { get; set; } = 60;

    /// <summary>
    /// Minimum requests in sampling window before circuit breaker activates
    /// </summary>
    public int MinimumThroughput { get; set; } = 10;
}

/// <summary>
/// Represents the TimeoutOptions type.
/// </summary>
public class TimeoutOptions
{
    /// <summary>
    /// Request timeout in seconds
    /// </summary>
    public int TimeoutSec { get; set; } = 30;
}

/// <summary>
/// Extension methods for adding resilience policies to HttpClient and services
/// </summary>
public static class ResilienceExtensions
{
    /// <summary>
    /// Add resilience policies to a named HttpClient.
    /// <para>
    /// Applies retry (exponential/linear backoff with jitter), circuit breaker,
    /// and timeout policies from configuration.
    /// </para>
    /// <example>
    /// <code>
    /// services.AddResilientHttpClient("InventoryService", configuration);
    /// // Then inject: IHttpClientFactory.CreateClient("InventoryService")
    /// </code>
    /// </example>
    /// </summary>
    public static IHttpClientBuilder AddResilientHttpClient(
        this IServiceCollection services,
        string clientName,
        IConfiguration configuration,
        Action<HttpClient>? configureClient = null
    )
    {
        var options = new ResilienceOptions();
        configuration.GetSection(ResilienceOptions.SectionName).Bind(options);

        var builder = services.AddHttpClient(
            clientName,
            client =>
            {
                client.Timeout = System.Threading.Timeout.InfiniteTimeSpan; // Let Polly handle timeout
                configureClient?.Invoke(client);
            }
        );

        // Add retry policy
        builder
            .ConfigureHttpClient(_ => { }) // Placeholder for future middleware
            .AddStandardResilienceHandler(resilienceBuilder =>
            {
                // Configure retry
                resilienceBuilder.Retry.MaxRetryAttempts = options.Retry.MaxRetries;
                resilienceBuilder.Retry.Delay = TimeSpan.FromMilliseconds(
                    options.Retry.BaseDelayMs
                );
                resilienceBuilder.Retry.UseJitter = options.Retry.UseJitter;

                // Configure circuit breaker
                resilienceBuilder.CircuitBreaker.FailureRatio = 0.5; // 50%
                resilienceBuilder.CircuitBreaker.MinimumThroughput = options
                    .CircuitBreaker
                    .MinimumThroughput;
                resilienceBuilder.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(
                    options.CircuitBreaker.SamplingDurationSec
                );
                resilienceBuilder.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(
                    options.CircuitBreaker.BreakDurationSec
                );

                // Configure timeout
                resilienceBuilder.AttemptTimeout.Timeout = TimeSpan.FromSeconds(
                    options.Timeout.TimeoutSec
                );
                resilienceBuilder.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(
                    options.Timeout.TimeoutSec * (options.Retry.MaxRetries + 1)
                );
            });

        return builder;
    }
}
