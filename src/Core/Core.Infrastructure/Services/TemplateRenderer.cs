using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Scriban;
using Scriban.Runtime;

namespace Core.Infrastructure.Services;

/// <summary>
/// Renders message templates using the Scriban template engine.
/// Supports conditionals ({{ if }}), loops ({{ for }}), filters ({{ value | string.upcase }}),
/// nested objects ({{ user.address.city }}), and all standard Scriban features.
/// Caches parsed templates for 5 minutes. Fallback: tenant-specific → global → throw.
/// </summary>
public sealed class TemplateRenderer : ITemplateRenderer
{
    private readonly IMessageTemplateRepository _templateRepository;
    private readonly IMemoryCache _cache;
    private readonly ILogger<TemplateRenderer> _logger;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public TemplateRenderer(
        IMessageTemplateRepository templateRepository,
        IMemoryCache cache,
        ILogger<TemplateRenderer> logger
    )
    {
        _templateRepository = templateRepository;
        _cache = cache;
        _logger = logger;
    }

    public async Task<RenderedMessage> RenderAsync(
        string key,
        string language,
        Dictionary<string, object> data,
        Guid? tenantId = null,
        CancellationToken ct = default
    )
    {
        var cacheKey = $"template:{key}:{language}:{tenantId}";

        var template = await _cache.GetOrCreateAsync(
            cacheKey,
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheDuration;
                return await _templateRepository.GetByKeyAsync(key, language, tenantId, ct);
            }
        );

        if (template == null || !template.IsActive)
        {
            _logger.LogWarning(
                "Template not found or inactive: Key={Key}, Language={Language}, TenantId={TenantId}",
                key,
                language,
                tenantId
            );
            throw new InvalidOperationException(
                $"Message template '{key}' not found for language '{language}'."
            );
        }

        var renderedSubject =
            template.Subject != null ? RenderWithScriban(template.Subject, data) : null;
        var renderedBody = RenderWithScriban(template.Body, data);

        _logger.LogDebug(
            "Rendered template: Key={Key}, Language={Language}, PlaceholderCount={Count}",
            key,
            language,
            data.Count
        );

        return new RenderedMessage(renderedSubject, renderedBody);
    }

    /// <inheritdoc />
    public RenderedMessage RenderRaw(string? subject, string body, Dictionary<string, object>? data)
    {
        if (data == null || data.Count == 0)
            return new RenderedMessage(subject, body);

        var renderedSubject = subject != null ? RenderWithScriban(subject, data) : null;
        var renderedBody = RenderWithScriban(body, data);

        return new RenderedMessage(renderedSubject, renderedBody);
    }

    /// <summary>
    /// Render a Scriban template string with the given data dictionary.
    /// Uses ScriptObject indexer to avoid overload ambiguity with Import().
    /// </summary>
    private static string RenderWithScriban(string templateText, Dictionary<string, object> data)
    {
        var parsedTemplate = Template.Parse(templateText);

        if (parsedTemplate.HasErrors)
        {
            // If template has syntax errors, fall back to simple {{key}} replacement
            var result = templateText;
            foreach (var kvp in data)
            {
                result = result.Replace($"{{{{{kvp.Key}}}}}", kvp.Value?.ToString() ?? "");
            }
            return result;
        }

        // Build a ScriptObject from the data dictionary using indexer (avoids Import overload ambiguity)
        var scriptObject = new ScriptObject();
        foreach (var kvp in data)
        {
            scriptObject[kvp.Key] = kvp.Value;
        }

        var context = new TemplateContext();
        context.PushGlobal(scriptObject);

        return parsedTemplate.Render(context);
    }
}
