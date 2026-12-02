using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for TestWebhookSubscriptionCommand.
/// </summary>
public sealed class TestWebhookSubscriptionCommandValidator
    : AbstractValidator<TestWebhookSubscriptionCommand>
{
    public TestWebhookSubscriptionCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
