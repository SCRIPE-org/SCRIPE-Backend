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

    [Theory]
    [InlineData("admin")]
    [InlineData("customer-account")]
    public async Task Logout_WithoutSession_ClearsRefreshCookie(string principal)
    {
        using var response = await Client.PostAsync($"/api/v1/auth/{principal}/logout", null);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var cookies = Microsoft.Net.Http.Headers.SetCookieHeaderValue.ParseList(
            response.Headers.GetValues("Set-Cookie").ToList()
        );
        Assert.Contains(cookies, c =>
            c.Name.ToString() == "scripe_refresh_token"
            && string.IsNullOrEmpty(c.Value.ToString())
            && (c.MaxAge <= TimeSpan.Zero || c.Expires <= DateTimeOffset.UtcNow)
        );
    }
}
