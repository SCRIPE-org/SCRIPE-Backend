using System.Net;
using System.Net.Http.Json;
using AstraFlow.Assertions;
using Xunit;

namespace API.IntegrationTests.Controllers;

public class AdminAuthControllerTests : BaseIntegrationTest
{
    public AdminAuthControllerTests(TestWebApplicationFactory factory)
        : base(factory) { }

    [Fact]
    public async Task Login_InvalidCredentials_ReturnsBadRequestOrUnauthorized()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/v1/auth/admin/login",
            new { Username = "nonexistent_user", Password = "WrongPassword@123" }
        );
        response
            .StatusCode.Should()
            .BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_EmptyBody_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/v1/auth/admin/login", new { });
        response
            .StatusCode.Should()
            .BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Logout_WithoutAuth_ReturnsUnauthorized()
    {
        var response = await Client.PostAsync("/api/v1/auth/admin/logout", null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
