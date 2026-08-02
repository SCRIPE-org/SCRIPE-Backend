using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Abstractions;

namespace Core.Application.Features.MessageTemplates.Commands;

// ═══════════════════════════════════════════════════════════
// Command Records
// ═══════════════════════════════════════════════════════════

public record CreateMessageTemplateCommand(
    string Key,
    string Channel,
    string? Subject,
    string Body,
    string Language,
    bool IsActive,
    string? TenantId,
    string? Description,
    string? PlaceholderSchema,
    string? DesignVariables,
    string? Category,
    string? Tags
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

public record UpdateMessageTemplateCommand(
    string Id,
    string? Subject,
    string Body,
    bool IsActive,
    string? Description,
    string? PlaceholderSchema,
    string? DesignVariables,
    string? Category,
    string? Tags
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

public record DeleteMessageTemplateCommand(string Id) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

public record CloneMessageTemplateCommand(string Id, string? NewKeySuffix) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

public record PublishMessageTemplateCommand(string Id) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

public record ArchiveMessageTemplateCommand(string Id) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}
