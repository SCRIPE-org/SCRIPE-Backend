using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Renders message templates by loading from the database and replacing {{placeholder}} variables.
/// Caches templates for 5 minutes to avoid repeated DB hits.
/// Fallback chain: tenant-specific → global → throw TemplateNotFoundException.
/// </summary>
public sealed partial class TemplateRenderer : ITemplateRenderer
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
        Dictionary<string, string> data,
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
            template.Subject != null ? ReplacePlaceholders(template.Subject, data) : null;
        var renderedBody = ReplacePlaceholders(template.Body, data);

        _logger.LogDebug(
            "Rendered template: Key={Key}, Language={Language}, PlaceholderCount={Count}",
            key,
            language,
            data.Count
        );

        return new RenderedMessage(renderedSubject, renderedBody);
    }

    private static string ReplacePlaceholders(string text, Dictionary<string, string> data)
    {
        return PlaceholderRegex()
            .Replace(
                text,
                match =>
                {
                    var placeholderName = match.Groups[1].Value;
                    return data.TryGetValue(placeholderName, out var value) ? value : match.Value; // Leave unmatched placeholders as-is
                }
            );
    }

    [GeneratedRegex(@"\{\{(\w+)\}\}")]
    private static partial Regex PlaceholderRegex();
}
