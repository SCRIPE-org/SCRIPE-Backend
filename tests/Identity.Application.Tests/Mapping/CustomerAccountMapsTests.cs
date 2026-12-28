using AstraFlow.Assertions;
using Identity.Application.CustomerAccounts.Maps;
using Identity.Application.DTOs.CustomerAccount;
using Xunit;

namespace Identity.Application.Tests.Mapping;

public class CustomerAccountMapsTests
{
    [Fact]
    public void ToDto_FromFlatCustomerAccountModel_MapsAllScalarPropertiesWithZeroReflection()
    {
        // Arrange
        var customerAccount = new CustomerAccount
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
        var dto = customerAccount.ToDto();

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
    public void ToDto_FromFlatCustomerAccountModel_WhenNull_ThrowsArgumentNullException()
    {
        // Arrange
        CustomerAccount? nullCustomerAccount = null;

        // Act & Assert
        var act = () => nullCustomerAccount!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToDto_FromDomainEntity_MapsAllSafeScalarPropertiesWithoutSensitiveLeakage()
    {
        // Arrange
        var entity = new Identity.Domain.Entities.CustomerAccount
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

        // CRITICAL: Verify sensitive properties do not exist on CustomerAccountDto
        typeof(CustomerAccountDto).GetProperty("PasswordHash").Should().BeNull();
        typeof(CustomerAccountDto).GetProperty("TwoFactorSecret").Should().BeNull();
        typeof(CustomerAccountDto).GetProperty("BackupCodesJson").Should().BeNull();
        typeof(CustomerAccountDto).GetProperty("LastTwoFactorCodeUsed").Should().BeNull();
    }

    [Fact]
    public void CustomerAccountDto_And_CustomerAccountSecurityDto_SensitiveFields_AreDecoratedWithAstraSensitiveAttribute()
    {
        // Assert - CustomerAccountDto PII fields
        typeof(CustomerAccountDto)
            .GetProperty("Email")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("Email is PII and decorated with [AstraSensitive]");

        typeof(CustomerAccountDto)
            .GetProperty("PhoneNumber")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("PhoneNumber is PII and decorated with [AstraSensitive]");

        // Assert - CustomerAccountSecurityDto credentials
        typeof(CustomerAccountSecurityDto)
            .GetProperty("PasswordHash")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("PasswordHash is sensitive and decorated with [AstraSensitive]");

        typeof(CustomerAccountSecurityDto)
            .GetProperty("TwoFactorSecret")!
            .GetCustomAttributes(typeof(AstraFlow.Security.AstraSensitiveAttribute), inherit: true)
            .Should()
            .NotBeEmpty("TwoFactorSecret is sensitive and decorated with [AstraSensitive]");
    }
}
