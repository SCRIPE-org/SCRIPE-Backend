using System.Text.Json;
using API.Extensions;
using API.Health;
using API.Middleware;
using Core.Application;
using Core.Infrastructure;
using Identity.Application;
using Identity.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Add Services (Serilog, Versioning, Controllers)
builder.Services.AddInfrastructureServices(builder);

// Add CORS Configuration (Development vs Production policies)
builder.Services.AddCorsConfiguration(builder.Configuration);

// Add Rate Limiting (DDoS, Per-IP, Login protection)
builder.Services.AddRateLimitingConfiguration(builder.Configuration);

// Swagger Configuration
builder.Services.AddSwaggerConfiguration();

// Register Core Application (MediatR, Behaviors, Domain Events, Caching)
builder.Services.AddCoreApplication(typeof(Identity.Application.DependencyInjection));

// Register Identity Module (DbContext, Repositories, Services, JWT Auth)
builder.Services.AddIdentityModule(builder.Configuration);

// Health Checks
builder.Services.AddHealthCheckConfiguration();

// Background Jobs (Hangfire-ready, see comments in BackgroundJobsConfiguration.cs)
builder.Services.AddBackgroundJobsConfiguration(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Template CQRS API v1");
        c.RoutePrefix = string.Empty; // Serve Swagger at root
    });
}
else
{
    // Global Exception Handler for Production (prevents leakage)
    app.UseMiddleware<GlobalExceptionMiddleware>();
}

// Security headers (HSTS, X-Frame-Options, etc.) - runs early
app.UseSecurityConfiguration(builder.Configuration);

// Correlation ID for request tracing (all logs will include this ID)
app.UseCorrelationId();

app.UseHttpsRedirection();

// Use environment-aware CORS policy
app.UseCorsConfiguration(app.Environment);

// Background Jobs Dashboard (accessible at /hangfire)
app.UseBackgroundJobsConfiguration(builder.Configuration);

// Register recurring jobs (hard delete cleanup, etc.)
app.RegisterRecurringJobs(builder.Configuration);

// Rate Limiting middleware
app.UseRateLimitingConfiguration(builder.Configuration);

// Cache Headers
app.UseMiddleware<CacheHeadersMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

// Filter sensitive fields from responses based on user role
app.UseMiddleware<FieldProjectionMiddleware>();

// Request logging for audit trail (after auth so we have user info)
app.UseRequestLogging();

app.MapHealthCheckEndpoints();

// ETag middleware (wraps controller execution)
app.UseMiddleware<ETagMiddleware>();

app.MapControllers();

app.Run();
