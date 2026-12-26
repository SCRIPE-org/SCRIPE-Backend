using Identity.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating Admin test entities.
/// Usage: new UserBuilder().WithEmail("admin@test.com").Blocked().Build()
/// </summary>
public class UserBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _username = "testadmin";
    private string? _email = "admin@test.com";
    private string? _firstName = "Test";
    private string? _lastName = "Admin";
    private string _passwordHash = "hashed_password_123";
    private string? _phoneNumber;
    private Guid? _tenantId = Guid.NewGuid();
    private bool _isSuperAdmin;
    private bool _isProtected;
    private bool _isBlocked;
    private bool _isTwoFactorEnabled;
    private string? _twoFactorSecret;
    private string? _backupCodesJson;
    private int _failedLoginAttempts;
    private DateTime? _lockoutEnd;
    private DateTime? _lastLoginAt;
    private bool _isAccountActivated = true;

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

    public UserBuilder AsSuperAdmin()
    {
        _isSuperAdmin = true;
        _tenantId = null;
        return this;
    }

    public UserBuilder AsProtected()
    {
        _isProtected = true;
        return this;
    }

    public UserBuilder Blocked()
    {
        _isBlocked = true;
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

    public UserBuilder WithNoTenant()
    {
        _tenantId = null;
        return this;
    }

    public UserBuilder NotAccountActivated()
    {
        _isAccountActivated = false;
        return this;
    }

    public global::Identity.Domain.Entities.User Build()
    {
        return new global::Identity.Domain.Entities.User
        {
            Id = _id,
            Username = _username,
            Email = _email ?? string.Empty,
            FirstName = _firstName,
            LastName = _lastName,
            PasswordHash = _passwordHash,
            PhoneNumber = _phoneNumber,
            TenantId = _tenantId,
            IsSuperAdmin = _isSuperAdmin,
            IsProtected = _isProtected,
            IsActive = !_isBlocked,
            IsTwoFactorEnabled = _isTwoFactorEnabled,
            TwoFactorSecret = _twoFactorSecret,
            BackupCodesJson = _backupCodesJson,
            FailedLoginAttempts = _failedLoginAttempts,
            LockoutEnd = _lockoutEnd,
            LastLoginAt = _lastLoginAt,
            IsAccountActivated = _isAccountActivated,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
