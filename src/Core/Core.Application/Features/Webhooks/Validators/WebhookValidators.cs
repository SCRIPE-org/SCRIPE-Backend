using FluentValidation;
using Core.Application.Features.Webhooks.Commands;

namespace Core.Application.Features.Webhooks.Validators;

public sealed class CreateWebhookSubscriptionCommandValidator : AbstractValidator<CreateWebhookSubscriptionCommand>
{
    public CreateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Url).NotEmpty().MaximumLength(2048);
        RuleFor(v => v.Events).NotNull().NotEmpty();
    }
}

public sealed class UpdateWebhookSubscriptionCommandValidator : AbstractValidator<UpdateWebhookSubscriptionCommand>
{
    public UpdateWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
