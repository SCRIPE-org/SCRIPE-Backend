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
) : IRequest<Result<string>>;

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
) : IRequest<Result>;

public record DeleteMessageTemplateCommand(string Id) : IRequest<Result>;

public record CloneMessageTemplateCommand(string Id, string? NewKeySuffix) : IRequest<Result<string>>;
