using AstraFlow.Mediator;
using Core.Application.Common;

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
) : ICommand<string>;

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
) : ICommand;

public record DeleteMessageTemplateCommand(string Id) : ICommand;

public record CloneMessageTemplateCommand(string Id, string? NewKeySuffix) : ICommand<string>;

public record PublishMessageTemplateCommand(string Id) : ICommand;

public record ArchiveMessageTemplateCommand(string Id) : ICommand;
