using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Scriban;

namespace Core.Application.Features.MessageTemplates.Commands;

// ═══════════════════════════════════════════════════════════
// Commands
// ═══════════════════════════════════════════════════════════

public sealed record CreateMessageTemplateCommand(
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
    string? Category = null,
    string? Tags = null
) : ICommand<string>;

public sealed record UpdateMessageTemplateCommand(
    string Id,
    string? Subject,
    string Body,
    bool IsActive,
    string? Description,
    string? PlaceholderSchema,
    string? DesignVariables,
    string? Category = null,
    string? Tags = null
) : ICommand;

public sealed record DeleteMessageTemplateCommand(string Id) : ICommand;

public sealed record CloneMessageTemplateCommand(string Id, string? NewKeySuffix)
    : ICommand<string>;

// ═══════════════════════════════════════════════════════════
// Handlers
// ═══════════════════════════════════════════════════════════

public sealed class CreateMessageTemplateCommandHandler
    : ICommandHandler<CreateMessageTemplateCommand, string>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;

    public CreateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(
        CreateMessageTemplateCommand request,
        CancellationToken ct
    )
    {
        if (!Enum.TryParse<MessageChannel>(request.Channel, true, out var channel))
            return Error.Validation("Invalid channel. Must be 'Email', 'SMS', or 'Push'.");

        // Validate unique key (key + language + tenantId)
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId) && Guid.TryParse(request.TenantId, out var tid))
            tenantId = tid;

        var existing = await _repo.GetByKeyAsync(request.Key, request.Language, tenantId, ct);
        if (existing != null)
            return Error.Validation(
                $"A template with key '{request.Key}' already exists for language '{request.Language}'."
            );

        // Validate Scriban syntax
        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            var parsed = Template.Parse(request.Body);
            if (parsed.HasErrors)
            {
                var errors = string.Join("; ", parsed.Messages.Select(m => m.Message));
                return Error.Validation($"Template body has syntax errors: {errors}");
            }
        }

        var template = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = request.Key,
            Channel = channel,
            Subject = request.Subject,
            Body = request.Body,
            Language = request.Language,
            IsActive = request.IsActive,
            TenantId = tenantId,
            Description = request.Description,
            PlaceholderSchema = request.PlaceholderSchema,
            DesignVariables = request.DesignVariables,
            Version = 1,
            Category = request.Category,
            Tags = request.Tags,
        };

        await _repo.AddAsync(template, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return template.Id.ToString();
    }
}

public sealed class UpdateMessageTemplateCommandHandler
    : ICommandHandler<UpdateMessageTemplateCommand>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdateMessageTemplateCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var id))
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(id, ct);
        if (template == null)
            return Error.NotFound("Template not found.");

        // Validate Scriban syntax before saving
        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            var parsed = Template.Parse(request.Body);
            if (parsed.HasErrors)
            {
                var errors = string.Join("; ", parsed.Messages.Select(m => m.Message));
                return Error.Validation($"Template body has syntax errors: {errors}");
            }
        }

        template.Subject = request.Subject;
        template.Body = request.Body;
        template.IsActive = request.IsActive;
        template.Description = request.Description;
        template.PlaceholderSchema = request.PlaceholderSchema;
        template.DesignVariables = request.DesignVariables;
        template.Category = request.Category;
        template.Tags = request.Tags;
        template.Version += 1;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DeleteMessageTemplateCommandHandler
    : ICommandHandler<DeleteMessageTemplateCommand>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteMessageTemplateCommand request, CancellationToken ct)
    {
        if (!Guid.TryParse(request.Id, out var id))
            return Error.Validation("Invalid template ID.");

        var template = await _repo.GetByIdAsync(id, ct);
        if (template == null)
            return Error.NotFound("Template not found.");

        await _repo.DeleteAsync(template, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class CloneMessageTemplateCommandHandler
    : ICommandHandler<CloneMessageTemplateCommand, string>
{
    private readonly IMessageTemplateRepository _repo;
    private readonly IUnitOfWork _unitOfWork;

    public CloneMessageTemplateCommandHandler(
        IMessageTemplateRepository repo,
        IUnitOfWork unitOfWork
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(
        CloneMessageTemplateCommand request,
        CancellationToken ct
    )
    {
        if (!Guid.TryParse(request.Id, out var id))
            return Error.Validation("Invalid template ID.");

        var source = await _repo.GetByIdAsync(id, ct);
        if (source == null)
            return Error.NotFound("Source template not found.");

        var suffix = string.IsNullOrWhiteSpace(request.NewKeySuffix)
            ? "_copy"
            : $"_{request.NewKeySuffix}";

        var clone = new MessageTemplate
        {
            Id = Guid.NewGuid(),
            Key = $"{source.Key}{suffix}",
            Channel = source.Channel,
            Subject = source.Subject,
            Body = source.Body,
            Language = source.Language,
            IsActive = false, // Clones start inactive
            TenantId = source.TenantId,
            Description = $"Clone of {source.Key}: {source.Description}",
            PlaceholderSchema = source.PlaceholderSchema,
            DesignVariables = source.DesignVariables,
            Version = 1,
            Category = source.Category,
            Tags = source.Tags,
        };

        await _repo.AddAsync(clone, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return clone.Id.ToString();
    }
}
