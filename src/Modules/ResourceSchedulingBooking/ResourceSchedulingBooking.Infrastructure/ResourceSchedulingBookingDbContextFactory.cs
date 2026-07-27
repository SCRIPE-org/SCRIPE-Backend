using Core.Infrastructure.Database;
using ResourceSchedulingBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ResourceSchedulingBooking.Infrastructure;

/// <summary>
      /// Base Design-time factory for ResourceSchedulingBooking Module DbContexts.
      /// </summary>
public abstract class BaseResourceSchedulingBookingDbContextFactory<TContext> : IDesignTimeDbContextFactory<TContext>
            where TContext : DbContext
            {
            protected abstract string ProviderName { get; }

            public TContext CreateDbContext(string[] args)
            {
            var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
            var isLocalOrDev = !environment.Equals("Production", StringComparison.OrdinalIgnoreCase) &&
                               !environment.Equals("Staging", StringComparison.OrdinalIgnoreCase);

            var hostDir = FindHostDirectory();
            var builder = new ConfigurationBuilder()
                .SetBasePath(hostDir)
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile($"appsettings.{environment}.json", optional: true);

            if (isLocalOrDev)
            {
                builder.AddJsonFile("appsettings.local.json", optional: true);

                var devEnvFile = $".env.{environment.ToLowerInvariant()}";
                var hasDevEnv = File.Exists(Path.Combine(hostDir, devEnvFile));
                var hasLocalEnv = File.Exists(Path.Combine(hostDir, ".env.local"));

                if (hasDevEnv || hasLocalEnv)
                {
                    if (hasDevEnv) builder.LoadDotEnvFile(hostDir, devEnvFile);
                    if (hasLocalEnv) builder.LoadDotEnvFile(hostDir, ".env.local");
                }
                else
                {
                    builder.LoadDotEnvFile(hostDir, ".env");
                }
            }
            else
            {
                builder.LoadDotEnvFile(hostDir, ".env")
                    .LoadDotEnvFile(hostDir, $".env.{environment.ToLowerInvariant()}");
            }

            var configuration = builder.Build();

            var databaseOptions = new DatabaseOptions();
            configuration.GetSection(DatabaseOptions.SectionName).Bind(databaseOptions);

            if (string.IsNullOrEmpty(databaseOptions.ConnectionString))
            {
            databaseOptions.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
            }

            var connectionString = databaseOptions.GetConnectionString("ResourceSchedulingBooking");

            if (string.IsNullOrEmpty(connectionString))
            {
                connectionString = ProviderName switch
                {
                    "Oracle" => "Data Source=localhost;User Id=dummy;Password=dummy",
                    "PostgreSql" => "Host=localhost;Database=dummy",
                    _ => "Server=localhost;Database=dummy"
                };
            }

            var resolvedOptions = new DatabaseOptions
            {
            Provider = ProviderName,
            ConnectionString = connectionString,
            Schema = databaseOptions.GetSchema("ResourceSchedulingBooking"),
            EnableRetryOnFailure = databaseOptions.EnableRetryOnFailure,
            MaxRetryCount = databaseOptions.MaxRetryCount,
            CommandTimeout = databaseOptions.CommandTimeout,
            };

            var optionsBuilder = new DbContextOptionsBuilder<TContext>();

                  ConfigureOptions(optionsBuilder, connectionString);

                  return (TContext)Activator.CreateInstance(typeof(TContext), optionsBuilder.Options, resolvedOptions,
                  null)!;
                  }

                  protected abstract void ConfigureOptions(DbContextOptionsBuilder optionsBuilder, string
                  connectionString);

                  private static string FindHostDirectory()
                  {
                  var current = Directory.GetCurrentDirectory();

                  if (File.Exists(Path.Combine(current, "appsettings.json")))
                  return current;

                  var candidates = new[]
                  {
                  Path.Combine(current, "src", "Host", "API"),
                  Path.Combine(current, "..", "Host", "API"),
                  Path.Combine(current, "..", "..", "Host", "API"),
                  Path.Combine(current, "..", "..", "..", "Host", "API"),
                  };

                  foreach (var candidate in candidates)
                  {
                  var fullPath = Path.GetFullPath(candidate);
                  if (File.Exists(Path.Combine(fullPath, "appsettings.json")))
                  return fullPath;
                  }

                  return current;
                  }
                  }

                  public class SqlServerResourceSchedulingBookingDbContextFactory : BaseResourceSchedulingBookingDbContextFactory
                  <SqlServerResourceSchedulingBookingDbContext>
                        {
                        protected override string ProviderName => DatabaseProvider.SqlServer.ToString();

                        protected override void ConfigureOptions(DbContextOptionsBuilder optionsBuilder, string
                        connectionString)
                        {
                        optionsBuilder.UseSqlServer(connectionString, o =>
                        o.MigrationsAssembly(typeof(SqlServerResourceSchedulingBookingDbContext).Assembly.GetName().Name));
                        }
                        }

                        public class OracleResourceSchedulingBookingDbContextFactory : BaseResourceSchedulingBookingDbContextFactory
                        <OracleResourceSchedulingBookingDbContext>
                              {
                              protected override string ProviderName => DatabaseProvider.Oracle.ToString();

                              protected override void ConfigureOptions(DbContextOptionsBuilder optionsBuilder, string
                              connectionString)
                              {
                              optionsBuilder.UseOracle(connectionString, o =>
                              {
                              o.MigrationsAssembly(typeof(OracleResourceSchedulingBookingDbContext).Assembly.GetName().Name);
                              o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
                              });
                              }
                              }

                              public class PostgreSqlResourceSchedulingBookingDbContextFactory :
                              BaseResourceSchedulingBookingDbContextFactory<PostgreSqlResourceSchedulingBookingDbContext>
                                    {
                                    protected override string ProviderName => DatabaseProvider.PostgreSql.ToString();

                                    protected override void ConfigureOptions(DbContextOptionsBuilder optionsBuilder,
                                    string connectionString)
                                    {
                                    optionsBuilder.UseNpgsql(connectionString, o =>
                                    o.MigrationsAssembly(typeof(PostgreSqlResourceSchedulingBookingDbContext).Assembly.GetName().Name));
                                    }
                                    }