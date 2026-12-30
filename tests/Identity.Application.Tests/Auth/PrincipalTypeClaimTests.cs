using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using Identity.Infrastructure.Services;
using Microsoft.IdentityModel.Tokens;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Auth;

/// <summary>Account families must remain distinct even when both have the same ID.</summary>
public sealed class PrincipalTypeClaimTests
{
    private readonly string _secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(48));

    private JwtService CreateService() =>
        new(
            Microsoft.Extensions.Options.Options.Create(
                new JwtOptions
                {
                    Secret = _secret,
                    Issuer = "test",
                    Audience = "test",
                    ExpiryMinutes = 10,
                }
            )
        );

    [Fact]
    public void SameId_IssuesDistinctSignedAccountFamilies()
    {
        var service = CreateService();
        var id = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        var user = service.GenerateUserToken(id, "operator", tenant);
        var customer = service.GenerateCustomerAccountToken(id, "customer", tenant);
        var handler = new JwtSecurityTokenHandler();

        service.ValidateToken(user).isValid.Should().BeTrue();
        service.ValidateToken(customer).isValid.Should().BeTrue();
        handler
            .ReadJwtToken(user)
            .Claims.Single(c => c.Type == "principal_type")
            .Value.Should()
            .Be("user");
        handler
            .ReadJwtToken(customer)
            .Claims.Single(c => c.Type == "principal_type")
            .Value.Should()
            .Be("customer_account");
    }

    [Theory]
    [InlineData(null, "false", null)]
    [InlineData(null, "true", null)]
    [InlineData("user", "false", null)]
    [InlineData(RetiredIdentityContract.PrincipalType, "true", null)]
    [InlineData("customer_account", "true", null)]
    [InlineData(RetiredIdentityContract.PrincipalType, "false", null)]
    [InlineData("customer_account", null, null)]
    [InlineData("customer_account", "false", "principal_type")]
    [InlineData("customer_account", "false", "operational_user")]
    [InlineData("customer_account", "false", "imp")]
    public void InvalidSignedAccountClaims_AreRejected(string? family, string? flag, string? extra)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()) };
        if (family != null)
        {
            claims.Add(new Claim("principal_type", family));
        }
        if (flag != null)
        {
            claims.Add(new Claim("operational_user", flag));
        }
        if (extra != null)
        {
            claims.Add(
                new Claim(
                    extra,
                    extra switch
                    {
                        "principal_type" => "user",
                        "operational_user" => "true",
                        _ => Guid.NewGuid().ToString(),
                    }
                )
            );
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secret));
        var jwt = new JwtSecurityToken(
            issuer: "test",
            audience: "test",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        );
        var token = new JwtSecurityTokenHandler().WriteToken(jwt);

        CreateService().ValidateToken(token).isValid.Should().BeFalse();
    }
}
