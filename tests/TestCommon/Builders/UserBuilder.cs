using Identity.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating User test entities.
/// Usage: new UserBuilder().WithEmail("user@test.com").InTenant(tenantId).Build()
/// </summary>
public class UserBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _username = "testuser";
    private string? _email = "user@test.com";
    private string? _firstName = "Test";
    private string? _lastName = "User";
    private string _passwordHash = "hashed_password_123";
    private string? _phoneNumber;
    private Guid? _tenantId = Guid.NewGuid();
    private bool _isEmailVerified;
    private bool _isTwoFactorEnabled;
    private string? _twoFactorSecret;
    private string? _backupCodesJson;
    private int _failedLoginAttempts;
    private DateTime? _lockoutEnd;
    private DateTime? _lastLoginAt;

    public UserBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public UserBuilder WithUsername(string username)
    {
        _username = username;
        return this;
    }

    public UserBuilder WithEmail(string? email)
    {
        _email = email;
        return this;
    }

    public UserBuilder WithName(string first, string last)
    {
        _firstName = first;
        _lastName = last;
        return this;
    }

    public UserBuilder WithPasswordHash(string hash)
    {
        _passwordHash = hash;
        return this;
    }

    public UserBuilder WithPhoneNumber(string phone)
    {
        _phoneNumber = phone;
        return this;
    }

    public UserBuilder InTenant(Guid tenantId)
    {
        _tenantId = tenantId;
        return this;
    }

    public UserBuilder EmailVerified()
    {
        _isEmailVerified = true;
        return this;
    }

    public UserBuilder LockedOut(DateTime until)
    {
        _lockoutEnd = until;
        return this;
    }

    public UserBuilder WithFailedAttempts(int count)
    {
        _failedLoginAttempts = count;
        return this;
    }

    public UserBuilder With2FA(string secret = "JBSWY3DPEHPK3PXP")
    {
        _isTwoFactorEnabled = true;
        _twoFactorSecret = secret;
        return this;
    }

    public UserBuilder WithBackupCodes(string json)
    {
        _backupCodesJson = json;
        return this;
    }

    public UserBuilder WithLastLogin(DateTime at)
    {
        _lastLoginAt = at;
        return this;
    }

    public User Build()
    {
        return new User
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
