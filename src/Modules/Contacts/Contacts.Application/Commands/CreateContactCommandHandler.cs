using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Contacts.Domain.Enums;

namespace Contacts.Application.Commands;

/// <summary>
/// Compatibility adapter for the legacy root Contact create contract.
/// Every successful request is forwarded to a typed atomic create command.
/// </summary>
public sealed class CreateContactCommandHandler : IRequestHandler<CreateContactCommand, Result<Guid>>
{
    private readonly ISender _sender;

    public CreateContactCommandHandler(ISender sender)
    {
        _sender = sender;
    }

    public async Task<Result<Guid>> Handle(CreateContactCommand request, CancellationToken ct)
    {
        return request.Type switch
        {
            ContactType.Person => await _sender.Send(
                new CreatePersonCommand(
                    request.DisplayName,
                    request.DisplayName,
                    GivenName: null,
                    MiddleNames: null,
                    FamilyName: null,
                    IdempotencyKey: request.IdempotencyKey,
                    LinkedUserId: request.LinkedUserId,
                    LinkedCustomerAccountId: request.LinkedCustomerAccountId
                ),
                ct
            ),
            ContactType.Organization => await _sender.Send(
                new CreateOrganizationCommand(
                    request.DisplayName,
                    request.DisplayName,
                    request.IdempotencyKey,
                    request.LinkedUserId,
                    request.LinkedCustomerAccountId
                ),
                ct
            ),
            _ => Error.Validation(
                ErrorCodes.ValidationFailed,
                "A supported Contact type is required."
            ),
        };
    }
}
