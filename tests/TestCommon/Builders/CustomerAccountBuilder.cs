using Identity.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating User test entities.
/// Usage: new CustomerAccountBuilder().WithEmail("user@test.com").InTenant(tenantId).Build()
/// </summary>
public class CustomerAccountBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _username = "testuser";
    private string? _email = "user@test.com";
    private string? _firstName = "Test";
    private string? _lastName = "User";
    private string _passwordHash = "hashed_password_123";
    private string? _phoneNumber;
    private Guid _tenantId = Guid.NewGuid();
    private bool _isEmailVerified;
    private bool _isTwoFactorEnabled;
    private string? _twoFactorSecret;
    private string? _backupCodesJson;
    private int _failedLoginAttempts;
    private DateTime? _lockoutEnd;
    private DateTime? _lastLoginAt;

    public CustomerAccountBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public CustomerAccountBuilder WithUsername(string username)
    {
        _username = username;
        return this;
    }

    public CustomerAccountBuilder WithEmail(string? email)
    {
        _email = email;
        return this;
    }

    public CustomerAccountBuilder WithName(string first, string last)
    {
        _firstName = first;
        _lastName = last;
        return this;
    }

    public CustomerAccountBuilder WithPasswordHash(string hash)
    {
        _passwordHash = hash;
        return this;
    }

    public CustomerAccountBuilder WithPhoneNumber(string phone)
    {
        _phoneNumber = phone;
        return this;
    }

    public CustomerAccountBuilder InTenant(Guid tenantId)
    {
        _tenantId = tenantId;
        return this;
    }

    public CustomerAccountBuilder EmailVerified()
    {
        _isEmailVerified = true;
        return this;
    }

    public CustomerAccountBuilder LockedOut(DateTime until)
    {
        _lockoutEnd = until;
        return this;
    }

    public CustomerAccountBuilder WithFailedAttempts(int count)
    {
        _failedLoginAttempts = count;
        return this;
    }

    public CustomerAccountBuilder With2FA(string secret = "JBSWY3DPEHPK3PXP")
    {
        _isTwoFactorEnabled = true;
        _twoFactorSecret = secret;
        return this;
    }

    public CustomerAccountBuilder WithBackupCodes(string json)
    {
        _backupCodesJson = json;
        return this;
    }

    public CustomerAccountBuilder WithLastLogin(DateTime at)
    {
        _lastLoginAt = at;
        return this;
    }

    public CustomerAccount Build()
    {
        return new CustomerAccount
        {
            Id = _id,
            Username = _username,
            Email = _email,
            FirstName = _firstName,
            LastName = _lastName,
            PasswordHash = _passwordHash,
            PhoneNumber = _phoneNumber,
            TenantId = _tenantId,
            IsEmailVerified = _isEmailVerified,
            IsTwoFactorEnabled = _isTwoFactorEnabled,
            TwoFactorSecret = _twoFactorSecret,
            BackupCodesJson = _backupCodesJson,
            FailedLoginAttempts = _failedLoginAttempts,
            LockoutEnd = _lockoutEnd,
            LastLoginAt = _lastLoginAt,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
