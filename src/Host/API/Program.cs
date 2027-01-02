using API.Extensions;

// ═══════════════════════════════════════════════════════════════════════════════
// SCRIPE Platform — Application Entry Point
//
// This file is intentionally minimal. All configuration is extracted into
// dedicated extension files in the Extensions/ directory:
//
//   HostConfiguration.cs          — Kestrel, Secrets, Branding
//   CoreServiceRegistration.cs    — Infrastructure, CORS, Rate Limiting, Swagger
//   ModuleRegistration.cs         — Conditional module loading (CLI auto-wires here)
//   AdditionalServiceRegistration — Health, SignalR, YARP, Compression
//   PostBuildInitialization.cs    — Webhook catalogs, Module registry
//   MiddlewarePipeline.cs         — All Use/Map calls in critical order
//   SeedingExtensions.cs          — CLI database seeding execution (§3.12)
//   RlsHostCliExtensions.cs       — CLI Multi-DB RLS status/apply/verify/dev-role
// ═══════════════════════════════════════════════════════════════════════════════

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureHostDefaults();
builder.RegisterCoreServices();
builder.RegisterModules();
builder.RegisterAdditionalServices();
builder.RegisterCatalogServices();

var app = builder.Build();

app.InitializePostBuild();
if (await app.AbortIfUnsafeCliSeedingAsync(args))
{
    return;
}
if (await app.ExecutePreDbCatalogModeAsync(args))
{
    return;
}
if (await app.ExecuteCliRlsModeAsync(args))
{
    return;
}

// The update pipeline already migrated its selected contexts. Startup DDL targets every
// schema and could otherwise mutate unrelated databases during a single-module update.
if (!args.Contains("--seed-after-update", StringComparer.OrdinalIgnoreCase))
{
    await app.InitializeDatabaseSchemasAsync();
}
if (await app.ExecuteDbCatalogModeAsync(args))
{
    return;
}
if (await app.ExecuteCliSeedModeAsync(args))
{
    return;
}
app.ConfigureMiddlewarePipeline(builder.Configuration);
app.Run();
return;
