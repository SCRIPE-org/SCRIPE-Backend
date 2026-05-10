using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Plugins.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPluginsApplication(this IServiceCollection services)
    {
        services.AddSingleton<Core.Application.Abstractions.IWebhookEventCatalog, PluginsWebhookEventCatalog>();
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        return services;
    }

    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
