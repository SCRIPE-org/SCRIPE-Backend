using Core.Domain.Abstractions;
using Core.Infrastructure;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Entitlements.Application;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.BackgroundJobs;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Entitlements.Infrastructure;

/// <summary>
    /// Entitlements module dependency injection registration.
    /// NOTE: Audit logs and notifications are centralized in the Identity module.
    /// This module does NOT register IAuditDbContext or INotificationDbContext.
    /// </summary>
public static class DependencyInjection
{
/// <summary>
    /// Add Entitlements module services
    /// </summary>
public static IServiceCollection AddEntitlementsModule(
this IServiceCollection services,
IConfiguration configuration)
{
// Register Application services (resolvers, AutoMapper profiles)
services.AddEntitlementsApplication();

// P5.3: Register Derived DbContexts automatically handling Multi-Database Architecture
// Uses the dynamically resolved specific DbContext based on configuration provider
services.AddModuleMultiProviderDatabase< EntitlementsDbContext, SqlServerEntitlementsDbContext,
    OracleEntitlementsDbContext, PostgreSqlEntitlementsDbContext>(configuration, "Entitlements");

    // Register UnitOfWork for Entitlements context
    services.AddScoped<IUnitOfWork>(sp => new UnitOfWork(
        sp.GetRequiredService<EntitlementsDbContext>()));

            // Register repositories
            services.AddScoped<IFeatureRepository, FeatureRepository>();

                // Register soft-delete cleanup background job
                services.AddScoped<EntitlementsSoftDeleteCleanupJob>();

                    // Register module in the Module Registry
                    services.AddSingleton<IModuleRegistration>(new EntitlementsModuleRegistration());

                        return services;
                        }
                        }

                        /// <summary>
                            /// Entitlements module registration (auto-registers in ModuleRegistry at startup)
                            /// </summary>
                        internal class EntitlementsModuleRegistration : IModuleRegistration
                        {
                        public void Register(ModuleRegistry registry)
                        {
                        registry.Register("Entitlements",
                        "/api/v1/features", "1.0");
                        }
                        }