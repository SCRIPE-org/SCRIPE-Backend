using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Compatibility adapter for the legacy root Party create contract.
/// Every successful request is forwarded to a typed atomic create command.
/// </summary>
public sealed class CreatePartyCommandHandler : IRequestHandler<CreatePartyCommand, Result<Guid>>
{
    private readonly ISender _sender;

    public CreatePartyCommandHandler(ISender sender)
    {
        _sender = sender;
    }

    public async Task<Result<Guid>> Handle(CreatePartyCommand request, CancellationToken ct)
    {
        return request.Type switch
        {
            PartyType.Person => await _sender.Send(
                new CreatePersonCommand(
                    request.DisplayName,
                    request.DisplayName,
                    GivenName: null,
                    MiddleNames: null,
                    FamilyName: null,
                    IdempotencyKey: request.IdempotencyKey,
                    LinkedAdminId: request.LinkedAdminId,
                    LinkedCustomerAccountId: request.LinkedCustomerAccountId
                ),
                ct
            ),
            PartyType.Organization => await _sender.Send(
                new CreateOrganizationCommand(
                    request.DisplayName,
                    request.DisplayName,
                    request.IdempotencyKey,
                    request.LinkedAdminId,
                    request.LinkedCustomerAccountId
                ),
                ct
            ),
            _ => Error.Validation(
                ErrorCodes.ValidationFailed,
                "A supported Party type is required."
            ),
        };
    }
}
