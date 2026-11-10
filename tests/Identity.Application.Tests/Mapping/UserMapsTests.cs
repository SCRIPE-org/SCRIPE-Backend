using AwesomeAssertions;
using Identity.Application.DTOs.User;
using Identity.Application.Users.Maps;
using Xunit;

namespace Identity.Application.Tests.Mapping;

public class UserMapsTests
{
    [Fact]
    public void ToDto_FromFlatUserModel_MapsAllScalarPropertiesWithZeroReflection()
    {
        // Arrange
        var user = new User
        {
            Username = "alex.morgan",
            FirstName = "Alex",
            LastName = "Morgan",
            MiddleName = "Patricia",
            Email = "alex.morgan@scripe.com",
            IsEmailVerified = true,
            PhoneNumber = "+15551234567",
            IsPhoneVerified = true,
            Country = "USA",
            Government = "California",
            City = "San Diego",
            Providers = 1,
            FailedLoginAttempts = 0,
            IsTwoFactorEnabled = true,
            IsProcessingRestricted = false,
        };

        // Act - Invoke compile-time generated mapping method
        var dto = user.ToDto();

        // Assert - Verify exact scalar value copy
        dto.Should().NotBeNull();
        dto.Username.Should().Be("alex.morgan");
        dto.FirstName.Should().Be("Alex");
        dto.LastName.Should().Be("Morgan");
        dto.MiddleName.Should().Be("Patricia");
        dto.Email.Should().Be("alex.morgan@scripe.com");
        dto.IsEmailVerified.Should().BeTrue();
        dto.PhoneNumber.Should().Be("+15551234567");
        dto.IsPhoneVerified.Should().BeTrue();
        dto.Country.Should().Be("USA");
        dto.Government.Should().Be("California");
        dto.City.Should().Be("San Diego");
        dto.Providers.Should().Be(1);
        dto.FailedLoginAttempts.Should().Be(0);
        dto.IsTwoFactorEnabled.Should().BeTrue();
        dto.IsProcessingRestricted.Should().BeFalse();
    }

    [Fact]
    public void ToDto_FromFlatUserModel_WhenNull_ThrowsArgumentNullException()
    {
        // Arrange
        User? nullUser = null;

        // Act & Assert
        var act = () => nullUser!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToDto_FromDomainEntity_MapsAllSafeScalarPropertiesWithoutSensitiveLeakage()
    {
        // Arrange
        var entity = new Identity.Domain.Entities.User
        {
            Username = "coach.carter",
            FirstName = "Ken",
            LastName = "Carter",
            Email = "coach.carter@scripe.com",
            IsEmailVerified = true,
            PhoneNumber = "+15559876543",
            IsPhoneVerified = true,
            Country = "USA",
            Government = "California",
            City = "Richmond",
            PasswordHash = "$2a$12$e80M...SUPER_SECRET_HASH...",
            TwoFactorSecret = "BASE32SECRETKEY",
            BackupCodesJson = "[\"code1\",\"code2\"]",
            LastTwoFactorCodeUsed = "123456",
        };

        // Act - Invoke query mapping helper
        var dto = entity.ToDto();

        // Assert
        dto.Should().NotBeNull();
        dto.Username.Should().Be("coach.carter");
        dto.FirstName.Should().Be("Ken");
        dto.LastName.Should().Be("Carter");
        dto.Email.Should().Be("coach.carter@scripe.com");
        dto.IsEmailVerified.Should().BeTrue();

        // CRITICAL: Verify sensitive properties do not exist on UserDto
        typeof(UserDto)
            .GetProperty("PasswordHash")
            .Should()
            .BeNull("PasswordHash must not exist on UserDto");
        typeof(UserDto)
            .GetProperty("TwoFactorSecret")
            .Should()
            .BeNull("TwoFactorSecret must not exist on UserDto");
        typeof(UserDto)
            .GetProperty("BackupCodesJson")
            .Should()
            .BeNull("BackupCodesJson must not exist on UserDto");
        typeof(UserDto)
            .GetProperty("LastTwoFactorCodeUsed")
            .Should()
            .BeNull("LastTwoFactorCodeUsed must not exist on UserDto");
    }

    [Fact]
    public void UserDto_And_UserSecurityDto_SensitiveFields_AreDecoratedWithAstraSensitiveAttribute()
    {
        // Assert - UserDto PII fields
        typeof(UserDto)
            .GetProperty("Email")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("Email is PII and decorated with [AstraSensitive]");

        typeof(UserDto)
            .GetProperty("PhoneNumber")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("PhoneNumber is PII and decorated with [AstraSensitive]");

        // Assert - UserSecurityDto credentials
        typeof(UserSecurityDto)
            .GetProperty("PasswordHash")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("PasswordHash is sensitive and decorated with [AstraSensitive]");

        typeof(UserSecurityDto)
            .GetProperty("TwoFactorSecret")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("TwoFactorSecret is sensitive and decorated with [AstraSensitive]");
    }
}
