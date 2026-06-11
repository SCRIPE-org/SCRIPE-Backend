
using FluentAssertions;

namespace API.IntegrationTests.Controllers;

/// <summary>
/// Scaffolded integration tests for admin authentication endpoints.
/// Tests the full HTTP pipeline: routing → middleware → controller → handler → DB.
///
/// To activate:
/// 1. Add API.csproj ProjectReference in API.IntegrationTests.csproj
/// 2. Add "public partial class Program { }" to the API project
/// 3. Uncomment the WebApplicationFactory usage
/// </summary>
public class AdminAuthControllerTests // : IClassFixture<TestWebApplicationFactory>
{
    [Fact]
    public void AuthControllerTestsAreScaffolded()
    {
        // This test validates the project compiles.
        // See commented-out tests below for what will be tested
        // once the API project is wired for integration testing.
        true.Should().BeTrue();
    }

    // ──────────────────────────────────────────────
    // Login endpoint (activate when ready)
    // ──────────────────────────────────────────────

    // [Fact]
    // public async Task Login_InvalidCredentials_ReturnsBadRequestOrUnauthorized()
    // {
    //     var response = await _client.PostAsJsonAsync("/api/v1/auth/admin/login", new
    //     {
    //         Username = "nonexistent_user",
    //         Password = "WrongPassword@123"
    //     });
    //     response.StatusCode.Should().BeOneOf(
    //         HttpStatusCode.BadRequest,
    //         HttpStatusCode.Unauthorized);
    // }

    // [Fact]
    // public async Task Login_EmptyBody_ReturnsBadRequest()
    // {
    //     var response = await _client.PostAsJsonAsync("/api/v1/auth/admin/login", new { });
    //     response.StatusCode.Should().BeOneOf(
    //         HttpStatusCode.BadRequest,
    //         HttpStatusCode.UnprocessableEntity);
    // }

    // [Fact]
    // public async Task Logout_WithoutAuth_ReturnsUnauthorized()
    // {
    //     var response = await _client.PostAsync("/api/v1/auth/admin/logout", null);
    //     response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    // }
}
