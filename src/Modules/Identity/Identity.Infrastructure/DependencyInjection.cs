using System.Text;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.Services;
using Identity.Application;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Identity.Infrastructure;

/// <summary>
/// Identity module dependency injection registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Identity module services
    /// </summary>
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Add Core infrastructure
        services.AddCoreInfrastructure(configuration);

        // Register Identity Application services (resolvers, AutoMapper profiles)
        services.AddIdentityApplication();

        // Register DbContext using flexible database configuration
        // Just change appsettings.json - no code changes needed!
        services.AddDatabase<IdentityDbContext>(configuration);

        // Register UnitOfWork for Identity context
        services.AddScoped<IUnitOfWork>(sp => new UnitOfWork(
            sp.GetRequiredService<IdentityDbContext>()
        ));

        // Register repositories
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IOtpCodeRepository, OtpCodeRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();

        // Register IAuditDbContext for audit logging
        services.AddScoped<IAuditDbContext>(sp => sp.GetRequiredService<IdentityDbContext>());

        // Register core services
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<Identity.Application.Options.SecurityOptions>(
            configuration.GetSection(Identity.Application.Options.SecurityOptions.SectionName)
        );
        services.AddSingleton<IJwtService, JwtService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        // Register new verification settings
        services.Configure<VerificationSettings>(
            configuration.GetSection(VerificationSettings.SectionName)
        );
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));
        services.Configure<SmsSettings>(configuration.GetSection(SmsSettings.SectionName));
        services.Configure<ExternalAuthSettings>(
            configuration.GetSection(ExternalAuthSettings.SectionName)
        );

        // Register OTP service
        services.AddScoped<IOtpService, OtpService>();

        // Register 2FA/TFA service
        services.AddSingleton<ITfaService, TfaService>();

        // Register Email service (Dev or Prod based on config)
        var emailMode = configuration[$"{EmailSettings.SectionName}:Mode"] ?? "Dev";
        if (emailMode.Equals("Prod", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        }
        else
        {
            services.AddScoped<IEmailSender, DevEmailSender>();
        }

        // Register SMS service (Dev or Prod based on config)
        var smsMode = configuration[$"{SmsSettings.SectionName}:Mode"] ?? "Dev";
        if (smsMode.Equals("Prod", StringComparison.OrdinalIgnoreCase))
        {
            services.AddHttpClient<ISmsSender, TwilioSmsSender>();
        }
        else
        {
            services.AddScoped<ISmsSender, DevSmsSender>();
        }

        // Register External Auth service
        services.AddHttpClient<IExternalAuthService, ExternalAuthService>();

        // Register tenant hierarchy service for permission checking
        services.AddScoped<
            Core.Application.Abstractions.ITenantHierarchyService,
            TenantHierarchyService
        >();

        // Configure JWT Authentication
        var jwtSecret =
            configuration["Jwt:Secret"] ?? "change-this-to-a-secure-secret-key-min-32-chars";
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret));

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"] ?? "TemplateCQRS",
                    ValidAudience = configuration["Jwt:Audience"] ?? "TemplateCQRS",
                    IssuerSigningKey = key,
                    ClockSkew = TimeSpan.Zero,
                };

                // Validate that the user still exists in the database
                // This prevents old JWT tokens from working after user is deleted or DB is reset
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var adminIdClaim = context.Principal?.FindFirst("adminId")?.Value;
                        var userIdClaim = context.Principal?.FindFirst("userId")?.Value;

                        if (string.IsNullOrEmpty(adminIdClaim) && string.IsNullOrEmpty(userIdClaim))
                        {
                            context.Fail("Invalid token: missing user/admin claim");
                            return;
                        }

                        using var scope = context.HttpContext.RequestServices.CreateScope();
                        var idEncryption = scope.ServiceProvider.GetRequiredService<IIdEncryptionService>();

                        // Check if admin exists
                        if (!string.IsNullOrEmpty(adminIdClaim))
                        {
                            var adminRepo = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
                            var adminId = idEncryption.Decrypt(adminIdClaim);
                            if (adminId == Guid.Empty)
                            {
                                context.Fail("Invalid admin ID in token");
                                return;
                            }

                            var admin = await adminRepo.GetByIdAsync(adminId, context.HttpContext.RequestAborted);
                            if (admin == null || admin.IsDeleted || !admin.IsActive)
                            {
                                context.Fail("Admin no longer exists or is inactive");
                                return;
                            }
                        }
                        // Check if user exists
                        else if (!string.IsNullOrEmpty(userIdClaim))
                        {
                            var userRepo = scope.ServiceProvider.GetRequiredService<IUserRepository>();
                            var userId = idEncryption.Decrypt(userIdClaim);
                            if (userId == Guid.Empty)
                            {
                                context.Fail("Invalid user ID in token");
                                return;
                            }

                            var user = await userRepo.GetByIdAsync(userId, context.HttpContext.RequestAborted);
                            if (user == null || user.IsDeleted || !user.IsActive)
                            {
                                context.Fail("User no longer exists or is inactive");
                                return;
                            }
                        }
                    }
                };
            });

        services.AddAuthorization();

        // Note: AutoMapper is registered in Identity.Application.AddIdentityApplication()

        // Register Database Seeder (runs on startup)
        services.AddHostedService<DatabaseSeeder>();

        return services;
    }
}
