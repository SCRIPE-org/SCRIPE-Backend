using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace Identity.Application.Tests.Account;

/// <summary>
/// Shared substitute dependency fixture for Account Console unit test suites.
/// </summary>
public sealed class SovereignAccountTestContext
{
    /// <summary>Gets the substituted sovereign account repository.</summary>
    public ISovereignAccountRepository SovereignRepo { get; } =
        Substitute.For<ISovereignAccountRepository>();

    /// <summary>Gets the substituted admin repository.</summary>
    public IAdminRepository AdminRepo { get; } = Substitute.For<IAdminRepository>();

    /// <summary>Gets the substituted refresh token repository.</summary>
    public IRefreshTokenRepository RefreshTokenRepo { get; } =
        Substitute.For<IRefreshTokenRepository>();

    /// <summary>Gets the substituted identity unit of work.</summary>
    public IIdentityUnitOfWork UnitOfWork { get; } = Substitute.For<IIdentityUnitOfWork>();

    /// <summary>Gets the substituted audit service.</summary>
    public IAuditService AuditService { get; } = Substitute.For<IAuditService>();

    /// <summary>Gets the substituted ID encryption service.</summary>
    public IIdEncryptionService IdEncryption { get; } = Substitute.For<IIdEncryptionService>();

    /// <summary>Gets the substituted current user context.</summary>
    public ICurrentUser CurrentUser { get; } = Substitute.For<ICurrentUser>();

    /// <summary>Gets the substituted AstraFlow mediator sender.</summary>
    public ISender Sender { get; } = Substitute.For<ISender>();

    /// <summary>Gets the substituted localizer.</summary>
    public ILocalizer Localizer { get; } = Substitute.For<ILocalizer>();

    /// <summary>Gets the substituted notification service.</summary>
    public INotificationService NotificationService { get; } =
        Substitute.For<INotificationService>();

    /// <summary>Gets the substituted mapper.</summary>
    public IMapper Mapper { get; } = Substitute.For<IMapper>();

    /// <summary>Gets an in-memory cache instance isolated to the test instance.</summary>
    public IMemoryCache Cache { get; } = new MemoryCache(new MemoryCacheOptions());

    /// <summary>
    /// Initializes deterministic encryption and <see cref="AdminResponse"/> mapping defaults.
    /// </summary>
    public SovereignAccountTestContext()
    {
        IdEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>():N}");
        IdEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var input = ci.ArgAt<string>(0);
                if (
                    input.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(input[4..], "N", out var g)
                )
                {
                    return (Guid?)g;
                }

                return Guid.TryParse(input, out var raw) ? (Guid?)raw : null;
            });

        Mapper
            .Map<AdminResponse>(Arg.Any<Admin>())
            .Returns(ci =>
            {
                var a = ci.Arg<Admin>();
                return new AdminResponse(
                    $"enc_{a.Id:N}",
                    a.Username,
                    a.FirstName,
                    a.LastName,
                    a.PhoneNumber,
                    a.Email,
                    a.ProfileImageUrl,
                    a.IsActive,
                    a.LastLoginAt,
                    a.CreatedAt,
                    a.ModifiedAt,
                    a.Notes,
                    [],
                    [],
                    a.TenantId.HasValue ? $"enc_{a.TenantId.Value:N}" : null,
                    a.Tenant?.Name,
                    a.IsSuperAdmin,
                    a.IsProtected,
                    a.IsAccountActivated,
                    a.MustChangePassword
                );
            });
    }
}
