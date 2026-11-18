using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Core.Application.Features.MessageTemplates.Commands;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// Command Records
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Represents the CreateMessageTemplateCommand type.
/// </summary>
public record CreateMessageTemplateCommand(
    string Key,
    string Channel,
    string? Subject,
    string Body,
    string Language,
    bool IsActive,
    string? Description,
    string? PlaceholderSchema,
    string? DesignVariables,
    string? Category,
    string? Tags
) : ICommand<string>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

/// <summary>
/// Represents the UpdateMessageTemplateCommand type.
/// </summary>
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
) : ICommand, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key. Matches the fallback
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the route-data controller value
    /// (<c>MessageTemplatesController</c>, from the class name -- not the kebab-case
    /// <c>[Route("message-templates")]</c> URL) -- "messagetemplates", no hyphen, same derivation
    /// already proven by the shipped <c>TenantPaymentGatewaysController</c> -> "tenantpaymentgateways"
    /// precedent. <see cref="IBlanketRestrictedWrite"/> rather than the precise marker: Subject,
    /// Body, IsActive, Description, PlaceholderSchema, DesignVariables, Category, and Tags are all
    /// assigned unconditionally by the handler with no null-check path at all -- there is no "leave
    /// unchanged" option, same reasoning as <c>UpdateEditionCommand</c> in Tier 2 Wave 2.
    /// </summary>
    public string RestrictableResource => "messagetemplates";
}

/// <summary>
/// Represents the DeleteMessageTemplateCommand type.
/// </summary>
public record DeleteMessageTemplateCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

/// <summary>
/// Represents the CloneMessageTemplateCommand type.
/// </summary>
public record CloneMessageTemplateCommand(string Id, string? NewKeySuffix)
    : ICommand<string>,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}

/// <summary>
/// Represents the PublishMessageTemplateCommand type.
/// </summary>
#pragma warning disable AFAN0101 // The matching handler is intentionally declared in Communication.Application.
public record PublishMessageTemplateCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}
#pragma warning restore AFAN0101

/// <summary>
/// Represents the ArchiveMessageTemplateCommand type.
/// </summary>
#pragma warning disable AFAN0101 // The matching handler is intentionally declared in Communication.Application.
public record ArchiveMessageTemplateCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}
#pragma warning restore AFAN0101

/// <summary>
/// Resets one template's DesignVariables JSON to the current platform default. Never touches
/// Subject/Body — those may be genuinely customized and must survive. Global templates already
/// self-heal to the platform default on every deploy (MessageTemplateSeeder), so this exists for
/// the templates that don't: tenant-scoped clones, whose DesignVariables were copied at
/// clone-time and never revisited by anything since.
/// </summary>
public record ResetMessageTemplateDesignCommand(string Id)
    : ICommand,
        IRequireFeature,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Communication.EmailTemplates.Enabled";
}
