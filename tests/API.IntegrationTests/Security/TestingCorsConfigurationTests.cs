using System.Net.Http.Headers;
using AstraFlow.Assertions;
using Xunit;

namespace API.IntegrationTests.Security;

[Collection("DatabaseCollection")]
public sealed class TestingCorsConfigurationTests
{
    private readonly HttpClient _client;

    public TestingCorsConfigurationTests(TestWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Testing_host_allows_only_the_explicit_https_loopback_spa_origin()
    {
        using var allowed = CreatePreflight("https://localhost:3000");
        var allowedResponse = await _client.SendAsync(allowed);

        allowedResponse
            .Headers.TryGetValues("Access-Control-Allow-Origin", out var origins)
            .Should()
            .BeTrue();
        origins!.Should().ContainSingle().Which.Should().Be("https://localhost:3000");
        allowedResponse
            .Headers.TryGetValues("Access-Control-Allow-Credentials", out var credentials)
            .Should()
            .BeTrue();
        credentials!.Should().ContainSingle().Which.Should().Be("true");

        using var plaintextRejected = CreatePreflight("http://localhost:3000");
        var plaintextRejectedResponse = await _client.SendAsync(plaintextRejected);

        plaintextRejectedResponse
            .Headers.Contains("Access-Control-Allow-Origin")
            .Should()
            .BeFalse();
        plaintextRejectedResponse
            .Headers.Contains("Access-Control-Allow-Credentials")
            .Should()
            .BeFalse();

        using var rejected = CreatePreflight("https://localhost.attacker.example");
        var rejectedResponse = await _client.SendAsync(rejected);

        rejectedResponse.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
        rejectedResponse.Headers.Contains("Access-Control-Allow-Credentials").Should().BeFalse();
    }

    private static HttpRequestMessage CreatePreflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }
}
