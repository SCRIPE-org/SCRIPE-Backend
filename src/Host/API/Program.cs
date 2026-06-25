
using API.Extensions;
using Serilog;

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
// ═══════════════════════════════════════════════════════════════════════════════

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureHostDefaults();
builder.RegisterCoreServices();
builder.RegisterModules();
builder.RegisterAdditionalServices();

var app = builder.Build();

app.InitializePostBuild();
app.ConfigureMiddlewarePipeline(builder.Configuration);

app.Run();

public partial class Program { }
