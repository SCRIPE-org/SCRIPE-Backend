using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace API.IntegrationTests.RowLevelSecurity;

public sealed partial class RlsEndToEndHttpAcceptanceTests
{
    private const string CustomerAuth = "/api/v1/auth/customer-account/";
    private const string CurrentCustomer = "/api/v1/customer-accounts/current";

    [RlsPostgreSqlFact]
    public async Task CustomerSession_RotatesWithoutGrantingManagement_AndLogoutRevokesSuccessor()
    {
        using var client = _hostFactory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = false,
            }
        );
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = $"customer{suffix}";
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) + "a!9";
        using var scope = _hostFactory.Services.CreateScope();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        await using (var db = _dbFixture.CreateMigratorContext<PostgreSqlIdentityDbContext>())
        {
            var tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Code = $"ca{suffix}",
                Name = $"Customer {suffix}",
                IsActive = true,
            };
            db.Tenants.Add(tenant);
            db.CustomerAccounts.Add(
                new CustomerAccount
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Id,
                    Username = username,
                    Email = $"{username}@example.test",
                    IsActive = true,
                    IsAccountActivated = true,
                    IsEmailVerified = true,
                    PasswordHash = hasher.Hash(password),
                }
            );
            await db.SaveChangesAsync();
        }

        using var anonymous = await client.GetAsync(CurrentCustomer);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var first = await IssueCustomerSessionAsync(
            client,
            "login",
            new
            {
                username,
                password,
                deviceInfo = "test",
            }
        );
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            first.Access
        );
        await AssertCurrentCustomerAsync(client, username);
        using var list = await client.GetAsync("/api/v1/customer-accounts");
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);

        client.DefaultRequestHeaders.Authorization = null;
        var rotated = await IssueCustomerSessionAsync(
            client,
            "refresh",
            new { refreshToken = first.Refresh }
        );
        Assert.False(string.Equals(first.Refresh, rotated.Refresh, StringComparison.Ordinal));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            rotated.Access
        );
        await AssertCurrentCustomerAsync(client, username);
        using var logout = new HttpRequestMessage(HttpMethod.Post, CustomerAuth + "logout")
        {
            Content = JsonContent.Create(new { refreshToken = rotated.Refresh }),
        };
        logout.Headers.Add(
            "X-Request-Timestamp",
            DateTimeOffset
                .UtcNow.ToUnixTimeMilliseconds()
                .ToString(System.Globalization.CultureInfo.InvariantCulture)
        );
        logout.Headers.Add("X-Request-Nonce", Guid.NewGuid().ToString());
        using var signedOut = await client.SendAsync(logout);
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        using var revoked = await client.PostAsJsonAsync(
            CustomerAuth + "refresh",
            new { refreshToken = rotated.Refresh }
        );
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    private static async Task AssertCurrentCustomerAsync(HttpClient client, string username)
    {
        using var response = await client.GetAsync(CurrentCustomer);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(username, profile.GetProperty("username").GetString());
    }

    private static async Task<(string Access, string Refresh)> IssueCustomerSessionAsync(
        HttpClient client,
        string action,
        object request
    )
    {
        using var response = await client.PostAsJsonAsync(CustomerAuth + action, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.TryGetProperty("refreshToken", out _));
        var access = body.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(access));
        var cookies = SetCookieHeaderValue.ParseList(
            response.Headers.GetValues("Set-Cookie").ToList()
        );
        var cookie = cookies.Single(c => c.Name.ToString() == "scripe_refresh_token");
        Assert.True(cookie.HttpOnly && cookie.Secure);
        var refresh = Uri.UnescapeDataString(cookie.Value.ToString());
        Assert.False(string.IsNullOrWhiteSpace(refresh));
        return (access, refresh);
    }
}
