using Bogus;
using Identity.Domain.Entities;

namespace TestCommon.Fakers;

/// <summary>
/// Bogus-based faker for generating random Admin entities.
/// Usage: new AdminFaker().Generate() or new AdminFaker().Generate(10)
/// </summary>
public sealed class AdminFaker : Faker<global::Identity.Domain.Entities.User>
{
    public AdminFaker()
    {
        RuleFor(a => a.Id, f => f.Random.Guid());
        RuleFor(a => a.Username, f => f.Internet.UserName());
        RuleFor(a => a.Email, f => f.Internet.Email());
        RuleFor(a => a.FirstName, f => f.Name.FirstName());
        RuleFor(a => a.LastName, f => f.Name.LastName());
        RuleFor(a => a.PasswordHash, _ => "hashed_password_bogus");
        RuleFor(a => a.PhoneNumber, f => f.Phone.PhoneNumber("+2##########"));
        RuleFor(a => a.TenantId, f => f.Random.Guid());
        RuleFor(a => a.IsSuperAdmin, _ => false);
        RuleFor(a => a.IsProtected, _ => false);
        RuleFor(a => a.IsActive, _ => true);
        RuleFor(a => a.IsDeleted, _ => false);
        RuleFor(a => a.IsTwoFactorEnabled, _ => false);
        RuleFor(a => a.FailedLoginAttempts, _ => 0);
        RuleFor(a => a.CreatedAt, f => f.Date.Past(1));
        RuleFor(a => a.LastLoginAt, f => f.Date.Recent(7));
    }

    /// <summary>
    /// Creates a faker that generates super admin entities.
    /// </summary>
    public static AdminFaker SuperAdmin()
    {
        var faker = new AdminFaker();
        faker.RuleFor(a => a.IsSuperAdmin, _ => true);
        faker.RuleFor(a => a.TenantId, _ => (Guid?)null);
        return faker;
    }

    /// <summary>
    /// Creates a faker that generates blocked admin entities.
    /// </summary>
    public static AdminFaker Blocked()
    {
        var faker = new AdminFaker();
        faker.RuleFor(a => a.IsActive, _ => false);
        return faker;
    }
}
