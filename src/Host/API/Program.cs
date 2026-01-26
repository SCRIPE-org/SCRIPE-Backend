using System.Text.Json;
using API.Extensions;
using API.Health;
using Core.Application;
using Core.Infrastructure;
using Identity.Application;
using Identity.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Add Services (Serilog, CORS, Versioning, Controllers)
builder.Services.AddInfrastructureServices(builder);

// Swagger Configuration
builder.Services.AddSwaggerConfiguration();

// Register Core Application (MediatR, Behaviors, Domain Events)
builder.Services.AddCoreApplication(typeof(Identity.Application.DependencyInjection));

// Register Identity Module (DbContext, Repositories, Services, JWT Auth)
builder.Services.AddIdentityModule(builder.Configuration);

// Health Checks
builder.Services.AddHealthCheckConfiguration();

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

app.UseHttpsRedirection();
app.UseCors("AllowAll");

app.UseAuthentication();
app.UseAuthorization();

// Map Health Check Endpoints
app.MapHealthCheckEndpoints();

app.MapControllers();

app.Run();
