using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using Xunit;

namespace API.IntegrationTests.Controllers;

public class HealthCheckTests : BaseIntegrationTest
{
    public HealthCheckTests(TestWebApplicationFactory factory) : base(factory) { }

    [Fact]
    public async Task HealthLive_Endpoint_ReturnsOkWithoutDependencyChecks()
    {
        var response = await Client.GetAsync("/health/live");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Health_Endpoint_RequiresAuthorization()
    {
        var response = await Client.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HealthReady_Endpoint_ReturnsOk()
    {
        var response = await Client.GetAsync("/health/ready");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task HealthReady_Endpoint_ExposesAggregateStatusWithoutCheckDetails()
    {
        var response = await Client.GetAsync("/health/ready");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = payload.RootElement;

        root.TryGetProperty("status", out _).Should().BeTrue();
        root.TryGetProperty("duration", out _).Should().BeTrue();
        root.TryGetProperty("checks", out _).Should().BeFalse();
        root.ToString().Should().NotContain("astraflow", StringComparison.OrdinalIgnoreCase);
    }
}
