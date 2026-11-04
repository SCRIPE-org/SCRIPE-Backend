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
// ═══════════════════════════════════════════════════════════════════════════════

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureHostDefaults();
builder.RegisterCoreServices();
builder.RegisterModules();
builder.RegisterAdditionalServices();

var app = builder.Build();

app.InitializePostBuild();
await app.InitializeDatabaseSchemasAsync();
await API.Seeding.AcademyUatEnvironmentProvisioner.ProvisionAsync(app.Services);

if (await app.ExecuteCliSeedModeAsync(args))
{
    return;
}

app.ConfigureMiddlewarePipeline(builder.Configuration);

// Application run
app.Run();
