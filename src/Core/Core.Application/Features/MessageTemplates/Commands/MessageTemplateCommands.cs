using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;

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
    string? AvailablePlaceholders
) : ICommand<string>;

public sealed record UpdateMessageTemplateCommand(
    string Id,
    string? Subject,
    string Body,
    bool IsActive,
    string? Description,
    string? AvailablePlaceholders
) : ICommand;

public sealed record DeleteMessageTemplateCommand(string Id) : ICommand;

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
            return Error.Validation("Invalid channel. Must be 'Email' or 'SMS'.");

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId) && Guid.TryParse(request.TenantId, out var tid))
            tenantId = tid;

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
            AvailablePlaceholders = request.AvailablePlaceholders,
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

        template.Subject = request.Subject;
        template.Body = request.Body;
        template.IsActive = request.IsActive;
        template.Description = request.Description;
        template.AvailablePlaceholders = request.AvailablePlaceholders;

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
