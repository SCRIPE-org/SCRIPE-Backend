using Bogus;
using Identity.Domain.Entities;

namespace TestCommon.Fakers;

/// <summary>
/// Bogus-based faker for generating random User entities.
/// </summary>
public sealed class CustomerAccountFaker : Faker<CustomerAccount>
{
    public CustomerAccountFaker()
    {
        RuleFor(u => u.Id, f => f.Random.Guid());
        RuleFor(u => u.Username, f => f.Internet.UserName());
        RuleFor(u => u.Email, f => f.Internet.Email());
        RuleFor(u => u.FirstName, f => f.Name.FirstName());
        RuleFor(u => u.LastName, f => f.Name.LastName());
        RuleFor(u => u.PasswordHash, _ => "hashed_password_bogus");
        RuleFor(u => u.PhoneNumber, f => f.Phone.PhoneNumber("+2##########"));
        RuleFor(u => u.TenantId, f => f.Random.Guid());
        RuleFor(u => u.IsActive, _ => true);
        RuleFor(u => u.IsDeleted, _ => false);
        RuleFor(u => u.IsEmailVerified, _ => true);
        RuleFor(u => u.IsTwoFactorEnabled, _ => false);
        RuleFor(u => u.FailedLoginAttempts, _ => 0);
        RuleFor(u => u.CreatedAt, f => f.Date.Past(1));
        RuleFor(u => u.LastLoginAt, f => f.Date.Recent(7));
    }
}

/// <summary>
/// Bogus-based faker for generating random Tenant entities.
/// </summary>
public sealed class TenantFaker : Faker<Tenant>
{
    public TenantFaker()
    {
        RuleFor(t => t.Id, f => f.Random.Guid());
        RuleFor(t => t.Name, f => f.Company.CompanyName());
        RuleFor(t => t.Code, f => f.Random.AlphaNumeric(6).ToUpperInvariant());
        RuleFor(t => t.Description, f => f.Company.CatchPhrase());
        RuleFor(t => t.Address, f => f.Address.FullAddress());
        RuleFor(t => t.HierarchyLevel, _ => 0);
        RuleFor(t => t.HierarchyPath, _ => "/");
        RuleFor(t => t.IsActive, _ => true);
        RuleFor(t => t.IsDeleted, _ => false);
        RuleFor(t => t.CreatedAt, f => f.Date.Past(1));
    }
}
