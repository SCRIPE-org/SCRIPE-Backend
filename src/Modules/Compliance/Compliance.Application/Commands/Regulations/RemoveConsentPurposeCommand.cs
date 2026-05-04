using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Regulations;

public record RemoveConsentPurposeCommand(Guid PurposeId) : ICommand;
